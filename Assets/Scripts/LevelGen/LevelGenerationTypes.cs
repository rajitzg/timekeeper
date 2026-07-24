using System;
using System.Collections.Generic;
using UnityEditor.EditorTools;
using UnityEngine;

/// <summary>
/// Pure-data types and integer mirror math for level layout planning.
/// Prefab quaternions are derived only at materialization time.
/// </summary>
public enum RoomType
{
    Normal = 0,
    Special = 1,
    Trap = 2,
    End = 3
}

[Serializable]
public struct IntRange
{
    public int min;
    public int max;

    public IntRange(int min, int max)
    {
        this.min = min;
        this.max = max;
    }

    public bool IsValid => min >= 0 && max >= min;

    public bool Contains(int value) => value >= min && value <= max;

    public int Sample(System.Random random)
    {
        if (!IsValid)
        {
            throw new InvalidOperationException($"Invalid IntRange [{min}, {max}]");
        }

        return random.Next(min, max + 1);
    }

    public override string ToString() => $"[{min}, {max}]";
}

/// <summary>
/// Authored mirror options matching X/Y 180° prefab transforms.
/// Identity, FlipHorizontal (Y=180), FlipVertical (X=180), FlipBoth (X=180,Y=180).
/// </summary>
public enum MirrorOrientation
{
    Identity = 0,
    FlipHorizontal = 1,
    FlipVertical = 2,
    FlipBoth = 3
}

public static class MirrorMath
{
    public static Vector2Int TransformCell(Vector2Int cell, MirrorOrientation orientation)
    {
        switch (orientation)
        {
            case MirrorOrientation.Identity:
                return cell;
            case MirrorOrientation.FlipHorizontal:
                return new Vector2Int(-cell.x, cell.y);
            case MirrorOrientation.FlipVertical:
                return new Vector2Int(cell.x, -cell.y);
            case MirrorOrientation.FlipBoth:
                return new Vector2Int(-cell.x, -cell.y);
            default:
                throw new ArgumentOutOfRangeException(nameof(orientation), orientation, null);
        }
    }

    public static RoomData.Connection TransformConnection(RoomData.Connection connection, MirrorOrientation orientation)
    {
        int value = (int)connection;
        bool flipVerticalPair = orientation == MirrorOrientation.FlipVertical || orientation == MirrorOrientation.FlipBoth;
        bool flipHorizontalPair = orientation == MirrorOrientation.FlipHorizontal || orientation == MirrorOrientation.FlipBoth;

        // North/South (even) flip under vertical mirror; West/East (odd) flip under horizontal mirror.
        if ((value % 2 == 0 && flipVerticalPair) || (value % 2 == 1 && flipHorizontalPair))
        {
            value = (value + 2) % 4;
        }

        return (RoomData.Connection)value;
    }

    public static RoomData.Connection Opposite(RoomData.Connection connection)
    {
        return (RoomData.Connection)(((int)connection + 2) % 4);
    }

    public static Quaternion ToQuaternion(MirrorOrientation orientation)
    {
        switch (orientation)
        {
            case MirrorOrientation.Identity:
                return Quaternion.identity;
            case MirrorOrientation.FlipHorizontal:
                return Quaternion.Euler(0f, 180f, 0f);
            case MirrorOrientation.FlipVertical:
                return Quaternion.Euler(180f, 0f, 0f);
            case MirrorOrientation.FlipBoth:
                return Quaternion.Euler(180f, 180f, 0f);
            default:
                throw new ArgumentOutOfRangeException(nameof(orientation), orientation, null);
        }
    }

    public static IEnumerable<MirrorOrientation> AllOrientations()
    {
        yield return MirrorOrientation.Identity;
        yield return MirrorOrientation.FlipHorizontal;
        yield return MirrorOrientation.FlipVertical;
        yield return MirrorOrientation.FlipBoth;
    }
}

[Serializable]
public struct DoorDefinition
{
    public int authorIndex;
    public RoomData.Connection connection;
    public Vector2Int vector;

    public DoorDefinition(int authorIndex, RoomData.Connection connection, Vector2Int vector)
    {
        this.authorIndex = authorIndex;
        this.connection = connection;
        this.vector = vector;
    }

    public DoorDefinition Transformed(MirrorOrientation orientation)
    {
        return new DoorDefinition(
            authorIndex,
            MirrorMath.TransformConnection(connection, orientation),
            MirrorMath.TransformCell(vector, orientation));
    }
}

public sealed class RoomDefinition
{
    public string Id;
    public RoomType Type;
    public Vector2Int[] SpacesTaken;
    public DoorDefinition[] PossibleDoors;
    public int MinDoors;
    public int MaxDoors;
    public int RoomWeight;
    public IntRange Occurrence;
    public int MinGraphDepth;
    public MirrorOrientation[] AllowedOrientations;
    public RoomData Prefab;

    public Vector2Int[] TransformedSpaces(MirrorOrientation orientation)
    {
        var result = new Vector2Int[SpacesTaken.Length];
        for (int i = 0; i < SpacesTaken.Length; i++)
        {
            result[i] = MirrorMath.TransformCell(SpacesTaken[i], orientation);
        }

        return result;
    }

    public DoorDefinition[] TransformedDoors(MirrorOrientation orientation)
    {
        var result = new DoorDefinition[PossibleDoors.Length];
        for (int i = 0; i < PossibleDoors.Length; i++)
        {
            result[i] = PossibleDoors[i].Transformed(orientation);
        }

        return result;
    }
}

public sealed class RoomPlacement
{
    public RoomDefinition Room;
    public MirrorOrientation Orientation;
    public Vector2Int Translation;
    public bool[] ActiveDoorsByAuthorIndex;
    public int GraphDepth;
    public int BranchIndex;
    public int ParentPlacementIndex;
    public int PlacementIndex;

    public IEnumerable<Vector2Int> OccupiedCells()
    {
        foreach (Vector2Int cell in Room.TransformedSpaces(Orientation))
        {
            yield return cell + Translation;
        }
    }

    public DoorDefinition[] TransformedDoors()
    {
        return Room.TransformedDoors(Orientation);
    }
}

public sealed class BranchPlan
{
    public RoomData.Connection Side;
    public int StartDoorAuthorIndex;
    public Vector2Int StartDoorWorldCell;
    public int TargetRoomCount;
    public Dictionary<RoomType, int> TypeTargets;
    public Dictionary<string, int> PrefabTargets;
}

public sealed class LevelPlan
{
    public int Seed;
    public RoomPlacement Start;
    public List<RoomPlacement> Placements = new List<RoomPlacement>();
    public List<BranchPlan> Branches = new List<BranchPlan>();
}

public sealed class PlanResult
{
    public bool Success;
    public LevelPlan Plan;
    public string FailureReason;
    public int Seed;

    public static PlanResult Ok(LevelPlan plan)
    {
        return new PlanResult { Success = true, Plan = plan, Seed = plan.Seed };
    }

    public static PlanResult Fail(int seed, string reason)
    {
        return new PlanResult { Success = false, Seed = seed, FailureReason = reason };
    }
}

[Serializable]
public struct RoomTypeQuota
{
    public RoomType type;
    public IntRange count;
}

[Serializable]
public class LevelGenerationSettings
{
    [Tooltip("World units per logical grid cell.")]
    public Vector2Int roomSize = new Vector2Int(16, 9);

    [Tooltip("Starting room coordinates.")]
    public Vector2 startPosition = new Vector2(0, 0);

    [Tooltip("Fixed special starting room prefab.")]
    public RoomData startRoom;

    [Tooltip("Rooms that may appear in branches (not including the start room unless also listed).")]
    public RoomData[] roomOptions = Array.Empty<RoomData>();

    [Tooltip("Inclusive count of active start doors. Must be at least 4 so every cardinal side can be covered.")]
    public IntRange startDoorCount = new IntRange(4, 4);

    [Tooltip("Exact rooms placed for each selected starting door (start room excluded).")]
    public IntRange roomsPerStartDoor = new IntRange(3, 6);

    [Tooltip("Global room-type quotas distributed across branches.")]
    public RoomTypeQuota[] typeQuotas = Array.Empty<RoomTypeQuota>();

    [Tooltip("Maximum whole-layout retries.")]
    public int maxAttempts = 64;

    [Tooltip("Maximum wall-clock seconds for generation.")]
    public float maxGenTime = 10f;

    [Tooltip("Maximum backtracking node expansions per attempt.")]
    public int maxSearchNodes = 50000;

    [Tooltip("Optional fixed seed. Negative means randomize.")]
    public int seed = -1;
}
