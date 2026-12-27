using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TankGame.Core;
using Xunit;

namespace TankGame.Tests;

public class AheadPlacesTests
{
    private const float CellSize = 2f;
    private const float TankRoom = 1.8f;

    /// <summary>40 rows: the goal in row 1, a checkpoint in row 20 and the start in row 38. Each row is 2 m.</summary>
    private static readonly SiegeRoute Route = Parse(row => row switch
    {
        0 or 39 => "#########",
        1 => "#!GGGGG!#",
        10 => "#!#####!#", // only the strips lead through
        15 => "#!..H..!#",
        20 => "#!..C..!#",
        38 => "#!..P..!#",
        _ => "#!.....!#",
    });

    private static readonly SiegeRoute OpenRoute = Parse(row => row switch
    {
        0 or 39 => "#########",
        1 => "#!GGGGG!#",
        15 => "#!..H..!#",
        20 => "#!..C..!#",
        30 => "#!.###.!#",
        31 => "#!.#.#.!#",
        32 => "#!.###.!#",
        38 => "#!..P..!#",
        _ => "#!.....!#",
    });

    [Theory]
    [InlineData(38)]
    [InlineData(27)]
    [InlineData(21)]
    public void PlacesLieAheadWithinTheDistance(int playerRow)
    {
        var chosen = ChooseMany(OpenRoute, playerRow, mostAhead: 30f);
        Assert.Equal(playerRow - 6, chosen.Max(cell => cell.Row));
        Assert.Equal(playerRow - 15, chosen.Min(cell => cell.Row));
    }

    [Fact]
    public void NothingLiesOnAMarkInAWallOrWhereTheTankCannotGo()
    {
        var chosen = ChooseMany(OpenRoute, 38, mostAhead: 1000f);
        Assert.DoesNotContain((4, 15), chosen);
        Assert.DoesNotContain((4, 20), chosen);
        Assert.DoesNotContain((4, 31), chosen);
        Assert.All(chosen, cell => Assert.True(OpenRoute.Map.IsPassable(cell.Column, cell.Row)));
        Assert.All(chosen, cell => Assert.False(OpenRoute.IsStrip(cell.Column, cell.Row)));
        Assert.Equal(2, chosen.Min(cell => cell.Row));

        // Rows 2 to 32 have 5 cells each, but for the two marks, and three walled ones in each of rows 30 to 32.
        Assert.Equal(31 * 5 - 2 - 9, chosen.Count);
    }

    [Fact]
    public void NothingLiesWhereOnlyAStripLeads() =>
        Assert.Equal(11, ChooseMany(Route, 38, mostAhead: 1000f).Min(cell => cell.Row));

    [Fact]
    public void KeepsItsDistanceFromItemsAndEnemies()
    {
        AheadPlaces places = Places(OpenRoute, 40f);
        var random = new Random(1);
        for (int i = 0; i < 500; i++)
        {
            (int Column, int Row) cell = places.Choose(At(OpenRoute, 4, 38), [At(OpenRoute, 3, 27)], [(4, 23)], random)!.Value;
            Assert.True(Vector2.Distance(At(OpenRoute, cell), At(OpenRoute, 4, 23)) >= 8f);
            Assert.NotEqual((3, 27), cell);
        }
    }

    [Theory]
    [InlineData(8, true)]
    [InlineData(7, false)]
    [InlineData(1, false)]
    public void ThereIsNoRoomCloseToTheGoal(int playerRow, bool hasRoom) =>
        Assert.Equal(hasRoom, Places(OpenRoute, 80f).Choose(At(OpenRoute, 4, playerRow), [], [], new Random(1)) is not null);

    [Fact]
    public void ThereIsNoPlaceWhenTheItemsLeaveNoRoom() =>
        Assert.Null(Places(OpenRoute, 14f).Choose(At(OpenRoute, 4, 28), [], [(4, 22)], new Random(1)));

    [Fact]
    public void AsksForTheEnemiesOnlyWhenThereIsRoom()
    {
        IEnumerable<Vector2> enemies = Enumerable.Range(0, 1).Select<int, Vector2>(_ => throw new InvalidOperationException());
        Assert.Null(Places(OpenRoute, 80f).Choose(At(OpenRoute, 4, 7), enemies, [], new Random(1)));
        Assert.Throws<InvalidOperationException>(
            () => Places(OpenRoute, 80f).Choose(At(OpenRoute, 4, 38), enemies, [], new Random(1)));
    }

    [Theory]
    [InlineData(28, false)] // level with the player
    [InlineData(33, false)] // 10 m behind
    [InlineData(34, true)]
    [InlineData(8, false)] // 40 m ahead
    [InlineData(3, false)] // 50 m ahead
    [InlineData(2, true)]
    public void AnItemIsOutOfPlaceFarBehindOrTooFarAhead(int row, bool isOut) =>
        Assert.Equal(isOut, Places(OpenRoute, 40f).IsOutOfPlace((4, row), At(OpenRoute, 4, 28)));

    [Fact]
    public void ANewPlaceIsNeverOutOfPlace()
    {
        AheadPlaces places = Places(OpenRoute, 40f);
        Vector2 player = At(OpenRoute, 4, 33);
        Assert.All(ChooseMany(OpenRoute, 33, 40f), cell => Assert.False(places.IsOutOfPlace(cell, player)));
    }

    [Fact]
    public void TheSameSeedRepeatsTheSamePlaces()
    {
        Assert.Equal(Choices(7), Choices(7));
        Assert.NotEqual(Choices(7), Choices(8));

        static List<(int, int)?> Choices(int seed)
        {
            var random = new Random(seed);
            AheadPlaces places = Places(OpenRoute, 40f);
            return [.. Enumerable.Range(0, 20).Select(_ => places.Choose(At(OpenRoute, 4, 38), [], [], random))];
        }
    }

    private static SiegeRoute Parse(Func<int, string> row) =>
        SiegeRoute.Parse(string.Join('\n', Enumerable.Range(0, 40).Select(row)));

    private static AheadPlaces Places(SiegeRoute route, float mostAhead) => new(route, CellSize, mostAhead, TankRoom, 8f);

    private static HashSet<(int Column, int Row)> ChooseMany(SiegeRoute route, int playerRow, float mostAhead)
    {
        var random = new Random(1);
        AheadPlaces places = Places(route, mostAhead);
        return [.. Enumerable.Range(0, 5000).Select(_ => places.Choose(At(route, 4, playerRow), [], [], random)!.Value)];
    }

    private static Vector2 At(SiegeRoute route, (int Column, int Row) cell) => At(route, cell.Column, cell.Row);

    private static Vector2 At(SiegeRoute route, int column, int row)
    {
        (float x, float z) = route.Map.CenterOf(column, row, CellSize);
        return new Vector2(x, z);
    }
}
