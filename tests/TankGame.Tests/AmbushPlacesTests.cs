using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TankGame.Core;
using Xunit;

namespace TankGame.Tests;

/// <summary>Cells are 2 m wide. The player comes from the bottom.</summary>
public class AmbushPlacesTests
{
    private const float CellSize = 2f;

    // A building with a hiding place above it, and a strip on each side.
    private const string Text = """
        #!GGGGGGG!#
        #!.......!#
        #!.......!#
        #!..H....!#
        #!.###...!#
        #!.......!#
        #!.......!#
        #!.......!#
        #!...P...!#
        """;

    private static readonly SiegeRoute Route = SiegeRoute.Parse(Text);
    private static readonly MapData Map = Route.Map;
    private static readonly (int Column, int Row) Home = Route.HidingPlaces[0];
    private static readonly Vector2 Player = At((5, 8));
    private static readonly HashSet<(int Column, int Row)> None = [];

    private static Vector2 At((int Column, int Row) cell)
    {
        (float x, float z) = Map.CenterOf(cell.Column, cell.Row, CellSize);
        return new Vector2(x, z);
    }

    private static List<(int Column, int Row)> Reachable(float most = 20f) =>
        SearchRules.ReachableFrom(AmbushPlaces.Surroundings(Route, CellSize, Home, most), Home, None, 10);

    private static (int Column, int Row)? FiringPlace(
        int seed, float range = 14f, (int, int)? last = null, IReadOnlyList<Circle>? others = null, Vector2? player = null) =>
        AmbushPlaces.ChooseFiringPlace(Map, CellSize, Reachable(), player ?? Player, range, 0.5f, others ?? [], last, new Random(seed));

    [Fact]
    public void SurroundingsLeaveOutStripsWallsAndWhatIsTooFar()
    {
        MapData near = AmbushPlaces.Surroundings(Route, CellSize, Home, 5f);
        Assert.Equal((Map.Width, Map.Height), (near.Width, near.Height));
        for (int row = 0; row < Map.Height; row++)
        {
            for (int column = 0; column < Map.Width; column++)
            {
                bool expected = Map.IsPassable(column, row) && !Route.IsStrip(column, row)
                    && Vector2.Distance(At((column, row)), At(Home)) <= 5f;
                Assert.Equal(expected, near.IsPassable(column, row));
            }
        }

        Assert.True(Map.IsPassable(1, 3));
    }

    [Fact]
    public void TheHidingPlaceIsOpenEvenOnAStrip()
    {
        MapData map = AmbushPlaces.Surroundings(Route, CellSize, (1, 3), 5f);
        Assert.True(map.IsPassable(1, 3));
        Assert.False(map.IsPassable(1, 4));
        Assert.True(map.IsPassable(2, 3));
    }

    [Theory]
    [InlineData(4, 1, 4, 4)] // nothing below for two cells
    [InlineData(4, 3, 6, 7)] // both ends are two cells away: toward the middle
    [InlineData(3, 3, 2, 7)] // the nearer end
    [InlineData(5, 3, 6, 7)]
    public void LooksDownOrPastTheNearestEndOfTheWall(int column, int row, int watchColumn, int watchHalfRows) =>
        Assert.Equal(At((watchColumn, 0)) + new Vector2(0f, watchHalfRows), AmbushPlaces.WatchPoint(Map, CellSize, (column, row)));

    [Fact]
    public void LooksDownWhenItIsClosedIn()
    {
        MapData map = MapParser.Parse("P....\n###..\n#.#..\n###..\n.....");
        (float x, float z) = map.CenterOf(1, 3, CellSize);
        Assert.Equal(new Vector2(x, z), AmbushPlaces.WatchPoint(map, CellSize, (1, 2)));
    }

    [Fact]
    public void FiringPlacesHaveAClearLineAndAreCloseToCover()
    {
        var used = new HashSet<(int Column, int Row)>();
        for (int seed = 0; seed < 50; seed++)
        {
            (int Column, int Row) place = FiringPlace(seed)!.Value;
            used.Add(place);
            Assert.True(Clearance.IsClear(Map, CellSize, At(place), Player, 0.5f));
            Assert.InRange(Vector2.Distance(At(place), Player), 5f, 14f);
            Assert.Contains(Reachable(), cell =>
                Math.Abs(cell.Column - place.Column) + Math.Abs(cell.Row - place.Row) <= 2
                && SpawnRules.IsHidden(Map, CellSize, Player, At(cell)));
        }

        Assert.True(used.Count > 1);
    }

    [Fact]
    public void FindsNoFiringPlaceOutOfRange()
    {
        Assert.Null(FiringPlace(1, player: Player + new Vector2(0f, 40f)));
        Assert.Null(AmbushPlaces.ChooseFiringPlace(
            Map, CellSize, Reachable(5f), Player, 6f, 0.5f, [], null, new Random(1)));
    }

    [Fact]
    public void ChangesItsFiringPlaceWhenItCan()
    {
        (int Column, int Row) first = FiringPlace(1)!.Value;
        for (int seed = 0; seed < 50; seed++)
        {
            Assert.NotEqual(first, FiringPlace(seed, last: first));
        }

        Assert.Equal(first, AmbushPlaces.ChooseFiringPlace(
            Map, CellSize, [first], Player, 14f, 0.5f, [], first, new Random(1)));
    }

    [Fact]
    public void DoesNotFireThroughAnotherEnemy()
    {
        var other = new Circle(At((6, 5)), 0.8f);
        for (int seed = 0; seed < 50; seed++)
        {
            (int Column, int Row)? place = FiringPlace(seed, others: [other]);
            Assert.NotNull(place);
            Assert.False(FiringPlaces.IsBlocked(At(place.Value), Player, [other]));
        }
    }

    [Fact]
    public void CoverIsOutOfSightAndNear()
    {
        var used = new HashSet<(int Column, int Row)>();
        for (int seed = 0; seed < 50; seed++)
        {
            (int Column, int Row) cover = AmbushPlaces.ChooseCover(Map, CellSize, Reachable(), Player, new Random(seed))!.Value;
            used.Add(cover);
            Assert.True(SpawnRules.IsHidden(Map, CellSize, Player, At(cover)));
        }

        Assert.InRange(used.Count, 2, 4);
    }

    [Fact]
    public void FindsNoCoverOnOpenGround()
    {
        List<(int Column, int Row)> open = [(3, 6), (4, 6), (5, 6)];
        Assert.Null(AmbushPlaces.ChooseCover(Map, CellSize, open, Player, new Random(1)));
        Assert.Null(AmbushPlaces.ChooseCover(Map, CellSize, [], Player, new Random(1)));
    }

    [Fact]
    public void TheSameSeedChoosesTheSame() => Assert.Equal(
        Enumerable.Range(0, 20).Select(seed => FiringPlace(seed)),
        Enumerable.Range(0, 20).Select(seed => FiringPlace(seed)));
}
