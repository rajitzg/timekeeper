using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

public class SeedRegressionTests
{
    [Test]
    public void TryPlan_100Seeds_NeverThrowsAndNeverPartiallySucceeds()
    {
        var settings = TestRoomFactory.DefaultSettings(roomsPerDoor: new IntRange(3, 5));
        settings.typeQuotas = new[]
        {
            new RoomTypeQuota { type = RoomType.Special, count = new IntRange(1, 2) },
            new RoomTypeQuota { type = RoomType.Trap, count = new IntRange(0, 2) },
            new RoomTypeQuota { type = RoomType.End, count = new IntRange(1, 1) }
        };
        settings.maxSearchNodes = 80000;

        var pool = new[]
        {
            TestRoomFactory.Hall("Hall", RoomType.Normal, new IntRange(0, 99)),
            TestRoomFactory.LongHall("Special", RoomType.Special, new IntRange(0, 8)),
            TestRoomFactory.BigHall("Trap", RoomType.Trap, new IntRange(0, 6)),
            TestRoomFactory.Hall("End", RoomType.End, new IntRange(1, 1), minDepth: 2)
        };
        pool[2].MinDoors = 1;

        int successes = 0;
        int failures = 0;
        for (int seed = 0; seed < 100; seed++)
        {
            PlanResult result = null;
            Assert.DoesNotThrow(() =>
            {
                var planner = new LevelLayoutPlanner(
                    settings,
                    TestRoomFactory.Hall("Start"),
                    pool,
                    new System.Random(seed));
                result = planner.TryPlan(seed);
            });

            Assert.IsNotNull(result);
            if (result.Success)
            {
                successes++;
                Assert.IsNotNull(result.Plan);
                Assert.AreEqual(4, result.Plan.Branches.Count);
                Assert.AreEqual(
                    1 + result.Plan.Branches.Sum(b => b.TargetRoomCount),
                    result.Plan.Placements.Count);

                var cells = new HashSet<Vector2Int>();
                foreach (RoomPlacement placement in result.Plan.Placements)
                {
                    foreach (Vector2Int cell in placement.OccupiedCells())
                    {
                        Assert.IsTrue(cells.Add(cell), $"seed {seed} overlap at {cell}");
                    }
                }
            }
            else
            {
                failures++;
                Assert.IsNull(result.Plan);
                Assert.IsFalse(string.IsNullOrEmpty(result.FailureReason));
            }
        }

        Assert.Greater(successes, 0, $"Expected some successes among 100 seeds (failures={failures}).");
        TestContext.WriteLine($"Seed regression: {successes} succeeded, {failures} structured failures.");
    }
}
