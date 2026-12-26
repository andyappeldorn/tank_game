using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using TankGame.Core;
using Xunit;

namespace TankGame.Tests;

public class PickupPlacesTests
{
    private const float CellSize = 2f;
    private const float TankRoom = 1.8f;

    [Fact]
    public void ChoosesEveryFreeCellThePlayerCanReachAndNoOther()
    {
        MapData map = MapParser.Parse("P..T.#.\n.....#.\n..####.");

        Assert.Equal(
            [(0, 1), (0, 2), (1, 0), (1, 1), (1, 2), (2, 0), (2, 1), (3, 1), (4, 0), (4, 1)],
            ChooseMany(map, (0, 0)));
    }

    [Fact]
    public void NeverChoosesTheStartWhenThePlayerHasLeftIt()
    {
        MapData map = MapParser.Parse("P...");
        Assert.Equal([(1, 0), (2, 0)], ChooseMany(map, (3, 0)));
    }

    [Fact]
    public void DoesNotChooseACellBehindAPracticeTarget()
    {
        MapData map = MapParser.Parse("P..T..");
        Assert.Equal([(1, 0), (2, 0)], ChooseMany(map, (0, 0)));
    }

    [Fact]
    public void DoesNotChooseACellOnOrBehindAnEnemy()
    {
        MapData map = MapParser.Parse("P.....");
        Assert.Equal([(1, 0), (2, 0)], ChooseMany(map, (0, 0), enemies: [(3, 0)]));
    }

    [Fact]
    public void AnEnemyBetweenTwoCellsIsOnBoth()
    {
        MapData map = MapParser.Parse("P.....");
        Vector2 between = (Center(map, (3, 0)) + Center(map, (4, 0))) / 2f;
        Assert.Equal((2, 0), Places(map, 100f).Choose(Center(map, (0, 0)), [between], [], [], new Random(1)));
    }

    [Fact]
    public void KeepsItsDistanceFromThePlayerPickupsAndAvoidedCells()
    {
        // Cells are 2 m apart, so 4 m leaves out the nearest cell on either side.
        MapData map = MapParser.Parse("P..............");
        Assert.Equal(
            [(2, 0), (6, 0), (10, 0), (14, 0)],
            ChooseMany(map, (0, 0), pickups: [(4, 0), (12, 0)], avoided: [(8, 0)], leastDistance: 4f));
    }

    [Fact]
    public void TakesTheFarthestCellWhenAllAreNear()
    {
        MapData map = MapParser.Parse("P....");
        Assert.Equal([(4, 0)], ChooseMany(map, (0, 0), leastDistance: 100f));
        Assert.Equal([(2, 0)], ChooseMany(map, (0, 0), avoided: [(4, 0)], leastDistance: 100f));
    }

    [Fact]
    public void ReturnsToTheSameCellWhenThereIsNoOther()
    {
        MapData map = MapParser.Parse("P..");
        Assert.Equal([(2, 0)], ChooseMany(map, (0, 0), pickups: [(1, 0)], avoided: [(2, 0)], leastDistance: 100f));
    }

    [Theory]
    [InlineData("P")]
    [InlineData("P#\n#.")]
    [InlineData("PT")]
    public void HasNoPlaceOnAMapWithoutFreeCells(string text)
    {
        MapData map = MapParser.Parse(text);
        Assert.Null(Places(map, 8f).Choose(Center(map, (0, 0)), [], [], [], new Random(1)));
    }

    [Fact]
    public void HasNoPlaceWhenPickupsFillTheMap()
    {
        MapData map = MapParser.Parse("P..");
        Assert.Null(Places(map, 8f).Choose(Center(map, (0, 0)), [], [(1, 0), (2, 0)], [], new Random(1)));
    }

    [Fact]
    public void TheSameSeedRepeatsTheSamePlaces()
    {
        MapData map = MapParser.Parse(string.Join('\n', Enumerable.Repeat("..........", 9).Append("P.........")));
        Assert.Equal(Choices(7), Choices(7));
        Assert.NotEqual(Choices(7), Choices(8));

        List<(int, int)?> Choices(int seed)
        {
            var random = new Random(seed);
            return [.. Enumerable.Range(0, 20).Select(_ => Places(map, 8f).Choose(Vector2.Zero, [], [], [], random))];
        }
    }

    /// <summary>The cells come from the first, simpler version of the search. They change if it visits cells in another order.</summary>
    [Theory]
    [InlineData(1, 8f, 6, 0)]
    [InlineData(2, 8f, 15, 0)]
    [InlineData(3, 8f, 10, 8)]
    [InlineData(4, 8f, 17, 1)]
    [InlineData(1, 0f, 2, 0)]
    [InlineData(2, 0f, 13, 0)]
    [InlineData(1, 100f, 19, 0)] // all cells are nearer, so the farthest one
    public void TheSameSeedGivesTheSameCellAsBefore(int seed, float leastDistance, int column, int row)
    {
        MapData map = MapParser.Parse(
            """
            ....................
            .P.....##......E....
            .......##...........
            ...##.......####....
            ...##..T....#..#....
            ............#..#....
            .....####...........
            ........#......##...
            ....................
            """);
        Vector2[] enemies = [Center(map, (15, 1)), Center(map, (5, 8)) + new Vector2(0.7f, -0.4f)];
        Vector2 player = Center(map, (2, 5)) + new Vector2(0.5f, 0.3f);

        (int Column, int Row)? cell = Places(map, leastDistance)
            .Choose(player, enemies, [(9, 4), (18, 7)], [(10, 0)], new Random(seed));

        Assert.Equal((column, row), cell);
    }

    [Theory]
    [InlineData("=")]
    [InlineData("Y")]
    public void APlayerOnAFenceOrTreeCellHasThePlacesItCanReachFromItsStart(string cell)
    {
        // The cell at (4, 1) is a gap that no tank can leave, and nearest to the player.
        MapData map = MapParser.Parse($"P..{cell}###\n...{cell}.##\nT..{cell}###\n.######");
        Assert.Equal([(0, 1), (1, 0), (1, 1), (1, 2), (2, 0), (2, 1), (2, 2)], ChooseMany(map, (3, 1)));
    }

    [Fact]
    public void APlayerOnAHillHasPlacesAllAroundItAlsoWhenEnemiesStandAtItsFoot()
    {
        MapData map = MapParser.Parse("hill: 5, 3, 2, 1\n" + string.Join('\n', Enumerable.Repeat("..........", 6).Prepend("P.........")));
        Assert.False(map.IsPassable(5, 3));
        List<(int Column, int Row)> cells = ChooseMany(map, (5, 3), enemies: [(1, 0), (0, 1)], leastDistance: 6f);
        Assert.Contains((0, 6), cells);
        Assert.Contains((9, 0), cells);
        Assert.All(cells, cell => Assert.True(map.IsPassable(cell.Column, cell.Row)));
        Assert.All(cells, cell => Assert.True(Vector2.Distance(Center(map, cell), Center(map, (5, 3))) >= 6f));
    }

    [Fact]
    public void HasNoPlaceForAPlayerOutsideTheMap()
    {
        MapData map = MapParser.Parse("P..\n...");
        Assert.Null(Places(map, 0f).Choose(new Vector2(100f, 0f), [], [], [], new Random(1)));
    }

    [Theory]
    [MemberData(nameof(MapFilesTests.MapNames), MemberType = typeof(MapFilesTests))]
    public void EveryMapHasRoomFarFromThePlayerAndTheOtherPickups(string name)
    {
        MapData map = MapParser.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "maps", name)));
        Vector2 player = Center(map, (map.PlayerColumn, map.PlayerRow));
        Vector2[] enemies = [.. map.Enemies.Select(cell => Center(map, cell))];

        for (int seed = 1; seed <= 200; seed++)
        {
            var random = new Random(seed);
            var pickups = new List<(int Column, int Row)>();
            for (int number = 0; number < 3; number++)
            {
                (int Column, int Row) cell = Places(map, 8f).Choose(player, enemies, pickups, [], random)!.Value;

                Assert.True(map.IsPassable(cell.Column, cell.Row));
                Assert.DoesNotContain(cell, map.Targets);
                Assert.DoesNotContain(cell, map.Enemies);
                Assert.All(
                    pickups.Select(other => Center(map, other)).Append(player),
                    place => Assert.True(Vector2.Distance(place, Center(map, cell)) >= 8f));
                pickups.Add(cell);
            }
        }
    }

    [Theory]
    [MemberData(nameof(MapFilesTests.MapNames), MemberType = typeof(MapFilesTests))]
    public void EveryMapHasRoomForThePickupsAndOnePowerUpOfEachKind(string name)
    {
        MapData map = MapParser.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "maps", name)));
        Vector2 player = Center(map, (map.PlayerColumn, map.PlayerRow));
        Vector2[] enemies = [.. map.Enemies.Select(cell => Center(map, cell))];
        int count = 3 + Enum.GetValues<PowerUpKind>().Length;

        for (int seed = 1; seed <= 200; seed++)
        {
            var random = new Random(seed);
            var items = new List<(int Column, int Row)>();
            for (int number = 0; number < count; number++)
            {
                (int Column, int Row) cell = Places(map, 8f).Choose(player, enemies, items, [], random)!.Value;

                Assert.True(map.IsPassable(cell.Column, cell.Row));
                Assert.DoesNotContain(cell, map.Targets);
                Assert.DoesNotContain(cell, items);
                Assert.All(
                    enemies.Append(player),
                    tank => Assert.True(Vector2.Distance(tank, Center(map, cell)) >= TankRoom));
                items.Add(cell);
            }
        }
    }

    [Fact]
    public void AnEnemyStartIsFreeOnceTheEnemyHasLeftIt()
    {
        MapData map = MapParser.Parse("P.E.T");
        Assert.Equal([(1, 0), (2, 0), (3, 0)], ChooseMany(map, (0, 0)));
    }

    private static PickupPlaces Places(MapData map, float leastDistance) => new(map, CellSize, TankRoom, leastDistance);

    private static Vector2 Center(MapData map, (int Column, int Row) cell)
    {
        (float x, float z) = map.CenterOf(cell.Column, cell.Row, CellSize);
        return new Vector2(x, z);
    }

    private static List<(int Column, int Row)> ChooseMany(
        MapData map,
        (int Column, int Row) player,
        (int Column, int Row)[]? enemies = null,
        (int Column, int Row)[]? pickups = null,
        (int Column, int Row)[]? avoided = null,
        float leastDistance = 0f)
    {
        var random = new Random(1);
        PickupPlaces places = Places(map, leastDistance);
        Vector2[] tanks = [.. (enemies ?? []).Select(cell => Center(map, cell))];
        return [.. Enumerable.Range(0, 300)
            .Select(_ => places.Choose(Center(map, player), tanks, pickups ?? [], avoided ?? [], random)!.Value)
            .Distinct().Order()];
    }
}
