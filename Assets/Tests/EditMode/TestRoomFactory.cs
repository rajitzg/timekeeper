using UnityEngine;

public static class TestRoomFactory
{
    public static RoomDefinition Hall(string id = "Hall", RoomType type = RoomType.Normal, IntRange? occurrence = null, int minDepth = 0, int weight = 5)
    {
        return new RoomDefinition
        {
            Id = id,
            Type = type,
            SpacesTaken = new[] { new Vector2Int(0, 0) },
            PossibleDoors = new[]
            {
                new DoorDefinition(0, RoomData.Connection.North, new Vector2Int(0, 1)),
                new DoorDefinition(1, RoomData.Connection.West, new Vector2Int(-1, 0)),
                new DoorDefinition(2, RoomData.Connection.South, new Vector2Int(0, -1)),
                new DoorDefinition(3, RoomData.Connection.East, new Vector2Int(1, 0))
            },
            MinDoors = 1,
            MaxDoors = 4,
            RoomWeight = weight,
            Occurrence = occurrence ?? new IntRange(0, 99),
            MinGraphDepth = minDepth,
            AllowedOrientations = new[]
            {
                MirrorOrientation.Identity,
                MirrorOrientation.FlipHorizontal,
                MirrorOrientation.FlipVertical,
                MirrorOrientation.FlipBoth
            }
        };
    }

    public static RoomDefinition LongHall(string id = "LongHall", RoomType type = RoomType.Normal, IntRange? occurrence = null, int minDepth = 0)
    {
        return new RoomDefinition
        {
            Id = id,
            Type = type,
            SpacesTaken = new[] { new Vector2Int(0, 0), new Vector2Int(1, 0) },
            PossibleDoors = new[]
            {
                new DoorDefinition(0, RoomData.Connection.West, new Vector2Int(-1, 0)),
                new DoorDefinition(1, RoomData.Connection.East, new Vector2Int(2, 0)),
                new DoorDefinition(2, RoomData.Connection.North, new Vector2Int(1, 1))
            },
            MinDoors = 2,
            MaxDoors = 3,
            RoomWeight = 2,
            Occurrence = occurrence ?? new IntRange(0, 20),
            MinGraphDepth = minDepth,
            AllowedOrientations = new[]
            {
                MirrorOrientation.Identity,
                MirrorOrientation.FlipHorizontal,
                MirrorOrientation.FlipVertical,
                MirrorOrientation.FlipBoth
            }
        };
    }

    public static RoomDefinition BigHall(string id = "BigHall", RoomType type = RoomType.Normal, IntRange? occurrence = null, int minDepth = 0)
    {
        return new RoomDefinition
        {
            Id = id,
            Type = type,
            SpacesTaken = new[]
            {
                new Vector2Int(0, 0),
                new Vector2Int(1, 0),
                new Vector2Int(0, 1),
                new Vector2Int(1, 1)
            },
            PossibleDoors = new[]
            {
                new DoorDefinition(0, RoomData.Connection.South, new Vector2Int(0, -1)),
                new DoorDefinition(1, RoomData.Connection.South, new Vector2Int(1, -1)),
                new DoorDefinition(2, RoomData.Connection.West, new Vector2Int(-1, 0)),
                new DoorDefinition(3, RoomData.Connection.West, new Vector2Int(-1, 1)),
                new DoorDefinition(4, RoomData.Connection.North, new Vector2Int(0, 2)),
                new DoorDefinition(5, RoomData.Connection.North, new Vector2Int(1, 2)),
                new DoorDefinition(6, RoomData.Connection.East, new Vector2Int(2, 0)),
                new DoorDefinition(7, RoomData.Connection.East, new Vector2Int(2, 1))
            },
            MinDoors = 1,
            MaxDoors = 3,
            RoomWeight = 2,
            Occurrence = occurrence ?? new IntRange(0, 10),
            MinGraphDepth = minDepth,
            AllowedOrientations = new[]
            {
                MirrorOrientation.Identity,
                MirrorOrientation.FlipHorizontal,
                MirrorOrientation.FlipVertical,
                MirrorOrientation.FlipBoth
            }
        };
    }

    public static LevelGenerationSettings DefaultSettings(
        IntRange? roomsPerDoor = null,
        IntRange? startDoors = null,
        params RoomTypeQuota[] quotas)
    {
        return new LevelGenerationSettings
        {
            roomSize = new Vector2Int(16, 9),
            startDoorCount = startDoors ?? new IntRange(4, 4),
            roomsPerStartDoor = roomsPerDoor ?? new IntRange(2, 3),
            typeQuotas = quotas ?? System.Array.Empty<RoomTypeQuota>(),
            maxAttempts = 32,
            maxGenTime = 10f,
            maxSearchNodes = 100000,
            seed = 1
        };
    }
}
