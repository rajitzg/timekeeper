using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Seeded, constraint-aware layout planner. Builds a complete LevelPlan in memory
/// before any prefabs are instantiated.
/// </summary>
public sealed class LevelLayoutPlanner
{
    private readonly LevelGenerationSettings settings;
    private readonly RoomDefinition startDefinition;
    private readonly List<RoomDefinition> roomPool;
    private readonly System.Random random;

    private HashSet<Vector2Int> occupied;
    private HashSet<Vector2Int> reservedDoors;
    private Dictionary<string, int> remainingPrefab;
    private int searchNodes;
    private int maxSearchNodes;
    private string lastFailure;

    public LevelLayoutPlanner(
        LevelGenerationSettings settings,
        RoomDefinition startDefinition,
        IEnumerable<RoomDefinition> roomPool,
        System.Random random)
    {
        this.settings = settings ?? throw new ArgumentNullException(nameof(settings));
        this.startDefinition = startDefinition ?? throw new ArgumentNullException(nameof(startDefinition));
        this.roomPool = roomPool?.ToList() ?? throw new ArgumentNullException(nameof(roomPool));
        this.random = random ?? throw new ArgumentNullException(nameof(random));
    }

    public static string ValidateSettings(
        LevelGenerationSettings settings,
        RoomDefinition startDefinition,
        IReadOnlyList<RoomDefinition> roomPool)
    {
        if (settings == null) return "Settings are null.";
        if (startDefinition == null) return "Start room definition is null.";
        if (roomPool == null || roomPool.Count == 0) return "Room pool is empty.";
        if (!settings.startDoorCount.IsValid) return $"Invalid startDoorCount {settings.startDoorCount}.";
        if (settings.startDoorCount.min < 4) return "startDoorCount.min must be >= 4 to cover every cardinal side.";
        if (!settings.roomsPerStartDoor.IsValid) return $"Invalid roomsPerStartDoor {settings.roomsPerStartDoor}.";
        if (settings.roomsPerStartDoor.min < 1) return "roomsPerStartDoor.min must be >= 1.";
        if (settings.maxAttempts < 1) return "maxAttempts must be >= 1.";
        if (settings.maxSearchNodes < 1) return "maxSearchNodes must be >= 1.";

        foreach (RoomData.Connection side in Enum.GetValues(typeof(RoomData.Connection)))
        {
            bool hasSide = false;
            foreach (MirrorOrientation orientation in startDefinition.AllowedOrientations)
            {
                foreach (DoorDefinition door in startDefinition.TransformedDoors(orientation))
                {
                    if (door.connection == side)
                    {
                        hasSide = true;
                        break;
                    }
                }

                if (hasSide) break;
            }

            if (!hasSide)
            {
                return $"Start room '{startDefinition.Id}' has no authored door that can face {side} under allowed mirrors.";
            }
        }

        int maxBranchCapacity = settings.startDoorCount.max * settings.roomsPerStartDoor.max;
        int minBranchCapacity = settings.startDoorCount.min * settings.roomsPerStartDoor.min;
        int minQuotaTotal = 0;
        int maxQuotaTotal = 0;

        if (settings.typeQuotas != null)
        {
            foreach (RoomTypeQuota quota in settings.typeQuotas)
            {
                if (!quota.count.IsValid)
                {
                    return $"Invalid quota for type {quota.type}: {quota.count}.";
                }

                minQuotaTotal += quota.count.min;
                maxQuotaTotal += quota.count.max;

                bool hasTemplate = roomPool.Any(r => r.Type == quota.type);
                if (quota.count.max > 0 && !hasTemplate)
                {
                    return $"No room template can satisfy required type {quota.type}.";
                }
            }
        }

        if (minQuotaTotal > maxBranchCapacity)
        {
            return $"Minimum type quotas ({minQuotaTotal}) exceed maximum branch capacity ({maxBranchCapacity}).";
        }

        if (maxQuotaTotal > 0 && maxQuotaTotal < minBranchCapacity)
        {
            // Quotas need not cover every normal room; only reject when forced specials exceed capacity (above).
        }

        foreach (RoomDefinition room in roomPool)
        {
            if (!room.Occurrence.IsValid)
            {
                return $"Room '{room.Id}' has invalid occurrence {room.Occurrence}.";
            }

            if (room.AllowedOrientations == null || room.AllowedOrientations.Length == 0)
            {
                return $"Room '{room.Id}' has no allowed orientations.";
            }
        }

        return null;
    }

    public PlanResult TryPlan(int seed)
    {
        searchNodes = 0;
        maxSearchNodes = settings.maxSearchNodes;
        lastFailure = null;

        string validation = ValidateSettings(settings, startDefinition, roomPool);
        if (validation != null)
        {
            return PlanResult.Fail(seed, validation);
        }

        MirrorOrientation startOrientation = startDefinition.AllowedOrientations[random.Next(startDefinition.AllowedOrientations.Length)];
        List<DoorDefinition> selectedStartDoors = SelectStartDoors(startOrientation);
        if (selectedStartDoors == null)
        {
            return PlanResult.Fail(seed, lastFailure ?? "Failed to select start doors.");
        }

        var plan = new LevelPlan { Seed = seed };
        var startActive = new bool[startDefinition.PossibleDoors.Length];
        foreach (DoorDefinition door in selectedStartDoors)
        {
            startActive[door.authorIndex] = true;
        }

        plan.Start = new RoomPlacement
        {
            Room = startDefinition,
            Orientation = startOrientation,
            Translation = Vector2Int.zero,
            ActiveDoorsByAuthorIndex = startActive,
            GraphDepth = 0,
            BranchIndex = -1,
            ParentPlacementIndex = -1,
            PlacementIndex = 0
        };
        plan.Placements.Add(plan.Start);

        occupied = new HashSet<Vector2Int>(plan.Start.OccupiedCells());
        reservedDoors = new HashSet<Vector2Int>();
        foreach (DoorDefinition door in startDefinition.TransformedDoors(startOrientation))
        {
            if (startActive[door.authorIndex])
            {
                reservedDoors.Add(door.vector); // start translation is zero
            }
        }

        // Sample branch sizes and global inventories.
        var branchSizes = new List<int>(selectedStartDoors.Count);
        int totalRooms = 0;
        foreach (DoorDefinition _ in selectedStartDoors)
        {
            int size = settings.roomsPerStartDoor.Sample(random);
            branchSizes.Add(size);
            totalRooms += size;
        }

        Dictionary<RoomType, int> typeTargets = SampleTypeTargets(totalRooms);
        if (typeTargets == null)
        {
            return PlanResult.Fail(seed, lastFailure ?? "Failed to sample type targets.");
        }

        if (!ValidateOccurrenceFeasibility(typeTargets))
        {
            return PlanResult.Fail(seed, lastFailure ?? "Occurrence ranges are infeasible for type quotas.");
        }

        // Prefab budgets are occurrence maxima; exact prefab picks happen during placement.
        remainingPrefab = new Dictionary<string, int>();
        foreach (RoomDefinition room in roomPool)
        {
            remainingPrefab[room.Id] = room.Occurrence.max;
        }

        List<Dictionary<RoomType, int>> perBranchTypes = DistributeTypeTargetsEvenly(branchSizes, typeTargets);
        if (perBranchTypes == null)
        {
            return PlanResult.Fail(seed, lastFailure ?? "Failed to distribute type quotas across branches.");
        }

        for (int i = 0; i < selectedStartDoors.Count; i++)
        {
            DoorDefinition door = selectedStartDoors[i];
            plan.Branches.Add(new BranchPlan
            {
                Side = door.connection,
                StartDoorAuthorIndex = door.authorIndex,
                StartDoorWorldCell = door.vector,
                TargetRoomCount = branchSizes[i],
                TypeTargets = perBranchTypes[i],
                PrefabTargets = remainingPrefab
            });
        }

        // Place longest branches first so deep-restricted rooms have more room to settle.
        List<int> branchOrder = Enumerable.Range(0, plan.Branches.Count)
            .OrderByDescending(i => plan.Branches[i].TargetRoomCount)
            .ToList();

        foreach (int branchIndex in branchOrder)
        {
            BranchPlan branch = plan.Branches[branchIndex];
            DoorDefinition startDoor = selectedStartDoors[branchIndex];
            Dictionary<RoomType, int> branchTypeRemaining = CloneTypeCounts(branch.TypeTargets);

            RoomData.Connection requiredConnection = MirrorMath.Opposite(startDoor.connection);
            Vector2Int necessaryLocation = startDoor.vector;

            if (!PlaceBranch(
                    plan,
                    branchIndex,
                    branch,
                    necessaryLocation,
                    requiredConnection,
                    parentPlacementIndex: 0,
                    graphDepth: 1,
                    roomsRemaining: branch.TargetRoomCount,
                    branchTypeRemaining))
            {
                return PlanResult.Fail(seed, lastFailure ?? $"Failed to place branch {branch.Side}.");
            }

            foreach (KeyValuePair<RoomType, int> kv in branchTypeRemaining)
            {
                if (kv.Value != 0)
                {
                    return PlanResult.Fail(seed, $"Branch {branch.Side} unfinished type budget for {kv.Key}: {kv.Value} left.");
                }
            }
        }

        // Verify exact global quotas and occurrence minima.
        var placedByType = plan.Placements.Skip(1).GroupBy(p => p.Room.Type).ToDictionary(g => g.Key, g => g.Count());
        foreach (KeyValuePair<RoomType, int> kv in typeTargets)
        {
            int placed = placedByType.TryGetValue(kv.Key, out int c) ? c : 0;
            if (placed != kv.Value)
            {
                return PlanResult.Fail(seed, $"Type quota mismatch for {kv.Key}: placed {placed}, target {kv.Value}.");
            }
        }

        foreach (RoomDefinition room in roomPool)
        {
            int placed = plan.Placements.Count(p => p.PlacementIndex > 0 && p.Room.Id == room.Id);
            if (placed < room.Occurrence.min || placed > room.Occurrence.max)
            {
                return PlanResult.Fail(seed, $"Prefab '{room.Id}' placed {placed}, allowed {room.Occurrence}.");
            }
        }

        if (plan.Placements.Count - 1 != totalRooms)
        {
            return PlanResult.Fail(seed, $"Room count mismatch: placed {plan.Placements.Count - 1}, target {totalRooms}.");
        }

        return PlanResult.Ok(plan);
    }

    private bool ValidateOccurrenceFeasibility(Dictionary<RoomType, int> typeTargets)
    {
        foreach (KeyValuePair<RoomType, int> typeKv in typeTargets)
        {
            if (typeKv.Value <= 0) continue;
            List<RoomDefinition> ofType = roomPool.Where(r => r.Type == typeKv.Key).ToList();
            if (ofType.Count == 0)
            {
                lastFailure = $"No prefabs available for type {typeKv.Key}.";
                return false;
            }

            int minSum = ofType.Sum(r => r.Occurrence.min);
            int maxSum = ofType.Sum(r => r.Occurrence.max);
            if (minSum > typeKv.Value)
            {
                lastFailure = $"Minimum occurrences for type {typeKv.Key} ({minSum}) exceed type quota {typeKv.Value}.";
                return false;
            }

            if (maxSum < typeKv.Value)
            {
                lastFailure = $"Maximum occurrences for type {typeKv.Key} ({maxSum}) below type quota {typeKv.Value}.";
                return false;
            }
        }

        return true;
    }

    private List<DoorDefinition> SelectStartDoors(MirrorOrientation orientation)
    {
        DoorDefinition[] transformed = startDefinition.TransformedDoors(orientation);
        var bySide = new Dictionary<RoomData.Connection, List<DoorDefinition>>();
        foreach (RoomData.Connection side in Enum.GetValues(typeof(RoomData.Connection)))
        {
            bySide[side] = new List<DoorDefinition>();
        }

        foreach (DoorDefinition door in transformed)
        {
            bySide[door.connection].Add(door);
        }

        foreach (KeyValuePair<RoomData.Connection, List<DoorDefinition>> kv in bySide)
        {
            if (kv.Value.Count == 0)
            {
                lastFailure = $"Start orientation {orientation} has no door facing {kv.Key}.";
                return null;
            }
        }

        int doorCount = settings.startDoorCount.Sample(random);
        doorCount = Math.Max(4, Math.Min(doorCount, transformed.Length));

        var selected = new List<DoorDefinition>(doorCount);
        var usedAuthor = new HashSet<int>();

        foreach (RoomData.Connection side in Enum.GetValues(typeof(RoomData.Connection)))
        {
            List<DoorDefinition> options = bySide[side];
            DoorDefinition pick = options[random.Next(options.Count)];
            selected.Add(pick);
            usedAuthor.Add(pick.authorIndex);
        }

        var extras = transformed.Where(d => !usedAuthor.Contains(d.authorIndex)).ToList();
        Shuffle(extras);
        int extrasNeeded = doorCount - selected.Count;
        for (int i = 0; i < extrasNeeded && i < extras.Count; i++)
        {
            selected.Add(extras[i]);
        }

        if (selected.Count < 4)
        {
            lastFailure = "Could not select at least one start door per cardinal side.";
            return null;
        }

        return selected;
    }

    private Dictionary<RoomType, int> SampleTypeTargets(int totalRooms)
    {
        var targets = new Dictionary<RoomType, int>();
        int assignedSpecial = 0;
        IntRange? normalQuota = null;

        if (settings.typeQuotas != null)
        {
            foreach (RoomTypeQuota quota in settings.typeQuotas)
            {
                if (quota.type == RoomType.Normal)
                {
                    normalQuota = quota.count;
                    continue;
                }

                int count = quota.count.Sample(random);
                targets[quota.type] = count;
                assignedSpecial += count;
            }
        }

        if (assignedSpecial > totalRooms)
        {
            lastFailure = $"Sampled non-normal type quotas ({assignedSpecial}) exceed total rooms ({totalRooms}).";
            return null;
        }

        int normal = totalRooms - assignedSpecial;
        if (normalQuota.HasValue && !normalQuota.Value.Contains(normal))
        {
            // Resample is complex; reject this attempt so the outer retry can try again.
            lastFailure =
                $"Implied Normal count {normal} is outside configured Normal quota {normalQuota.Value}.";
            return null;
        }

        targets[RoomType.Normal] = normal;
        return targets;
    }

    /// <summary>
    /// Splits global type quotas across branches as evenly as possible (counts differ by at most 1
    /// when capacity allows), respecting per-branch room counts and min graph depth for each type.
    /// Non-normal types are assigned first; Normal fills remaining capacity.
    /// </summary>
    private List<Dictionary<RoomType, int>> DistributeTypeTargetsEvenly(
        List<int> branchSizes,
        Dictionary<RoomType, int> globalTypeTargets)
    {
        int branchCount = branchSizes.Count;
        var result = new List<Dictionary<RoomType, int>>(branchCount);
        var capacityLeft = branchSizes.ToArray();

        for (int i = 0; i < branchCount; i++)
        {
            var counts = new Dictionary<RoomType, int>();
            foreach (RoomType type in Enum.GetValues(typeof(RoomType)))
            {
                counts[type] = 0;
            }

            result.Add(counts);
        }

        // Assign interesting types first so Normal absorbs leftover capacity.
        List<RoomType> typeOrder = globalTypeTargets.Keys
            .OrderBy(t => t == RoomType.Normal ? 1 : 0)
            .ThenByDescending(t => globalTypeTargets[t])
            .ToList();

        foreach (RoomType type in typeOrder)
        {
            if (!globalTypeTargets.TryGetValue(type, out int count) || count <= 0)
            {
                continue;
            }

            int minDepthForType = MinGraphDepthForType(type);
            for (int n = 0; n < count; n++)
            {
                int bestBranch = -1;
                int bestAssigned = int.MaxValue;
                int bestCapacity = -1;

                for (int i = 0; i < branchCount; i++)
                {
                    if (capacityLeft[i] <= 0) continue;
                    if (branchSizes[i] < minDepthForType) continue;

                    int assigned = result[i][type];
                    if (assigned < bestAssigned ||
                        (assigned == bestAssigned && capacityLeft[i] > bestCapacity))
                    {
                        bestAssigned = assigned;
                        bestCapacity = capacityLeft[i];
                        bestBranch = i;
                    }
                }

                if (bestBranch < 0)
                {
                    lastFailure =
                        $"Cannot distribute type {type} evenly: no branch has capacity and min depth {minDepthForType}.";
                    return null;
                }

                result[bestBranch][type]++;
                capacityLeft[bestBranch]--;
            }
        }

        for (int i = 0; i < branchCount; i++)
        {
            if (capacityLeft[i] != 0)
            {
                lastFailure = $"Branch {i} has {capacityLeft[i]} unfilled slots after type distribution.";
                return null;
            }

            if (result[i].Values.Sum() != branchSizes[i])
            {
                lastFailure = $"Branch {i} type sum {result[i].Values.Sum()} != size {branchSizes[i]}.";
                return null;
            }
        }

        return result;
    }

    private int MinGraphDepthForType(RoomType type)
    {
        int minDepth = int.MaxValue;
        foreach (RoomDefinition room in roomPool)
        {
            if (room.Type == type)
            {
                minDepth = Math.Min(minDepth, room.MinGraphDepth);
            }
        }

        return minDepth == int.MaxValue ? 0 : minDepth;
    }

    private static Dictionary<RoomType, int> CloneTypeCounts(Dictionary<RoomType, int> source)
    {
        var clone = new Dictionary<RoomType, int>(source.Count);
        foreach (KeyValuePair<RoomType, int> kv in source)
        {
            clone[kv.Key] = kv.Value;
        }

        return clone;
    }

    private bool PlaceBranch(
        LevelPlan plan,
        int branchIndex,
        BranchPlan branch,
        Vector2Int necessaryLocation,
        RoomData.Connection requiredConnection,
        int parentPlacementIndex,
        int graphDepth,
        int roomsRemaining,
        Dictionary<RoomType, int> branchTypeRemaining)
    {
        if (roomsRemaining <= 0)
        {
            return true;
        }

        searchNodes++;
        if (searchNodes > maxSearchNodes)
        {
            lastFailure = $"Search node budget exceeded ({maxSearchNodes}).";
            return false;
        }

        List<Candidate> candidates = EnumerateCandidates(
            necessaryLocation,
            requiredConnection,
            graphDepth,
            roomsRemaining,
            branch,
            branchTypeRemaining);

        if (candidates.Count == 0)
        {
            lastFailure = $"No candidates at depth {graphDepth} for branch {branch.Side} needing {roomsRemaining} rooms via {requiredConnection} at {necessaryLocation}.";
            return false;
        }

        // Weighted shuffle by remaining type count * roomWeight.
        OrderCandidatesWeighted(candidates);

        foreach (Candidate candidate in candidates)
        {
            // Choose outgoing door subset and partition remaining budget.
            List<DoorPartition> partitions = BuildDoorPartitions(candidate, roomsRemaining - 1);
            Shuffle(partitions);

            foreach (DoorPartition partition in partitions)
            {
                // Apply placement.
                int placementIndex = plan.Placements.Count;
                var active = new bool[candidate.Room.PossibleDoors.Length];
                active[candidate.IncomingAuthorIndex] = true;
                foreach (var child in partition.Children)
                {
                    active[child.AuthorIndex] = true;
                }

                var placement = new RoomPlacement
                {
                    Room = candidate.Room,
                    Orientation = candidate.Orientation,
                    Translation = candidate.Translation,
                    ActiveDoorsByAuthorIndex = active,
                    GraphDepth = graphDepth,
                    BranchIndex = branchIndex,
                    ParentPlacementIndex = parentPlacementIndex,
                    PlacementIndex = placementIndex
                };

                // Mutate state.
                var addedOccupied = new List<Vector2Int>();
                var addedDoors = new List<Vector2Int>();
                bool stateOk = true;

                foreach (Vector2Int cell in placement.OccupiedCells())
                {
                    if (occupied.Contains(cell))
                    {
                        stateOk = false;
                        break;
                    }

                    // Wedge check relative to branch starting doorway.
                    if (!InWedge(cell - branch.StartDoorWorldCell, branch.Side))
                    {
                        stateOk = false;
                        break;
                    }

                    occupied.Add(cell);
                    addedOccupied.Add(cell);
                }

                if (stateOk)
                {
                    foreach (DoorDefinition door in candidate.TransformedDoors)
                    {
                        if (!active[door.authorIndex]) continue;
                        Vector2Int doorCell = door.vector + candidate.Translation;

                        // Incoming connector may already be reserved by parent.
                        bool isIncoming = door.authorIndex == candidate.IncomingAuthorIndex;
                        if (!isIncoming)
                        {
                            if (occupied.Contains(doorCell))
                            {
                                stateOk = false;
                                break;
                            }

                            if (!reservedDoors.Contains(doorCell))
                            {
                                reservedDoors.Add(doorCell);
                                addedDoors.Add(doorCell);
                            }
                        }
                    }
                }

                if (!stateOk)
                {
                    foreach (Vector2Int cell in addedOccupied) occupied.Remove(cell);
                    foreach (Vector2Int cell in addedDoors) reservedDoors.Remove(cell);
                    continue;
                }

                plan.Placements.Add(placement);
                remainingPrefab[candidate.Room.Id]--;
                branchTypeRemaining[candidate.Room.Type]--;

                bool childrenOk = true;
                for (int i = 0; i < partition.Children.Count; i++)
                {
                    ChildDoor child = partition.Children[i];
                    DoorDefinition transformed = candidate.TransformedDoors.First(d => d.authorIndex == child.AuthorIndex);
                    Vector2Int childLocation = transformed.vector + candidate.Translation;
                    RoomData.Connection childRequired = MirrorMath.Opposite(transformed.connection);

                    if (!PlaceBranch(
                            plan,
                            branchIndex,
                            branch,
                            childLocation,
                            childRequired,
                            placementIndex,
                            graphDepth + 1,
                            child.RoomBudget,
                            branchTypeRemaining))
                    {
                        childrenOk = false;
                        break;
                    }
                }

                if (childrenOk && roomsRemaining - 1 == partition.Children.Sum(c => c.RoomBudget))
                {
                    return true;
                }

                // Backtrack children placements that may have been added.
                while (plan.Placements.Count > placementIndex + 1)
                {
                    UndoPlacement(plan, plan.Placements[plan.Placements.Count - 1], branchTypeRemaining);
                }

                UndoPlacement(plan, placement, branchTypeRemaining);
            }
        }

        return false;
    }

    private void UndoPlacement(
        LevelPlan plan,
        RoomPlacement placement,
        Dictionary<RoomType, int> branchTypeRemaining)
    {
        foreach (Vector2Int cell in placement.OccupiedCells())
        {
            occupied.Remove(cell);
        }

        foreach (DoorDefinition door in placement.TransformedDoors())
        {
            if (!placement.ActiveDoorsByAuthorIndex[door.authorIndex]) continue;
            // Only remove door reservation if we added it (not the incoming shared connector from parent).
            // Safe approach: remove if no other placement uses it as an active door.
            Vector2Int doorCell = door.vector + placement.Translation;
            bool stillNeeded = false;
            foreach (RoomPlacement other in plan.Placements)
            {
                if (other.PlacementIndex == placement.PlacementIndex) continue;
                foreach (DoorDefinition otherDoor in other.TransformedDoors())
                {
                    if (other.ActiveDoorsByAuthorIndex[otherDoor.authorIndex] &&
                        otherDoor.vector + other.Translation == doorCell)
                    {
                        stillNeeded = true;
                        break;
                    }
                }

                if (stillNeeded) break;
            }

            if (!stillNeeded)
            {
                reservedDoors.Remove(doorCell);
            }
        }

        remainingPrefab[placement.Room.Id]++;
        branchTypeRemaining[placement.Room.Type]++;
        plan.Placements.RemoveAt(plan.Placements.Count - 1);
    }

    private List<Candidate> EnumerateCandidates(
        Vector2Int necessaryLocation,
        RoomData.Connection requiredConnection,
        int graphDepth,
        int roomsRemaining,
        BranchPlan branch,
        Dictionary<RoomType, int> branchTypeRemaining)
    {
        var candidates = new List<Candidate>();

        foreach (RoomDefinition room in roomPool)
        {
            if (!remainingPrefab.TryGetValue(room.Id, out int prefabLeft) || prefabLeft <= 0) continue;
            if (!branchTypeRemaining.TryGetValue(room.Type, out int typeLeft) || typeLeft <= 0) continue;
            if (graphDepth < room.MinGraphDepth) continue;

            int placedCount = room.Occurrence.max - prefabLeft;
            int unmetMinsForType = UnmetOccurrenceMins(room.Type);
            // When every remaining type slot is reserved for occurrence mins, skip optional rooms.
            if (unmetMinsForType >= typeLeft && placedCount >= room.Occurrence.min)
            {
                continue;
            }

            // Must be able to finish remaining rooms: this room + descendants.
            // Max children roughly MaxDoors-1 (excluding incoming).
            int maxChildren = Math.Max(0, room.MaxDoors - 1);
            if (roomsRemaining - 1 > 0 && maxChildren == 0 && roomsRemaining > 1) continue;

            foreach (MirrorOrientation orientation in room.AllowedOrientations)
            {
                DoorDefinition[] transformedDoors = room.TransformedDoors(orientation);
                Vector2Int[] transformedSpaces = room.TransformedSpaces(orientation);

                for (int doorIdx = 0; doorIdx < transformedDoors.Length; doorIdx++)
                {
                    DoorDefinition door = transformedDoors[doorIdx];
                    if (door.connection != requiredConnection) continue;

                    // Match legacy translation formula.
                    Vector2Int translation = necessaryLocation - door.vector + RoomData.ConnectionToVector(requiredConnection);

                    // Footprint collision + wedge.
                    bool valid = true;
                    var worldSpaces = new List<Vector2Int>(transformedSpaces.Length);
                    foreach (Vector2Int local in transformedSpaces)
                    {
                        Vector2Int world = local + translation;
                        if (occupied.Contains(world))
                        {
                            valid = false;
                            break;
                        }

                        if (!InWedge(world - branch.StartDoorWorldCell, branch.Side))
                        {
                            valid = false;
                            break;
                        }

                        worldSpaces.Add(world);
                    }

                    if (!valid) continue;

                    // Ensure none of our footprint cells are reserved as someone else's open door
                    // unless it is the necessaryLocation connector cell.
                    foreach (Vector2Int world in worldSpaces)
                    {
                        if (reservedDoors.Contains(world) && world != necessaryLocation)
                        {
                            valid = false;
                            break;
                        }
                    }

                    if (!valid) continue;

                    int urgency = placedCount < room.Occurrence.min ? 8 : 1;
                    int weight = Math.Max(1, room.RoomWeight) * Math.Max(1, typeLeft) * urgency;
                    candidates.Add(new Candidate
                    {
                        Room = room,
                        Orientation = orientation,
                        Translation = translation,
                        IncomingAuthorIndex = door.authorIndex,
                        TransformedDoors = transformedDoors,
                        TransformedSpaces = transformedSpaces,
                        Weight = weight
                    });
                }
            }
        }

        return candidates;
    }

    private int UnmetOccurrenceMins(RoomType type)
    {
        int unmet = 0;
        foreach (RoomDefinition room in roomPool)
        {
            if (room.Type != type) continue;
            int placed = room.Occurrence.max - remainingPrefab[room.Id];
            unmet += Math.Max(0, room.Occurrence.min - placed);
        }

        return unmet;
    }

    private List<DoorPartition> BuildDoorPartitions(Candidate candidate, int descendantBudget)
    {
        var partitions = new List<DoorPartition>();
        DoorDefinition[] doors = candidate.TransformedDoors;
        int incoming = candidate.IncomingAuthorIndex;

        // Collect outgoing door author indices.
        var outgoing = new List<int>();
        for (int i = 0; i < doors.Length; i++)
        {
            if (doors[i].authorIndex == incoming) continue;
            outgoing.Add(doors[i].authorIndex);
        }

        int minDoors = candidate.Room.MinDoors;
        int maxDoors = candidate.Room.MaxDoors;

        // Active door count includes incoming.
        // When descendantBudget == 0, force a dead-end (incoming only), even if authored minDoors > 1.
        // Unused door sockets are closed with walls at materialization time.
        if (descendantBudget == 0)
        {
            partitions.Add(new DoorPartition { Children = new List<ChildDoor>() });
            return partitions;
        }

        // Enumerate subsets of outgoing doors.
        int n = outgoing.Count;
        int subsetCount = 1 << n;
        for (int mask = 0; mask < subsetCount; mask++)
        {
            var chosen = new List<int>();
            for (int bit = 0; bit < n; bit++)
            {
                if ((mask & (1 << bit)) != 0)
                {
                    chosen.Add(outgoing[bit]);
                }
            }

            int activeCount = chosen.Count + 1; // + incoming
            if (activeCount < minDoors || activeCount > maxDoors) continue;
            if (chosen.Count == 0) continue; // need somewhere for descendants
            if (chosen.Count > descendantBudget) continue;

            // Partition descendantBudget into chosen.Count positive integers.
            foreach (int[] parts in PartitionPositive(descendantBudget, chosen.Count))
            {
                var children = new List<ChildDoor>(chosen.Count);
                for (int i = 0; i < chosen.Count; i++)
                {
                    children.Add(new ChildDoor { AuthorIndex = chosen[i], RoomBudget = parts[i] });
                }

                partitions.Add(new DoorPartition { Children = children });
            }
        }

        return partitions;
    }

    private static IEnumerable<int[]> PartitionPositive(int total, int parts)
    {
        if (parts <= 0)
        {
            yield break;
        }

        if (parts == 1)
        {
            yield return new[] { total };
            yield break;
        }

        var stack = new Stack<(int index, int remaining, int[] state)>();
        stack.Push((0, total, new int[parts]));
        while (stack.Count > 0)
        {
            var (index, remaining, state) = stack.Pop();
            if (index == parts - 1)
            {
                state[index] = remaining;
                yield return (int[])state.Clone();
                continue;
            }

            int max = remaining - (parts - index - 1);
            for (int value = max; value >= 1; value--)
            {
                var nextState = (int[])state.Clone();
                nextState[index] = value;
                stack.Push((index + 1, remaining - value, nextState));
            }
        }
    }

    private void OrderCandidatesWeighted(List<Candidate> candidates)
    {
        // Fisher-Yates with weight: build cumulative and sample without replacement.
        var ordered = new List<Candidate>(candidates.Count);
        var pool = new List<Candidate>(candidates);
        while (pool.Count > 0)
        {
            int totalWeight = pool.Sum(c => c.Weight);
            int roll = random.Next(Math.Max(1, totalWeight));
            int cursor = 0;
            int pick = 0;
            for (int i = 0; i < pool.Count; i++)
            {
                cursor += pool[i].Weight;
                if (roll < cursor)
                {
                    pick = i;
                    break;
                }
            }

            ordered.Add(pool[pick]);
            pool.RemoveAt(pick);
        }

        candidates.Clear();
        candidates.AddRange(ordered);
    }

    public static bool InWedge(Vector2Int relativeToDoorway, RoomData.Connection side)
    {
        int x = relativeToDoorway.x;
        int y = relativeToDoorway.y;
        switch (side)
        {
            case RoomData.Connection.North:
                return y >= Math.Abs(x);
            case RoomData.Connection.South:
                return y <= -Math.Abs(x);
            case RoomData.Connection.East:
                return x >= Math.Abs(y);
            case RoomData.Connection.West:
                return x <= -Math.Abs(y);
            default:
                return false;
        }
    }

    private void Shuffle<T>(IList<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    private sealed class Candidate
    {
        public RoomDefinition Room;
        public MirrorOrientation Orientation;
        public Vector2Int Translation;
        public int IncomingAuthorIndex;
        public DoorDefinition[] TransformedDoors;
        public Vector2Int[] TransformedSpaces;
        public int Weight;
    }

    private sealed class ChildDoor
    {
        public int AuthorIndex;
        public int RoomBudget;
    }

    private sealed class DoorPartition
    {
        public List<ChildDoor> Children;
    }
}
