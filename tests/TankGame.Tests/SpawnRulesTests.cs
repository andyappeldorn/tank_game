using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using TankGame.Core;
using Xunit;

namespace TankGame.Tests;

public class SpawnRulesTests
{
    private static readonly (int Column, int Row)[] Starts = [(1, 1), (2, 2), (3, 3), (4, 4), (5, 5)];

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(3, 3)]
    [InlineData(5, 5)]
    [InlineData(6, 5)]
    public void ChoosesAsManyDifferentStartsAsAskedForOrAll(int count, int expected)
    {
        for (int seed = 0; seed < 50; seed++)
        {
            (int Column, int Row)[] chosen = SpawnRules.ChooseStarts(Starts, count, new Random(seed));

            Assert.Equal(expected, chosen.Distinct().Count());
            Assert.Equal(expected, chosen.Length);
            Assert.Subset(Starts.ToHashSet(), chosen.ToHashSet());
        }
    }

    [Fact]
    public void UsesEveryStartOverTimeAndLeavesTheMapAsItWas()
    {
        (int Column, int Row)[] before = [.. Starts];
        IEnumerable<(int, int)> used = Enumerable.Range(0, 50)
            .SelectMany(seed => SpawnRules.ChooseStarts(Starts, 1, new Random(seed)));

        Assert.Equal(Starts.ToHashSet(), used.ToHashSet());
        Assert.Equal(before, Starts);
    }

    [Fact]
    public void TheSameSeedRepeatsTheSameChoice() => Assert.Equal(
        SpawnRules.ChooseStarts(Starts, 3, new Random(7)), SpawnRules.ChooseStarts(Starts, 3, new Random(7)));

    private const float CellSize = 2f;

    private static (int Column, int Row)? Place(
        string map, float leastDistance, int seed, params (int Column, int Row)[] tanks)
    {
        MapData data = MapParser.Parse(map);
        Vector2 player = Center(data, (data.PlayerColumn, data.PlayerRow));
        return SpawnRules.ChoosePlace(data, CellSize, player, leastDistance,
            [new Circle(player, 1.8f), .. tanks.Select(tank => new Circle(Center(data, tank), 1.8f))], new Random(seed));
    }

    [Fact]
    public void PlacesNobodyInAGapWhenThePlayerIsOnABlockedCell()
    {
        // The gap at (4, 2) is the nearest open cell to the player.
        MapData map = MapParser.Parse("P.......\n.YYYYY..\n.YYY.Y..\n.YYYYY..\n........");
        for (int seed = 0; seed < 50; seed++)
        {
            foreach (float leastDistance in new[] { 0f, 5f, 100f })
            {
                (int Column, int Row) place = SpawnRules.ChoosePlace(
                    map, CellSize, Center(map, (3, 2)), leastDistance, [], new Random(seed))!.Value;
                Assert.True(map.IsPassable(place.Column, place.Row));
                Assert.NotEqual((4, 2), place);
            }
        }
    }

    [Fact]
    public void FindsPlacesWhileThePlayerIsOnAHill()
    {
        MapData map = MapParser.Parse("hill: 5, 3, 2, 1\n" + string.Join('\n', Enumerable.Repeat("..........", 6).Prepend("P.........")));
        var places = Enumerable.Range(0, 100).Select(seed => SpawnRules.ChoosePlace(
            map, CellSize, Center(map, (5, 3)), 6f, [], new Random(seed))!.Value).ToHashSet();
        Assert.True(places.Count > 10);
        Assert.All(places, place => Assert.True(map.IsPassable(place.Column, place.Row)));
    }

    [Fact]
    public void ANewEnemyCanComeFromTheOtherSideOfAHillButNotFromOnTopOfIt()
    {
        // The hill fills the way between the walls.
        MapData map = MapParser.Parse("hill: 3, 1, 1.5, 1\nP#...##\n.....#.\n.#...#.\n.......");
        map = map with { Cells = (Cell[,])map.Cells.Clone() };
        map.Cells[1, 3] = map.Cells[2, 3] = map.Cells[3, 3] = Cell.Wall;
        Assert.False(map.IsPassable(3, 1));
        Assert.True(map.IsDrivable(3, 1));
        Assert.False(map.IsDrivable(1, 0));
        Assert.False(map.IsDrivable(-1, 1));
        var places = Enumerable.Range(0, 100).Select(seed => SpawnRules.ChoosePlace(
            map, CellSize, Center(map, (0, 0)), 4f, [], new Random(seed))!.Value).Order().Distinct();
        Assert.Equal([(4, 3), (5, 3), (6, 1), (6, 2), (6, 3)], places);

        HashSet<(int, int)> taken = [(0, 0), (0, 1), (0, 2), (0, 3), (1, 1)];
        Assert.Equal((4, 3), SearchRules.NearestFree(map, (0, 0), taken));
    }

    /// <summary>All places that come up over many seeds, in order.</summary>
    private static (int Column, int Row)[] Places(
        string map, float leastDistance, params (int Column, int Row)[] tanks) =>
        [.. Enumerable.Range(0, 100).Select(seed => Place(map, leastDistance, seed, tanks)!.Value).Distinct().Order()];

    private static Vector2 Center(MapData map, (int Column, int Row) cell)
    {
        (float x, float z) = map.CenterOf(cell.Column, cell.Row, CellSize);
        return new Vector2(x, z);
    }

    [Fact]
    public void ANewEnemyIsFarAwayAndBehindAWall() =>
        Assert.Equal([(5, 2), (6, 2)], Places("P......\n.######\n.......", 10f));

    [Theory]
    [InlineData('#', true)]
    [InlineData('O', true)]
    [InlineData('Y', false)]
    [InlineData('=', false)]
    public void OnlyWallsAndRocksAreCover(char cell, bool isCover)
    {
        string map = $"P......\n.{new string(cell, 6)}\n.......";
        (int Column, int Row)[] places = Places(map, 10f);
        (int Column, int Row)[] behind = [(5, 2), (6, 2)];
        Assert.Equal(isCover ? behind : [(5, 0), (5, 2), (6, 0), (6, 2)], places);
    }

    /// <summary>A hill 3 m high and 14 m wide in the middle of open ground.</summary>
    private static readonly MapData Hill = MapParser.Parse(
        "hill: 15, 15, 7, 3\n" + string.Join('\n', Enumerable.Repeat(new string('.', 31), 30).Prepend("P" + new string('.', 30))));

    private static HashSet<(int Column, int Row)> PlacesAround(Vector2 player, float leastDistance) =>
        [.. Enumerable.Range(0, 300).Select(seed => SpawnRules.ChoosePlace(
            Hill, CellSize, player, leastDistance, [], new Random(seed))!.Value)];

    [Fact]
    public void AHillHidesWhatIsBehindIt()
    {
        HashSet<(int Column, int Row)> places = PlacesAround(Center(Hill, (4, 15)), 12f);
        Assert.True(places.Count > 20);
        Assert.All(places, place => Assert.True(place.Column > 15));
        Assert.Contains(places, place => place.Row == 15);
    }

    [Fact]
    public void TheEdgeOfAHillHidesNothing()
    {
        // The line of sight leads over cells of the hill where the ground is lower than the eyes.
        Vector2 player = Center(Hill, (4, 9));
        Assert.False(Hill.IsPassable(15, 9));
        Assert.DoesNotContain((27, 9), PlacesAround(player, 12f));
        Assert.Contains((27, 14), PlacesAround(player, 12f));
    }

    [Fact]
    public void FromTheTopOfAHillNothingOnOpenGroundIsHidden()
    {
        // Then every place far enough away comes up, on all sides.
        HashSet<(int Column, int Row)> places = PlacesAround(Center(Hill, (15, 15)), 24f);
        Assert.Contains(places, place => place.Column < 5);
        Assert.Contains(places, place => place.Column > 25);
        Assert.Contains(places, place => place.Row < 5);
        Assert.Contains(places, place => place.Row > 25);

        // A wall on the far side is cover, and the hill beside the wall is not.
        MapData walled = MapParser.Parse(
            "hill: 15, 15, 7, 3\n" + string.Join('\n', Enumerable.Range(0, 31).Select(row =>
                (row == 0 ? "P" : ".") + new string('.', 25) + (row is >= 10 and <= 20 ? "#" : ".") + "....")));
        Assert.All(Enumerable.Range(0, 100), seed => Assert.True(SpawnRules.ChoosePlace(
            walled, CellSize, Center(walled, (15, 15)), 20f, [], new Random(seed))!.Value.Column > 26));
    }

    [Fact]
    public void HalfATankInSightIsNotHidden()
    {
        // The wall hides the middle of the last cell but not its side, so the visible cells count the same.
        (int Column, int Row)[] places = Places("P....\n...#.\n.....", 8f);
        Assert.Equal([(4, 0), (4, 1), (4, 2)], places);
    }

    [Fact]
    public void AFarPlaceInSightIsBetterThanANearOne() => Assert.Equal([(4, 0), (5, 0)], Places("P.....", 8f));

    [Fact]
    public void WithoutAFarPlaceItIsTheFarthest() => Assert.Equal([(5, 0)], Places("P.....", 100f));

    [Fact]
    public void KeepsOffOtherTanksButGoesPastThem()
    {
        Assert.Equal([(5, 0), (6, 0)], Places("P......", 8f, (4, 0)));
        Assert.Equal([(4, 0)], Places("P.....", 100f, (5, 0)));
    }

    [Fact]
    public void NoFreeCellGivesNoPlace()
    {
        Assert.Null(Place("P", 0f, 1));
        Assert.Null(Place("P..", 0f, 1, (1, 0), (2, 0)));
    }

    [Fact]
    public void NeverOnAPracticeTargetOrBehindOneOrOutOfReach()
    {
        Assert.Equal([(2, 0)], Places("P..T..", 100f));
        Assert.Equal([(2, 0)], Places("P..#..", 100f));
    }

    [Fact]
    public void TheSameSeedRepeatsTheSamePlace()
    {
        const string Map = "P......\n.######\n.......";
        Assert.All(Enumerable.Range(0, 20), seed => Assert.Equal(Place(Map, 4f, seed), Place(Map, 4f, seed)));
    }

    [Theory]
    [InlineData("basic.txt")]
    [InlineData("town.txt")]
    [InlineData("lanes.txt")]
    public void EveryMapHasAFarHiddenPlaceWhereverThePlayerIs(string name)
    {
        MapData map = MapParser.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "maps", name)));
        for (int row = 0; row < map.Height; row++)
        {
            for (int column = 0; column < map.Width; column++)
            {
                if (!map.IsPassable(column, row))
                {
                    continue;
                }

                Vector2 player = Center(map, (column, row));
                (int Column, int Row)? place = SpawnRules.ChoosePlace(
                    map, CellSize, player, 12f, [new Circle(player, 1.95f)], new Random(row * 100 + column));

                Assert.NotNull(place);
                Assert.True(map.IsPassable(place.Value.Column, place.Value.Row));
                Assert.True(Vector2.Distance(player, Center(map, place.Value)) >= 12f);
                Assert.False(Clearance.IsClear(map, CellSize, player, Center(map, place.Value), 0.01f));
            }
        }
    }

    [Theory]
    [InlineData(0, 0, 1, 0)]
    [InlineData(4, 0, -1, 0)]
    [InlineData(0, 3, 0, -1)]
    [InlineData(1, 0, 1, 0)]
    public void FacesTheMostOpenCells(int column, int row, int expectedColumn, int expectedRow) => Assert.Equal(
        (expectedColumn, expectedRow),
        SpawnRules.OpenDirection(MapParser.Parse("P....\n.####\n.####\n.####"), (column, row)));
}
