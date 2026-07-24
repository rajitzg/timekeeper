using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public class LevelMaterializationTests
{
    [UnityTest]
    public IEnumerator Materialize_NormalizesCameraAndAppliesDoorMask()
    {
        var root = new GameObject("GenRoot");
        var player = new GameObject("Player");
        player.tag = "Player";

        RoomData prefab = BuildHallPrefab();
        var generator = root.AddComponent<LevelGenerator>();
        generator.settings = new LevelGenerationSettings
        {
            roomSize = new Vector2Int(16, 9),
            startRoom = prefab,
            roomOptions = new[] { prefab },
            startDoorCount = new IntRange(4, 4),
            roomsPerStartDoor = new IntRange(2, 2),
            typeQuotas = System.Array.Empty<RoomTypeQuota>(),
            maxAttempts = 40,
            maxGenTime = 10f,
            maxSearchNodes = 100000,
            seed = 42
        };
        generator.clearExistingRooms = true;
        generator.generateOnStart = false;

        generator.Generate();
        yield return null;

        Assert.IsNotNull(generator.LastResult);
        Assert.IsTrue(generator.LastResult.Success, generator.LastResult.FailureReason);

        RoomData[] instances = root.GetComponentsInChildren<RoomData>()
            .Where(r => r.gameObject != prefab.gameObject)
            .ToArray();
        Assert.AreEqual(generator.LastPlan.Placements.Count, instances.Length);

        foreach (RoomData room in instances)
        {
            Assert.IsNotNull(room.isDoor);
            Assert.AreEqual(room.possibleDoors.Length, room.isDoor.Length);
            if (room.virtualCam != null)
            {
                Assert.AreEqual(-10f, room.virtualCam.transform.position.z, 0.001f);
                Assert.AreEqual(Quaternion.identity, room.virtualCam.transform.rotation);
            }
        }

        var cells = new HashSet<Vector2Int>();
        foreach (RoomPlacement placement in generator.LastPlan.Placements)
        {
            foreach (Vector2Int cell in placement.OccupiedCells())
            {
                Assert.IsTrue(cells.Add(cell), $"Overlap at {cell}");
            }
        }

        Object.Destroy(root);
        Object.Destroy(player);
        Object.Destroy(prefab.gameObject);
    }

    private static RoomData BuildHallPrefab()
    {
        var go = new GameObject("HallPrefab");
        var room = go.AddComponent<RoomData>();
        room.spacesTaken = new[] { new Vector2Int(0, 0) };
        room.minDoors = 1;
        room.maxDoors = 4;
        room.roomWeight = 5;
        room.roomType = RoomType.Normal;
        room.occurrence = new IntRange(0, 99);
        room.minGraphDepth = 0;
        room.allowedOrientations = new[]
        {
            MirrorOrientation.Identity,
            MirrorOrientation.FlipHorizontal,
            MirrorOrientation.FlipVertical,
            MirrorOrientation.FlipBoth
        };

        var cam = new GameObject("CM Camera");
        cam.transform.SetParent(go.transform);
        cam.transform.localPosition = new Vector3(0f, 0f, -10f);
        room.virtualCam = cam;

        room.possibleDoors = new[]
        {
            MakeDoor(go, "N", RoomData.Connection.North, new Vector2Int(0, 1)),
            MakeDoor(go, "W", RoomData.Connection.West, new Vector2Int(-1, 0)),
            MakeDoor(go, "S", RoomData.Connection.South, new Vector2Int(0, -1)),
            MakeDoor(go, "E", RoomData.Connection.East, new Vector2Int(1, 0))
        };

        return room;
    }

    private static RoomData.Doors MakeDoor(GameObject parent, string name, RoomData.Connection connection, Vector2Int vector)
    {
        var door = new GameObject(name);
        // Prefer the project Door tag when present; otherwise leave untagged for PlayMode harnesses.
        try
        {
            door.tag = "Door";
        }
        catch (UnityException)
        {
            // TagManager may not define Door in isolated test clones.
        }

        door.transform.SetParent(parent.transform);
        door.AddComponent<TileSpawn>().spawnChance = 0f;
        return new RoomData.Doors(door, connection, vector);
    }
}
