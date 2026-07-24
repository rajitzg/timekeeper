using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

public class LevelLayoutPlannerTests
{
    [Test]
    public void ValidateSettings_RejectsMissingCardinalCapability()
    {
        RoomDefinition start = TestRoomFactory.Hall();
        // Only Identity: removing West cannot be recovered by mirrors.
        start.AllowedOrientations = new[] { MirrorOrientation.Identity };
        start.PossibleDoors = start.PossibleDoors.Where(d => d.connection != RoomData.Connection.West).ToArray();
        start.MaxDoors = start.PossibleDoors.Length;
        var settings = TestRoomFactory.DefaultSettings();
        string error = LevelLayoutPlanner.ValidateSettings(settings, start, new[] { TestRoomFactory.Hall("Pool") });
        Assert.IsNotNull(error);
        Assert.IsTrue(error.Contains("West"), error);
    }

    [Test]
    public void ValidateSettings_RejectsQuotaExceedingCapacity()
    {
        var settings = TestRoomFactory.DefaultSettings(
            roomsPerDoor: new IntRange(1, 1),
            startDoors: new IntRange(4, 4),
            new RoomTypeQuota { type = RoomType.Trap, count = new IntRange(10, 10) });
        string error = LevelLayoutPlanner.ValidateSettings(
            settings,
            TestRoomFactory.Hall("Start"),
            new[] { TestRoomFactory.Hall("TrapHall", RoomType.Trap) });
        Assert.That(error, Does.Contain("exceed"));
    }

    [Test]
    public void TryPlan_FixedSeed_IsDeterministic()
    {
        PlanResult a = PlanWithSeed(12345);
        PlanResult b = PlanWithSeed(12345);
        Assert.IsTrue(a.Success, a.FailureReason);
        Assert.IsTrue(b.Success, b.FailureReason);
        Assert.AreEqual(a.Plan.Placements.Count, b.Plan.Placements.Count);
        for (int i = 0; i < a.Plan.Placements.Count; i++)
        {
            Assert.AreEqual(a.Plan.Placements[i].Translation, b.Plan.Placements[i].Translation);
            Assert.AreEqual(a.Plan.Placements[i].Orientation, b.Plan.Placements[i].Orientation);
            Assert.AreEqual(a.Plan.Placements[i].Room.Id, b.Plan.Placements[i].Room.Id);
        }
    }

    [Test]
    public void TryPlan_DifferentSeeds_CanVary()
    {
        var signatures = new HashSet<string>();
        for (int seed = 1; seed <= 20; seed++)
        {
            PlanResult result = PlanWithSeed(seed);
            if (!result.Success) continue;
            string signature = string.Join("|", result.Plan.Placements.Select(p =>
                $"{p.Room.Id}:{p.Translation}:{p.Orientation}"));
            signatures.Add(signature);
        }

        Assert.Greater(signatures.Count, 1, "Expected layout variety across seeds.");
    }

    [Test]
    public void TryPlan_GuaranteesCardinalBranchesAndExactSizes()
    {
        PlanResult result = PlanWithSeed(7, roomsPerDoor: new IntRange(2, 2));
        Assert.IsTrue(result.Success, result.FailureReason);
        Assert.AreEqual(4, result.Plan.Branches.Count);
        var sides = result.Plan.Branches.Select(b => b.Side).ToHashSet();
        Assert.IsTrue(sides.Contains(RoomData.Connection.North));
        Assert.IsTrue(sides.Contains(RoomData.Connection.South));
        Assert.IsTrue(sides.Contains(RoomData.Connection.East));
        Assert.IsTrue(sides.Contains(RoomData.Connection.West));

        foreach (BranchPlan branch in result.Plan.Branches)
        {
            int count = result.Plan.Placements.Count(p => p.BranchIndex == result.Plan.Branches.IndexOf(branch));
            // BranchIndex is set during placement — recount by matching index.
        }

        for (int i = 0; i < result.Plan.Branches.Count; i++)
        {
            int count = result.Plan.Placements.Count(p => p.BranchIndex == i);
            Assert.AreEqual(result.Plan.Branches[i].TargetRoomCount, count);
        }

        Assert.AreEqual(1 + result.Plan.Branches.Sum(b => b.TargetRoomCount), result.Plan.Placements.Count);
    }

    [Test]
    public void TryPlan_DistributesTypesEvenlyAcrossBranches()
    {
        var trap = TestRoomFactory.Hall("Trap", RoomType.Trap, new IntRange(0, 99));
        var special = TestRoomFactory.Hall("Special", RoomType.Special, new IntRange(0, 99));
        var normal = TestRoomFactory.Hall("Normal", RoomType.Normal, new IntRange(0, 99));
        var settings = TestRoomFactory.DefaultSettings(
            roomsPerDoor: new IntRange(3, 3),
            quotas: new[]
            {
                new RoomTypeQuota { type = RoomType.Trap, count = new IntRange(4, 4) },
                new RoomTypeQuota { type = RoomType.Special, count = new IntRange(2, 2) }
            });

        PlanResult result = null;
        for (int seed = 0; seed < 40; seed++)
        {
            var planner = new LevelLayoutPlanner(
                settings,
                TestRoomFactory.Hall("Start"),
                new[] { normal, trap, special },
                new System.Random(seed));
            result = planner.TryPlan(seed);
            if (result.Success) break;
        }

        Assert.IsTrue(result.Success, result?.FailureReason);
        Assert.AreEqual(4, result.Plan.Branches.Count);

        var trapPerBranch = new int[4];
        var specialPerBranch = new int[4];
        for (int i = 0; i < 4; i++)
        {
            Assert.AreEqual(1, result.Plan.Branches[i].TypeTargets[RoomType.Trap], $"branch {i} trap target");
            Assert.LessOrEqual(result.Plan.Branches[i].TypeTargets[RoomType.Special], 1);
            trapPerBranch[i] = result.Plan.Placements.Count(p => p.BranchIndex == i && p.Room.Type == RoomType.Trap);
            specialPerBranch[i] = result.Plan.Placements.Count(p => p.BranchIndex == i && p.Room.Type == RoomType.Special);
            Assert.AreEqual(result.Plan.Branches[i].TypeTargets[RoomType.Trap], trapPerBranch[i]);
            Assert.AreEqual(result.Plan.Branches[i].TypeTargets[RoomType.Special], specialPerBranch[i]);
        }

        Assert.AreEqual(4, trapPerBranch.Sum());
        Assert.AreEqual(2, specialPerBranch.Sum());
        Assert.AreEqual(1, specialPerBranch.Max() - specialPerBranch.Min());
    }

    [Test]
    public void TryPlan_RespectsTypeQuotasAndPrefabOccurrence()
    {
        var trap = TestRoomFactory.Hall("Trap", RoomType.Trap, new IntRange(1, 1));
        var end = TestRoomFactory.Hall("End", RoomType.End, new IntRange(1, 1), minDepth: 2);
        var normal = TestRoomFactory.Hall("Normal", RoomType.Normal, new IntRange(0, 99));
        var settings = TestRoomFactory.DefaultSettings(
            roomsPerDoor: new IntRange(3, 3),
            quotas: new[]
            {
                new RoomTypeQuota { type = RoomType.Trap, count = new IntRange(1, 1) },
                new RoomTypeQuota { type = RoomType.End, count = new IntRange(1, 1) }
            });

        PlanResult result = null;
        for (int seed = 0; seed < 40; seed++)
        {
            var planner = new LevelLayoutPlanner(settings, TestRoomFactory.Hall("Start"), new[] { normal, trap, end }, new System.Random(seed));
            result = planner.TryPlan(seed);
            if (result.Success) break;
        }

        Assert.IsTrue(result.Success, result?.FailureReason);
        Assert.AreEqual(1, result.Plan.Placements.Count(p => p.Room.Type == RoomType.Trap));
        Assert.AreEqual(1, result.Plan.Placements.Count(p => p.Room.Type == RoomType.End));
        Assert.AreEqual(1, result.Plan.Placements.Count(p => p.Room.Id == "Trap"));
        Assert.AreEqual(1, result.Plan.Placements.Count(p => p.Room.Id == "End"));
        Assert.GreaterOrEqual(result.Plan.Placements.First(p => p.Room.Type == RoomType.End).GraphDepth, 2);
        Assert.GreaterOrEqual(result.Plan.Placements.Count(p => p.Room.Id == "Trap"), trap.Occurrence.min);
        Assert.GreaterOrEqual(result.Plan.Placements.Count(p => p.Room.Id == "End"), end.Occurrence.min);
    }

    [Test]
    public void TryPlan_TreeParentage_EveryNonStartHasOneParent()
    {
        PlanResult result = PlanWithSeed(11);
        Assert.IsTrue(result.Success, result.FailureReason);
        Assert.AreEqual(-1, result.Plan.Start.ParentPlacementIndex);
        foreach (RoomPlacement placement in result.Plan.Placements.Skip(1))
        {
            Assert.GreaterOrEqual(placement.ParentPlacementIndex, 0);
            Assert.Less(placement.ParentPlacementIndex, placement.PlacementIndex);
        }
    }

    [Test]
    public void TryPlan_Wedge_AllCellsStayInBranchSide()
    {
        PlanResult result = PlanWithSeed(19, roomsPerDoor: new IntRange(3, 4));
        Assert.IsTrue(result.Success, result.FailureReason);
        for (int i = 0; i < result.Plan.Branches.Count; i++)
        {
            BranchPlan branch = result.Plan.Branches[i];
            foreach (RoomPlacement placement in result.Plan.Placements.Where(p => p.BranchIndex == i))
            {
                foreach (Vector2Int cell in placement.OccupiedCells())
                {
                    Assert.IsTrue(
                        LevelLayoutPlanner.InWedge(cell - branch.StartDoorWorldCell, branch.Side),
                        $"Cell {cell} outside {branch.Side} wedge");
                }
            }
        }
    }

    [Test]
    public void TryPlan_NoFootprintOverlaps_IncludingLargeRooms()
    {
        var settings = TestRoomFactory.DefaultSettings(roomsPerDoor: new IntRange(3, 4));
        var pool = new[]
        {
            TestRoomFactory.Hall(),
            TestRoomFactory.LongHall(),
            TestRoomFactory.BigHall()
        };

        PlanResult result = null;
        for (int seed = 0; seed < 50; seed++)
        {
            var planner = new LevelLayoutPlanner(settings, TestRoomFactory.Hall("Start"), pool, new System.Random(seed));
            result = planner.TryPlan(seed);
            if (result.Success) break;
        }

        Assert.IsTrue(result.Success, result?.FailureReason);
        var cells = new HashSet<Vector2Int>();
        foreach (RoomPlacement placement in result.Plan.Placements)
        {
            foreach (Vector2Int cell in placement.OccupiedCells())
            {
                Assert.IsTrue(cells.Add(cell), $"Overlap at {cell} from {placement.Room.Id}");
            }
        }
    }

    [Test]
    public void TryPlan_ImpossibleLayout_FailsWithoutPartialState()
    {
        // Only 1x1 hall that cannot satisfy depth-99 end room.
        var end = TestRoomFactory.Hall("End", RoomType.End, new IntRange(1, 1), minDepth: 99);
        var settings = TestRoomFactory.DefaultSettings(
            roomsPerDoor: new IntRange(1, 1),
            quotas: new[] { new RoomTypeQuota { type = RoomType.End, count = new IntRange(1, 1) } });
        settings.maxSearchNodes = 200;
        var planner = new LevelLayoutPlanner(settings, TestRoomFactory.Hall("Start"), new[] { end }, new System.Random(1));
        PlanResult result = planner.TryPlan(1);
        Assert.IsFalse(result.Success);
        Assert.IsNull(result.Plan);
        Assert.IsNotEmpty(result.FailureReason);
    }

    [Test]
    public void MirroredLongHall_DoesNotOverlapNeighbor()
    {
        // Regression: place start, then force a mirrored long hall east and a hall beyond.
        RoomDefinition start = TestRoomFactory.Hall("Start");
        RoomDefinition longHall = TestRoomFactory.LongHall();
        longHall.MinDoors = 2;
        longHall.MaxDoors = 2;
        longHall.Occurrence = new IntRange(1, 1);
        RoomDefinition filler = TestRoomFactory.Hall("Filler");
        filler.Occurrence = new IntRange(0, 99);

        var settings = TestRoomFactory.DefaultSettings(roomsPerDoor: new IntRange(2, 2));
        settings.typeQuotas = System.Array.Empty<RoomTypeQuota>();
        settings.maxSearchNodes = 200000;

        PlanResult result = null;
        for (int seed = 0; seed < 80; seed++)
        {
            var planner = new LevelLayoutPlanner(settings, start, new[] { longHall, filler }, new System.Random(seed));
            result = planner.TryPlan(seed);
            if (result.Success && result.Plan.Placements.Any(p => p.Room.Id == "LongHall")) break;
        }

        Assert.IsTrue(result.Success, result?.FailureReason);
        var cells = new HashSet<Vector2Int>();
        foreach (RoomPlacement placement in result.Plan.Placements)
        {
            foreach (Vector2Int cell in placement.OccupiedCells())
            {
                Assert.IsTrue(cells.Add(cell), $"Overlap at {cell}");
            }
        }
    }

    private static PlanResult PlanWithSeed(int seed, IntRange? roomsPerDoor = null)
    {
        var settings = TestRoomFactory.DefaultSettings(roomsPerDoor: roomsPerDoor ?? new IntRange(2, 3));
        var pool = new[] { TestRoomFactory.Hall(), TestRoomFactory.LongHall(), TestRoomFactory.BigHall() };
        // Soften BigHall door requirements for easier packing in tests.
        pool[2].MinDoors = 1;
        var planner = new LevelLayoutPlanner(settings, TestRoomFactory.Hall("Start"), pool, new System.Random(seed));
        return planner.TryPlan(seed);
    }
}
