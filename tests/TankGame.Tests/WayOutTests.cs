using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TankGame.Core;
using Xunit;

namespace TankGame.Tests;

public class WayOutTests
{
    private const float CellSize = 2f;
    private const float Radius = 0.8f;

    private static readonly HashSet<(int Column, int Row)> Nobody = [];

    /// <param name="offset">Where the tank is, measured from the middle of its cell.</param>
    private static (int Column, int Row)? Choose(
        MapData map, (int Column, int Row) cell, Vector2 offset, (int Column, int Row)? destination = null,
        IReadOnlySet<(int Column, int Row)>? occupied = null, Func<Vector2, bool>? canDrive = null) =>
        WayOut.Choose(map, CellSize, Center(map, cell) + offset, Radius, occupied ?? Nobody, destination, canDrive ?? (_ => true));

    private static Vector2 Center(MapData map, (int Column, int Row) cell)
    {
        (float x, float z) = map.CenterOf(cell.Column, cell.Row, CellSize);
        return new Vector2(x, z);
    }

    private static readonly MapData Fence = MapParser.Parse("P....\n.....\n====.\n.....\n.....");

    [Theory]
    [InlineData(-0.95f, 1)]
    [InlineData(0.95f, 3)]
    public void LeavesAFenceOnTheSideWhereTheTankIs(float side, int row)
    {
        Assert.Equal((1, row), Choose(Fence, (1, 2), new Vector2(0f, side)));
        Assert.Equal((1, row), Choose(Fence, (1, 2), new Vector2(0f, side), destination: (0, 0)));
        Assert.Equal((1, row), Choose(Fence, (1, 2), new Vector2(0f, side), destination: (0, 4)));
    }

    [Fact]
    public void PrefersACellThatTheTankCanDriveStraightTo()
    {
        MapData map = Fence;
        Assert.Equal((1, 3), Choose(map, (1, 2), new Vector2(0f, -0.95f), canDrive: point => point.Y > 0f));
        Assert.Equal((1, 1), Choose(map, (1, 2), new Vector2(0f, -0.95f), canDrive: _ => false));
    }

    [Fact]
    public void KeepsAwayFromCellsThatOthersAreOn() =>
        Assert.Equal((2, 1), Choose(
            Fence, (1, 2), new Vector2(0.3f, -0.95f), occupied: new HashSet<(int Column, int Row)> { (1, 1) }));

    [Fact]
    public void ChoosesTheSideFromWhichTheDestinationCanBeReached()
    {
        MapData map = MapParser.Parse("P...\n====\n....");
        Assert.Equal((1, 0), Choose(map, (1, 1), new Vector2(0f, -0.1f)));
        Assert.Equal((1, 0), Choose(map, (1, 1), new Vector2(0f, 0.1f), destination: (3, 0)));
        Assert.Equal((1, 2), Choose(map, (1, 1), new Vector2(0f, -0.1f), destination: (3, 2)));
    }

    [Fact]
    public void ChoosesTheSideWithTheMostRoomWithoutAReachableDestination()
    {
        MapData map = MapParser.Parse("P.#..\n==#==\n..###\n.....");
        Assert.Equal((0, 2), Choose(map, (0, 1), new Vector2(0f, -0.9f)));
        Assert.Equal((0, 2), Choose(map, (0, 1), new Vector2(0f, -0.9f), destination: (4, 0)));
    }

    [Fact]
    public void FindsTheEdgeOfABlockOfManyCells()
    {
        MapData map = MapParser.Parse(string.Join('\n',
            Enumerable.Range(0, 11).Select(row => row is 0 or 10 ? "P.........."[(row == 0 ? 0 : 1)..].PadRight(11, '.') : ".YYYYYYYYY.")));
        Assert.Equal((10, 5), Choose(map, (6, 5), Vector2.Zero));
        Assert.Equal((5, 0), Choose(map, (5, 4), Vector2.Zero));
        Assert.Equal(40, WayOut.Exits(map, CellSize, Center(map, (5, 5)), Radius).Count);
    }

    [Theory]
    [InlineData('#')]
    [InlineData('O')]
    public void NeverLeadsThroughAWallOrRock(char symbol)
    {
        // The nearest open cell is behind the solid one.
        MapData map = MapParser.Parse($"P......\n.={symbol}.===\n.={symbol}.===\n.={symbol}.===\n.......".Replace(".=", "=="));
        List<(int Column, int Row)> exits = WayOut.Exits(map, CellSize, Center(map, (1, 2)) + new Vector2(0.15f, 0f), Radius);
        Assert.NotEmpty(exits);
        Assert.DoesNotContain(exits, exit => exit.Column > 2);
        Assert.All(exits, exit => Assert.True(exit.Row is 0 or 4));
    }

    [Fact]
    public void HasNoWayOutWhenEverythingAroundIsSolidOrTaken()
    {
        MapData map = MapParser.Parse("P###\n##Y#\n####");
        Assert.Null(Choose(map, (2, 1), Vector2.Zero));
        Assert.Null(Choose(MapParser.Parse("P="), (1, 0), Vector2.Zero, occupied: new HashSet<(int Column, int Row)> { (0, 0) }));
    }

    [Fact]
    public void GivesTheNearestOpenCellOfAPoint()
    {
        Assert.Equal((2, 1), SearchRules.NearestOpen(Fence, CellSize, Center(Fence, (2, 1)) + new Vector2(0.9f, 0.9f)));
        Assert.Equal((1, 3), SearchRules.NearestOpen(Fence, CellSize, Center(Fence, (1, 2)) + new Vector2(0f, 0.2f)));
    }
}
