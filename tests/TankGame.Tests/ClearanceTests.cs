using System.Collections.Generic;
using System.Numerics;
using TankGame.Core;
using Xunit;

namespace TankGame.Tests;

public class ClearanceTests
{
    /// <summary>The obstacle is 2 m wide around x = 0. The line goes along the row at the given offset beside its middle.</summary>
    [Theory]
    [InlineData('#', -9f, 0.7f, 0f, false)]
    [InlineData('#', -9f, 0.7f, 0.99f, false)]
    [InlineData('O', -9f, 0.7f, 0f, false)]
    [InlineData('O', -9f, 0.7f, 0.94f, false)]
    [InlineData('O', -9f, 0.7f, 0.96f, true)] // past the round rock
    [InlineData('Y', -9f, 0.7f, 0f, true)]
    [InlineData('=', -9f, 0.7f, 0f, true)]
    [InlineData('#', -9f, 2f, 0f, false)] // comes down behind the top of the wall
    [InlineData('#', -9f, 3.7f, 0f, true)] // over it
    [InlineData('O', -9f, 3.7f, 0f, true)]
    [InlineData('#', -2f, 20f, 0f, true)]
    public void OnlyWallsAndRocksBlockTheLineOfSight(char cell, float x, float height, float offset, bool isInSight)
    {
        MapData map = MapParser.Parse($"P..........\n.....{cell}.....\n...........");
        var from = new System.Numerics.Vector3(x, height, offset);
        var to = new System.Numerics.Vector3(9f, 0.7f, offset);
        Assert.Equal(isInSight, Clearance.IsInSight(map, 2f, from, to, 0.01f));
        Assert.Equal(isInSight, Clearance.IsInSight(map, 2f, to, from, 0.01f));
    }

    private const float CellSize = 2f;

    [Fact]
    public void AOneCellPassageIsClearAlongItsMiddleOnly()
    {
        MapData map = MapParser.Parse("######\n#P...#\n######");

        Assert.True(Clearance.IsClear(map, CellSize, Center(map, 1, 1), Center(map, 4, 1), 1f));
        Assert.False(Clearance.IsClear(
            map, CellSize, Center(map, 1, 1), Center(map, 4, 1) + new Vector2(0f, 0.3f), 1f));
    }

    [Fact]
    public void WallsBlockADriveThroughThemOrPastTheirCorner()
    {
        MapData map = MapParser.Parse("P....\n..#..\n.....");

        Assert.False(Clearance.IsClear(map, CellSize, Center(map, 0, 1), Center(map, 4, 1), 1f));
        Assert.False(Clearance.IsClear(map, CellSize, Center(map, 1, 1), Center(map, 2, 0), 1f));
        Assert.True(Clearance.IsClear(map, CellSize, Center(map, 1, 0), Center(map, 4, 0), 1f));
        Assert.True(Clearance.IsClear(map, CellSize, Center(map, 0, 1), Center(map, 1, 2), 1f));
    }

    [Fact]
    public void ATankPushedAgainstAWallMayDriveAwayButNotCloser()
    {
        MapData map = MapParser.Parse("#####\nP....\n.....");
        Vector2 atWall = Center(map, 1, 1) - new Vector2(0f, 0.2f);

        Assert.True(Clearance.IsClear(map, CellSize, atWall, Center(map, 1, 2), 1f));
        Assert.False(Clearance.IsClear(map, CellSize, atWall, atWall + new Vector2(2f, -0.1f), 1f));
    }

    [Fact]
    public void ACircleBlocksDrivingIntoItButNotAwayFromIt()
    {
        var circle = new Circle(new Vector2(3f, 0f), 1.5f);

        Assert.False(Clearance.IsClear(Vector2.Zero, new Vector2(6f, 0f), circle));
        Assert.True(Clearance.IsClear(Vector2.Zero, new Vector2(1f, 0f), circle));
        Assert.True(Clearance.IsClear(Vector2.Zero, new Vector2(6f, 4f), circle));

        var inside = new Vector2(2f, 0f);
        Assert.True(Clearance.IsClear(inside, Vector2.Zero, circle));
        Assert.True(Clearance.IsClear(inside, new Vector2(2f, 3f), circle));
        Assert.False(Clearance.IsClear(inside, new Vector2(2.5f, 0f), circle));
    }

    [Fact]
    public void StraightenDropsPointsOnOpenGround()
    {
        MapData map = MapParser.Parse("P....\n.....\n.....");
        List<Vector2> route = Clearance.Straighten(
            map, CellSize, [Center(map, 0, 0), Center(map, 1, 1), Center(map, 2, 2), Center(map, 3, 2), Center(map, 4, 2)], []);

        Assert.Equal([Center(map, 0, 0), Center(map, 4, 2)], route);
    }

    [Fact]
    public void StraightenKeepsTheCornersThatWallsAndCirclesNeed()
    {
        MapData walled = MapParser.Parse("P#.\n.#.\n...");
        Vector2[] around = [Center(walled, 0, 0), Center(walled, 0, 1), Center(walled, 0, 2), Center(walled, 1, 2), Center(walled, 2, 2)];
        Assert.Equal([around[0], around[2], around[4]], Clearance.Straighten(walled, CellSize, around, []));

        MapData open = MapParser.Parse("P..\n...\n...");
        var circle = new Circle(Center(open, 1, 1), 1.9f);
        Assert.Equal([around[0], around[2], around[4]], Clearance.Straighten(open, CellSize, around, [circle]));
    }

    [Theory]
    [InlineData('=', true)]
    [InlineData('Y', true)]
    [InlineData('O', false)]
    [InlineData('#', false)]
    public void ShellsGetPastFencesAndTreesButTanksDoNot(char obstacle, bool clear)
    {
        MapData map = MapParser.Parse($".....\n..{obstacle}..\nP....");
        Assert.Equal(clear, Clearance.IsClearForShells(map, CellSize, Center(map, 0, 1), Center(map, 4, 1), 0.5f));
        Assert.False(Clearance.IsClear(map, CellSize, Center(map, 0, 1), Center(map, 4, 1), 0.5f));
    }

    private static Vector2 Center(MapData map, int column, int row)
    {
        (float x, float z) = map.CenterOf(column, row, CellSize);
        return new Vector2(x, z);
    }
}
