using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Cinemachine;
using Unity.VisualScripting;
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

    public Vector2Int[] spacesTaken;
    [SerializeField] public Doors[] possibleDoors;
    public int minDoors;
    public int maxDoors;
    public int roomWeight;
    public GameObject virtualCam;

    [NonSerialized] public bool[] isDoor;
    private TileSpawn[] tileSpawns;

    public event Action RoomEntered;


    public static Connection Rotate(Connection connection, Quaternion quaternion)
    {
        return (Connection)(((int)connection +
            ((((int)connection % 2 == 0) && Math.Abs(Quaternion.Dot(Quaternion.Euler(180, 0, 0), quaternion)) == 1) || // vertical 
            (((int)connection % 2 == 1) && Math.Abs(Quaternion.Dot(Quaternion.Euler(0, 180, 0), quaternion)) == 1) || // horizontal
            (Math.Abs(Quaternion.Dot(Quaternion.Euler(180, 180, 0), quaternion)) == 1) ? // both
            2 : 0)) % 4);
    }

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
                Debug.Log("Invalid connection");
                return Vector2Int.zero;
        }
    }

    public Vector2Int[] GetRotatedSpacesTaken(Quaternion quaternion, Doors[] doors)
    {
        return spacesTaken.Concat(doors.Select(d => d.vector)).Select(v => Vector2Int.RoundToInt((Vector2)(quaternion * (Vector3)(Vector2)v))).ToArray();
    }

    public static Doors[] RotatePossibleDoors(Quaternion quaternion, Doors[] doors)
    {
        return doors.Select(d => new Doors(d.door, Rotate(d.connection, quaternion), Vector2Int.RoundToInt((Vector2)(quaternion * (Vector3)(Vector2)d.vector)))).ToArray();
    }

    private void Awake()
    {
        CinemachineCamera cam = virtualCam.GetComponent<CinemachineCamera>();
        cam.Follow = GameObject.FindGameObjectWithTag("Player").transform;
        tileSpawns = gameObject.GetComponentsInChildren<TileSpawn>();

        // TODO: might be better to be all children
        virtualCam.transform.rotation = Quaternion.Euler(
            (int)Math.Round(transform.rotation.x / -180) * 180,
            (int)Math.Round(transform.rotation.y / -180) * 180,
            (int)Math.Round(transform.rotation.z / -180) * 180
        );
    }

    private void Start()
    {
        foreach (TileSpawn tileSpawn in tileSpawns)
        {
            // Debug.Log("tilespawn: " + tileSpawn.gameObject.CompareTag("Door"));
            if (!tileSpawn.onEnter && !tileSpawn.gameObject.CompareTag("Door"))
            {
                tileSpawn.Spawn();
            }
        }

        for (int i = 0; i < isDoor.Length; i++)
        {
            if (!isDoor[i])
            {
                // Debug.Log($"Spawning door {possibleDoors[i].door} at {possibleDoors[i].door.transform.position}");
                possibleDoors[i].door.GetComponent<TileSpawn>().Spawn();
            }
        }
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.CompareTag("Player"))
        {
            virtualCam.SetActive(true);
            RoomEntered?.Invoke();
        }
    }

    private void OnTriggerExit2D(Collider2D collision)
    {
        if (collision.CompareTag("Player"))
        {
            virtualCam.SetActive(false);
        }
    }
}