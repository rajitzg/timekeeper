using System;
using NUnit.Framework;
using UnityEngine;

public class RoomAuthoringTests
{
    private GameObject host;

    [SetUp]
    public void SetUp()
    {
        host = new GameObject("RoomHost");
    }

    [TearDown]
    public void TearDown()
    {
        UnityEngine.Object.DestroyImmediate(host);
    }

    private RoomData CreateRoom()
    {
        return host.AddComponent<RoomData>();
    }

    private static GameObject DoorChild(GameObject parent, string name)
    {
        var door = new GameObject(name);
        door.transform.SetParent(parent.transform);
        door.AddComponent<TileSpawn>();
        return door;
    }

    [Test]
    public void ToDefinition_ValidHallShape_Succeeds()
    {
        RoomData room = CreateRoom();
        room.spacesTaken = new[] { new Vector2Int(0, 0) };
        room.possibleDoors = new[]
        {
            new RoomData.Doors(DoorChild(host, "N"), RoomData.Connection.North, new Vector2Int(0, 1)),
            new RoomData.Doors(DoorChild(host, "W"), RoomData.Connection.West, new Vector2Int(-1, 0)),
            new RoomData.Doors(DoorChild(host, "S"), RoomData.Connection.South, new Vector2Int(0, -1)),
            new RoomData.Doors(DoorChild(host, "E"), RoomData.Connection.East, new Vector2Int(1, 0))
        };
        room.minDoors = 1;
        room.maxDoors = 4;
        room.occurrence = new IntRange(0, 10);
        room.allowedOrientations = new[] { MirrorOrientation.Identity };

        RoomDefinition def = room.ToDefinition();
        Assert.AreEqual(1, def.SpacesTaken.Length);
        Assert.AreEqual(4, def.PossibleDoors.Length);
    }

    [Test]
    public void ValidateAuthoring_DuplicateFootprint_Fails()
    {
        RoomData room = CreateRoom();
        room.spacesTaken = new[] { new Vector2Int(0, 0), new Vector2Int(0, 0) };
        room.possibleDoors = new[]
        {
            new RoomData.Doors(DoorChild(host, "N"), RoomData.Connection.North, new Vector2Int(0, 1))
        };
        room.minDoors = 1;
        room.maxDoors = 1;
        room.allowedOrientations = new[] { MirrorOrientation.Identity };

        Assert.That(room.ValidateAuthoring(), Does.Contain("Duplicate"));
    }

    [Test]
    public void ValidateAuthoring_DetachedDoor_Fails()
    {
        RoomData room = CreateRoom();
        room.spacesTaken = new[] { new Vector2Int(0, 0) };
        room.possibleDoors = new[]
        {
            new RoomData.Doors(DoorChild(host, "Far"), RoomData.Connection.North, new Vector2Int(5, 5))
        };
        room.minDoors = 1;
        room.maxDoors = 1;
        room.allowedOrientations = new[] { MirrorOrientation.Identity };

        Assert.That(room.ValidateAuthoring(), Does.Contain("not adjacent"));
    }

    [Test]
    public void ValidateAuthoring_ImpossibleDoorCount_Fails()
    {
        RoomData room = CreateRoom();
        room.spacesTaken = new[] { new Vector2Int(0, 0) };
        room.possibleDoors = new[]
        {
            new RoomData.Doors(DoorChild(host, "N"), RoomData.Connection.North, new Vector2Int(0, 1))
        };
        room.minDoors = 2;
        room.maxDoors = 3;
        room.allowedOrientations = new[] { MirrorOrientation.Identity };

        Assert.That(room.ValidateAuthoring(), Does.Contain("Invalid door range"));
    }

    [Test]
    public void ValidateAuthoring_InvalidOccurrence_Fails()
    {
        RoomData room = CreateRoom();
        room.spacesTaken = new[] { new Vector2Int(0, 0) };
        room.possibleDoors = new[]
        {
            new RoomData.Doors(DoorChild(host, "N"), RoomData.Connection.North, new Vector2Int(0, 1))
        };
        room.minDoors = 1;
        room.maxDoors = 1;
        room.occurrence = new IntRange(5, 1);
        room.allowedOrientations = new[] { MirrorOrientation.Identity };

        Assert.That(room.ValidateAuthoring(), Does.Contain("occurrence"));
    }

    [Test]
    public void ToDefinition_ThrowsOnInvalid()
    {
        RoomData room = CreateRoom();
        room.spacesTaken = Array.Empty<Vector2Int>();
        room.possibleDoors = Array.Empty<RoomData.Doors>();
        Assert.Throws<InvalidOperationException>(() => room.ToDefinition());
    }
}
