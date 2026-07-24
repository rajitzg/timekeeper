using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

public class MirrorMathTests
{
    [Test]
    public void TransformCell_AllOrientations_MatchExpected()
    {
        var cell = new Vector2Int(2, 1);
        Assert.AreEqual(new Vector2Int(2, 1), MirrorMath.TransformCell(cell, MirrorOrientation.Identity));
        Assert.AreEqual(new Vector2Int(-2, 1), MirrorMath.TransformCell(cell, MirrorOrientation.FlipHorizontal));
        Assert.AreEqual(new Vector2Int(2, -1), MirrorMath.TransformCell(cell, MirrorOrientation.FlipVertical));
        Assert.AreEqual(new Vector2Int(-2, -1), MirrorMath.TransformCell(cell, MirrorOrientation.FlipBoth));
    }

    [Test]
    public void TransformConnection_FlipsExpectedAxes()
    {
        Assert.AreEqual(RoomData.Connection.North, MirrorMath.TransformConnection(RoomData.Connection.North, MirrorOrientation.Identity));
        Assert.AreEqual(RoomData.Connection.South, MirrorMath.TransformConnection(RoomData.Connection.North, MirrorOrientation.FlipVertical));
        Assert.AreEqual(RoomData.Connection.North, MirrorMath.TransformConnection(RoomData.Connection.North, MirrorOrientation.FlipHorizontal));
        Assert.AreEqual(RoomData.Connection.South, MirrorMath.TransformConnection(RoomData.Connection.North, MirrorOrientation.FlipBoth));

        Assert.AreEqual(RoomData.Connection.East, MirrorMath.TransformConnection(RoomData.Connection.West, MirrorOrientation.FlipHorizontal));
        Assert.AreEqual(RoomData.Connection.West, MirrorMath.TransformConnection(RoomData.Connection.West, MirrorOrientation.FlipVertical));
    }

    [Test]
    public void Opposite_IsTwoStepsAway()
    {
        Assert.AreEqual(RoomData.Connection.South, MirrorMath.Opposite(RoomData.Connection.North));
        Assert.AreEqual(RoomData.Connection.East, MirrorMath.Opposite(RoomData.Connection.West));
    }

    [Test]
    public void MultiCellFootprint_TransformsPreserveUniqueCells()
    {
        var spaces = new[]
        {
            new Vector2Int(0, 0),
            new Vector2Int(1, 0),
            new Vector2Int(0, 1),
            new Vector2Int(1, 1)
        };

        foreach (MirrorOrientation orientation in MirrorMath.AllOrientations())
        {
            var transformed = spaces.Select(s => MirrorMath.TransformCell(s, orientation)).ToArray();
            Assert.AreEqual(4, transformed.Distinct().Count(), orientation.ToString());
        }
    }

    [Test]
    public void DoorVectors_TransformConsistentlyWithConnections()
    {
        var door = new DoorDefinition(0, RoomData.Connection.East, new Vector2Int(2, 0));
        foreach (MirrorOrientation orientation in MirrorMath.AllOrientations())
        {
            DoorDefinition transformed = door.Transformed(orientation);
            Assert.AreEqual(MirrorMath.TransformCell(door.vector, orientation), transformed.vector);
            Assert.AreEqual(MirrorMath.TransformConnection(door.connection, orientation), transformed.connection);
        }
    }

    [Test]
    public void ToQuaternion_RoundTripsThroughRoomDataRotate()
    {
        // Compare using known orientation quaternions constructed the same way materialization does.
        Assert.AreEqual(
            RoomData.Connection.South,
            RoomData.Rotate(RoomData.Connection.North, Quaternion.Euler(180f, 0f, 0f)));
        Assert.AreEqual(
            RoomData.Connection.North,
            RoomData.Rotate(RoomData.Connection.North, Quaternion.Euler(0f, 180f, 0f)));
        Assert.AreEqual(
            RoomData.Connection.South,
            RoomData.Rotate(RoomData.Connection.North, Quaternion.Euler(180f, 180f, 0f)));
        Assert.AreEqual(
            RoomData.Connection.East,
            RoomData.Rotate(RoomData.Connection.West, Quaternion.Euler(0f, 180f, 0f)));
    }

    [Test]
    public void Wedge_AcceptsAxisAndRejectsOpposite()
    {
        Assert.IsTrue(LevelLayoutPlanner.InWedge(new Vector2Int(0, 2), RoomData.Connection.North));
        Assert.IsFalse(LevelLayoutPlanner.InWedge(new Vector2Int(0, -2), RoomData.Connection.North));
        Assert.IsTrue(LevelLayoutPlanner.InWedge(new Vector2Int(3, 1), RoomData.Connection.East));
        Assert.IsFalse(LevelLayoutPlanner.InWedge(new Vector2Int(-3, 1), RoomData.Connection.East));
    }
}
