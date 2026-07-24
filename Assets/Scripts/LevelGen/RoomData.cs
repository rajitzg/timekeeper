using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Cinemachine;
using UnityEngine;

public class RoomData : MonoBehaviour
{
    public enum Connection
    {
        North,
        West,
        South,
        East
    }

    [Serializable]
    public struct Doors
    {
        public GameObject door;
        public Connection connection;
        public Vector2Int vector;

        public Doors(GameObject door, Connection connection, Vector2Int vector)
        {
            this.door = door;
            this.connection = connection;
            this.vector = vector;
        }
    }

    [Tooltip("Logical grid cells occupied by this room relative to its anchor.")]
    public Vector2Int[] spacesTaken;

    [SerializeField] public Doors[] possibleDoors;

    public int minDoors;
    public int maxDoors;
    public int roomWeight = 1;

    [Tooltip("Gameplay category used by global type quotas.")]
    public RoomType roomType = RoomType.Normal;

    [Tooltip("Inclusive times this prefab may appear in a layout (start room excluded).")]
    public IntRange occurrence = new IntRange(0, 99);

    [Tooltip("Minimum doorway transitions from the start room before this prefab may appear.")]
    public int minGraphDepth;

    [Tooltip("Allowed mirror orientations for this prefab.")]
    public MirrorOrientation[] allowedOrientations =
    {
        MirrorOrientation.Identity,
        MirrorOrientation.FlipHorizontal,
        MirrorOrientation.FlipVertical,
        MirrorOrientation.FlipBoth
    };

    public GameObject virtualCam;

    [NonSerialized] public bool[] isDoor;
    private TileSpawn[] tileSpawns;

    public event Action RoomEntered;

    public static Vector2Int ConnectionToVector(Connection connection)
    {
        switch (connection)
        {
            case Connection.North:
                return Vector2Int.up;
            case Connection.West:
                return Vector2Int.left;
            case Connection.South:
                return Vector2Int.down;
            case Connection.East:
                return Vector2Int.right;
            default:
                Debug.LogError("Invalid connection");
                return Vector2Int.zero;
        }
    }

    /// <summary>
    /// Legacy quaternion-based connection rotate. Prefer <see cref="MirrorMath.TransformConnection"/>.
    /// </summary>
    public static Connection Rotate(Connection connection, Quaternion quaternion)
    {
        return MirrorMath.TransformConnection(connection, QuaternionToMirror(quaternion));
    }

    public Vector2Int[] GetRotatedSpacesTaken(Quaternion quaternion, Doors[] doors)
    {
        MirrorOrientation orientation = QuaternionToMirror(quaternion);
        return spacesTaken
            .Concat(doors.Select(d => d.vector))
            .Select(v => MirrorMath.TransformCell(v, orientation))
            .ToArray();
    }

    public static Doors[] RotatePossibleDoors(Quaternion quaternion, Doors[] doors)
    {
        MirrorOrientation orientation = QuaternionToMirror(quaternion);
        return doors
            .Select(d => new Doors(
                d.door,
                MirrorMath.TransformConnection(d.connection, orientation),
                MirrorMath.TransformCell(d.vector, orientation)))
            .ToArray();
    }

    private static MirrorOrientation QuaternionToMirror(Quaternion quaternion)
    {
        // Match the historical Dot-based detection used by the old generator.
        bool flipVertical = Math.Abs(Quaternion.Dot(Quaternion.Euler(180f, 0f, 0f), quaternion)) > 0.999f;
        bool flipHorizontal = Math.Abs(Quaternion.Dot(Quaternion.Euler(0f, 180f, 0f), quaternion)) > 0.999f;
        bool flipBoth = Math.Abs(Quaternion.Dot(Quaternion.Euler(180f, 180f, 0f), quaternion)) > 0.999f;
        if (flipBoth || (flipVertical && flipHorizontal)) return MirrorOrientation.FlipBoth;
        if (flipVertical) return MirrorOrientation.FlipVertical;
        if (flipHorizontal) return MirrorOrientation.FlipHorizontal;
        return MirrorOrientation.Identity;
    }

    /// <summary>
    /// Export a pure-data definition for the layout planner. Throws if authoring is invalid.
    /// </summary>
    public RoomDefinition ToDefinition()
    {
        string error = ValidateAuthoring();
        if (error != null)
        {
            throw new InvalidOperationException($"Room '{name}' is invalid: {error}");
        }

        var doors = new DoorDefinition[possibleDoors.Length];
        for (int i = 0; i < possibleDoors.Length; i++)
        {
            doors[i] = new DoorDefinition(i, possibleDoors[i].connection, possibleDoors[i].vector);
        }

        return new RoomDefinition
        {
            Id = name,
            Type = roomType,
            SpacesTaken = (Vector2Int[])spacesTaken.Clone(),
            PossibleDoors = doors,
            MinDoors = minDoors,
            MaxDoors = maxDoors,
            RoomWeight = roomWeight,
            Occurrence = occurrence,
            MinGraphDepth = minGraphDepth,
            AllowedOrientations = (MirrorOrientation[])allowedOrientations.Clone(),
            Prefab = this
        };
    }

    public string ValidateAuthoring()
    {
        if (spacesTaken == null || spacesTaken.Length == 0)
        {
            return "spacesTaken is empty.";
        }

        var unique = new HashSet<Vector2Int>();
        foreach (Vector2Int cell in spacesTaken)
        {
            if (!unique.Add(cell))
            {
                return $"Duplicate footprint cell {cell}.";
            }
        }

        if (possibleDoors == null || possibleDoors.Length == 0)
        {
            return "possibleDoors is empty.";
        }

        if (minDoors < 1 || maxDoors < minDoors || maxDoors > possibleDoors.Length)
        {
            return $"Invalid door range [{minDoors}, {maxDoors}] for {possibleDoors.Length} doors.";
        }

        if (!occurrence.IsValid)
        {
            return $"Invalid occurrence {occurrence}.";
        }

        if (minGraphDepth < 0)
        {
            return "minGraphDepth must be >= 0.";
        }

        if (allowedOrientations == null || allowedOrientations.Length == 0)
        {
            return "allowedOrientations is empty.";
        }

        for (int i = 0; i < possibleDoors.Length; i++)
        {
            Doors door = possibleDoors[i];
            if (door.door == null)
            {
                return $"Door index {i} has a null GameObject reference.";
            }

            bool adjacent = false;
            foreach (Vector2Int cell in spacesTaken)
            {
                if (cell + ConnectionToVector(door.connection) == door.vector ||
                    Manhattan(cell, door.vector) == 1)
                {
                    adjacent = true;
                    break;
                }
            }

            if (!adjacent)
            {
                return $"Door index {i} at {door.vector} is not adjacent to the footprint.";
            }

            if (unique.Contains(door.vector))
            {
                return $"Door index {i} vector {door.vector} overlaps the footprint.";
            }
        }

        return null;
    }

    private static int Manhattan(Vector2Int a, Vector2Int b)
    {
        return Math.Abs(a.x - b.x) + Math.Abs(a.y - b.y);
    }

    public void ApplyActiveDoors(bool[] activeByAuthorIndex)
    {
        if (activeByAuthorIndex == null || activeByAuthorIndex.Length != possibleDoors.Length)
        {
            throw new ArgumentException("Active door mask length must match possibleDoors.");
        }

        isDoor = (bool[])activeByAuthorIndex.Clone();
    }

    public void NormalizeVirtualCamera()
    {
        if (virtualCam == null)
        {
            return;
        }

        // Keep XY, force world Z = -10 and identity world rotation so mirrors do not flip camera depth.
        Vector3 worldPos = virtualCam.transform.position;
        virtualCam.transform.SetPositionAndRotation(
            new Vector3(worldPos.x, worldPos.y, -10f),
            Quaternion.identity);
    }

    private void Awake()
    {
        if (virtualCam != null)
        {
            CinemachineCamera cam = virtualCam.GetComponent<CinemachineCamera>();
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (cam != null && player != null)
            {
                cam.Follow = player.transform;
            }
        }

        tileSpawns = gameObject.GetComponentsInChildren<TileSpawn>();
        NormalizeVirtualCamera();
    }

    private void Start()
    {
        if (tileSpawns == null)
        {
            tileSpawns = gameObject.GetComponentsInChildren<TileSpawn>();
        }

        foreach (TileSpawn tileSpawn in tileSpawns)
        {
            if (!tileSpawn.onEnter && !tileSpawn.gameObject.CompareTag("Door"))
            {
                tileSpawn.Spawn();
            }
        }

        if (isDoor == null)
        {
            return;
        }

        for (int i = 0; i < isDoor.Length; i++)
        {
            if (!isDoor[i])
            {
                possibleDoors[i].door.GetComponent<TileSpawn>().Spawn();
            }
        }
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.CompareTag("Player"))
        {
            if (virtualCam != null)
            {
                virtualCam.SetActive(true);
            }

            RoomEntered?.Invoke();
        }
    }

    private void OnTriggerExit2D(Collider2D collision)
    {
        if (collision.CompareTag("Player") && virtualCam != null)
        {
            virtualCam.SetActive(false);
        }
    }
}
