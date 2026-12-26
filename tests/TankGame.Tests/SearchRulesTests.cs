using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TankGame.Core;
using Xunit;

namespace TankGame.Tests;

public class SearchRulesTests
{
    private static readonly HashSet<(int Column, int Row)> Nobody = [];

    [Fact]
    public void DrivesToTheTargetItselfWhenItIsFree()
    {
        MapData map = MapParser.Parse("P.#..\n..#..\n.....");
        Assert.Equal((4, 0), SearchRules.NearestReachable(map, (0, 0), (4, 0), Nobody));
    }

    [Fact]
    public void StopsBesideATargetThatAnotherTankIsOn()
    {
        MapData map = MapParser.Parse("P......");
        Assert.Equal((3, 0), SearchRules.NearestReachable(map, (0, 0), (4, 0), Cells((4, 0))));
    }

    [Fact]
    public void TakesTheShorterWayWhenTwoCellsAreEquallyNear()
    {
        MapData map = MapParser.Parse("P....\n.....\n.....");
        Assert.Equal((1, 0), SearchRules.NearestReachable(map, (0, 0), (2, 0), Cells((2, 0))));
        Assert.Equal((3, 0), SearchRules.NearestReachable(map, (4, 0), (2, 0), Cells((2, 0))));
    }

    [Fact]
    public void StaysWhenItCannotGetNearer()
    {
        MapData map = MapParser.Parse("P..#..");
        Assert.Equal((2, 0), SearchRules.NearestReachable(map, (2, 0), (5, 0), Nobody));
        Assert.Equal((0, 0), SearchRules.NearestReachable(map, (0, 0), (2, 0), Cells((1, 0))));
    }

    [Fact]
    public void LooksOnlyAtFreeCellsWithinTheGivenSteps()
    {
        MapData map = MapParser.Parse("P.#..\n..#..\n.....");
        Assert.Equal([(0, 1), (0, 2), (1, 0), (1, 1)], Nearby(map, (0, 0), own: (0, 0), Nobody));
        Assert.Equal([(0, 0), (1, 0)], Nearby(map, (0, 0), own: (3, 3), Cells((0, 1), (1, 1))));
    }

    [Fact]
    public void HasNowhereToLookWhenBoxedIn()
    {
        MapData map = MapParser.Parse("P#.");
        Assert.Null(SearchRules.ChooseNearby(map, (0, 0), (0, 0), Nobody, 3, new Random(1)));
    }

    [Fact]
    public void StartsOnItsOwnCellWhenThatIsFree()
    {
        MapData map = MapParser.Parse("P....");
        Assert.Equal((2, 0), SearchRules.NearestFree(map, (2, 0), Cells((1, 0), (3, 0))));
    }

    [Fact]
    public void StartsOnTheNearestFreeCellByDrivingDistance()
    {
        // The cell behind the wall is nearer in a straight line but farther to drive.
        MapData map = MapParser.Parse("P.#..\n..#..\n.....");
        Assert.Equal((1, 2), SearchRules.NearestFree(map, (1, 0), Cells((1, 0), (0, 0), (1, 1), (0, 1))));
    }

    [Fact]
    public void LooksForAFreeCellPastTakenOnes()
    {
        MapData map = MapParser.Parse("P.....");
        Assert.Equal((4, 0), SearchRules.NearestFree(map, (0, 0), Cells((0, 0), (1, 0), (2, 0), (3, 0))));
    }

    [Fact]
    public void KeepsItsCellWhenNoneIsFree()
    {
        MapData map = MapParser.Parse("P.#.");
        Assert.Equal((1, 0), SearchRules.NearestFree(map, (1, 0), Cells((0, 0), (1, 0))));
    }

    [Fact]
    public void SeesTheGapOfAFelledTreeEverywhere()
    {
        MapData map = MapParser.Parse("P.Y..");
        var from = new Vector2(-4f, 0f);
        var to = new Vector2(4f, 0f);
        (int, int)? FiringPlace() => FiringPlaces.Choose(map, 2f, (0, 0), to, Nobody, 12, 3f, 0.8f, 0.5f, [], []);

        Assert.Equal((1, 0), SearchRules.NearestReachable(map, (0, 0), (4, 0), Nobody));
        Assert.False(Clearance.IsClear(map, 2f, from, to, 0.8f));
        Assert.Null(FiringPlace());

        Assert.True(map.OpenTree(2, 0));

        Assert.Equal((4, 0), SearchRules.NearestReachable(map, (0, 0), (4, 0), Nobody));
        Assert.Equal((4, 0), PatrolRules.ChooseDestination(map, (0, 0), Nobody, 4f, new Random(1)));
        Assert.True(Clearance.IsClear(map, 2f, from, to, 0.8f));
        Assert.Equal([from, to], Clearance.Straighten(map, 2f, [from, new(-2f, 0f), new(0f, 0f), new(2f, 0f), to], []));
        Assert.Equal((3, 0), FiringPlace());
    }

    private static HashSet<(int Column, int Row)> Cells(params (int, int)[] cells) => [.. cells];

    private static List<(int Column, int Row)> Nearby(
        MapData map, (int, int) center, (int, int) own, IReadOnlySet<(int Column, int Row)> occupied)
    {
        var random = new Random(1);
        return [.. Enumerable.Range(0, 200)
            .Select(_ => SearchRules.ChooseNearby(map, center, own, occupied, 2, random)!.Value)
            .Distinct().Order()];
    }
}
