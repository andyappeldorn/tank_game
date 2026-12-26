using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TankGame.Core;
using Xunit;

namespace TankGame.Tests;

/// <summary>Cells are 2 m wide. The enemy that looks for a place is on the left, with the target to its right.</summary>
public class FiringPlacesTests
{
    private const string OpenGround = "P.......\n........\n........\n........\n........";
    private static readonly MapData Open = MapParser.Parse(OpenGround);

    [Fact]
    public void OnlyATankOnTheLineBlocksIt()
    {
        var target = new Vector2(8f, 0f);
        Assert.True(FiringPlaces.IsBlocked(Vector2.Zero, target, [new Circle(new Vector2(4f, 0.7f), 0.8f)]));
        Assert.False(FiringPlaces.IsBlocked(Vector2.Zero, target, [new Circle(new Vector2(4f, 0.9f), 0.8f)]));
        Assert.False(FiringPlaces.IsBlocked(Vector2.Zero, target, [new Circle(new Vector2(10f, 0f), 0.8f)]));
        Assert.False(FiringPlaces.IsBlocked(Vector2.Zero, target, []));
    }

    [Fact]
    public void ChoosesANearPlaceWithAClearLine()
    {
        (int Column, int Row)? place = Choose(Open, start: (1, 2), target: (5, 2), blocker: (3, 2));
        Assert.NotNull(place);
        Assert.Equal(3, Steps((1, 2), place.Value));
        Assert.False(FiringPlaces.IsBlocked(
            At(Open, place.Value), At(Open, (5, 2)), [new Circle(At(Open, (3, 2)), 1.3f)]));
    }

    [Fact]
    public void WithHardlyAnyRoomBesideTheLineThereCanStillBeAPlace()
    {
        // The target is in a passage that another enemy nearly fills.
        MapData map = MapParser.Parse("P..#...\n...#...\n.......\n...#...\n...#...");
        Vector2 target = At(map, (6, 2));
        Assert.Null(ChooseWith(0.5f));
        Assert.NotNull(ChooseWith(0.01f));

        (int Column, int Row)? ChooseWith(float room) => FiringPlaces.Choose(
            map, 2f, (1, 2), target, new HashSet<(int Column, int Row)> { (3, 2) }, 9, 11f, 0.8f, room,
            [new Circle(At(map, (3, 2)) + new Vector2(0f, 0.7f), 0.65f)], []);
    }

    [Theory]
    [InlineData(0.5f)]
    [InlineData(0.01f)]
    public void NeverChoosesAPlaceBehindAWall(float room)
    {
        MapData map = MapParser.Parse("P..#...\n...#...\n...#...");
        Assert.Null(FiringPlaces.Choose(
            map, 2f, (1, 1), At(map, (5, 1)), new HashSet<(int Column, int Row)>(), 9, 11f, 0.8f, room, [], []));
    }

    [Fact]
    public void StaysWithinTheRangeAndTheSteps()
    {
        (int Column, int Row)? near = Choose(Open, (1, 2), (5, 2), (3, 2), range: 4.1f);
        Assert.NotNull(near);
        Assert.True(Vector2.Distance(At(Open, near.Value), At(Open, (5, 2))) <= 4.1f);
        Assert.Null(Choose(Open, (1, 2), (5, 2), (3, 2), range: 4.1f, steps: 2));
        Assert.Null(Choose(Open, (1, 2), (5, 2), (3, 2), range: 0.5f));
    }

    [Fact]
    public void LeavesOutPlacesThatAreTaken()
    {
        (int Column, int Row) first = Choose(Open, (1, 2), (5, 2), (3, 2))!.Value;
        (int Column, int Row)? second = Choose(Open, (1, 2), (5, 2), (3, 2), occupied: [first]);
        Assert.NotNull(second);
        Assert.NotEqual(first, second);
    }

    [Fact]
    public void DoesNotBlockAnotherEnemy()
    {
        (int Column, int Row) first = Choose(Open, (1, 2), (5, 2), (3, 2))!.Value;

        // The other one fires past the middle of the place that would be chosen without it.
        Vector2 target = At(Open, (5, 2));
        Vector2 shooter = target + (At(Open, first) - target) * 1.5f;
        (int Column, int Row)? second = Choose(Open, (1, 2), (5, 2), (3, 2), shooters: [shooter]);
        Assert.NotNull(second);
        Assert.False(FiringPlaces.IsBlocked(shooter, target, [new Circle(At(Open, second.Value), 0.8f)]));
    }

    [Fact]
    public void WallsHideATargetAndCloseOffPlaces()
    {
        // In a passage there is nowhere to go.
        MapData passage = MapParser.Parse("########\nP.......\n########");
        Assert.Null(Choose(passage, (1, 1), (5, 1), (3, 1)));

        MapData walled = MapParser.Parse("P.......\n........\n........\n..####..\n........");
        (int Column, int Row)? place = Choose(walled, (1, 4), (5, 2), (3, 2), range: 20f);
        Assert.NotNull(place);
        Assert.NotEqual(4, place.Value.Row);
    }

    [Theory]
    [InlineData('=', true)]
    [InlineData('Y', true)]
    [InlineData('O', false)]
    [InlineData('#', false)]
    public void FiresPastFencesAndTreesButNotRocksOrWalls(char obstacle, bool found)
    {
        // The target stands in a row of its own. Every place in reach has the obstacles between it and the target.
        MapData map = MapParser.Parse($"P.......\n........\n........\n{new string(obstacle, 8)}\n........");
        (int Column, int Row)? place = Choose(map, (1, 2), (3, 4), (2, 3), range: 20f);
        Assert.Equal(found, place is not null);
        Assert.True(place is null || place.Value.Row < 3);
    }

    [Theory]
    [InlineData('=')]
    [InlineData('Y')]
    public void TheWayThereLeadsAroundFencesAndTrees(char obstacle)
    {
        // The other side can only be reached through the gap on the right.
        MapData map = MapParser.Parse($"P.......\n{new string(obstacle, 7)}.\n........");
        Assert.Null(Choose(map, (5, 0), (1, 2), (3, 1), range: 3f, steps: 8));
        (int Column, int Row)? place = Choose(map, (5, 0), (1, 2), (3, 1), range: 3f, steps: 9);
        Assert.Equal((2, 2), place);

        // Without a gap there is no way, however many steps are allowed.
        MapData closed = MapParser.Parse($"P.......\n{new string(obstacle, 8)}\n........");
        Assert.Null(Choose(closed, (5, 0), (1, 2), (3, 1), range: 3f, steps: 100));
    }

    [Fact]
    public void LeavesOutPlacesFromWhichAHillStopsTheShot()
    {
        Vector2 target = At(Open, (5, 2));
        (int Column, int Row)? place = FiringPlaces.Choose(
            Open, 2f, (1, 2), target, new HashSet<(int Column, int Row)> { (5, 2) }, 9, 8f, 0.8f, 0.5f, [], [], from => from.X > target.X);
        Assert.NotNull(place);
        Assert.True(place.Value.Column > 5);
        Assert.Null(FiringPlaces.Choose(
            Open, 2f, (1, 2), target, new HashSet<(int Column, int Row)>(), 9, 8f, 0.8f, 0.5f, [], [], _ => false));
    }

    [Fact]
    public void FindsAPlaceWhenTheTargetStandsCloseToARock()
    {
        MapData map = MapParser.Parse("P.......\n........\n........\n....OO..\n........");
        Vector2 target = At(map, (4, 2)) + new Vector2(0f, 0.7f);
        (int Column, int Row)? place = FiringPlaces.Choose(
            map, 2f, (1, 2), target, new HashSet<(int Column, int Row)> { (3, 2), (4, 2) }, 6, 8f, 0.8f, 0.5f,
            [new Circle(At(map, (3, 2)), 0.8f)], []);
        Assert.NotNull(place);
        Assert.True(place.Value.Row < 3); // not through the rocks
    }

    [Fact]
    public void MovesOnlyWhenTheLineStaysBlocked()
    {
        var watch = new BlockedLineWatch(1f);
        Assert.False(watch.Update(true, 0.75f));
        Assert.False(watch.Update(false, 0.25f));
        Assert.False(watch.Update(true, 0.75f));
        watch.Restart();
        Assert.False(watch.Update(true, 0.75f));
        Assert.True(watch.Update(true, 0.25f));
    }

    [Fact]
    public void LooksAgainLaterWhenThereWasNowhereToGo()
    {
        var watch = new BlockedLineWatch(0.5f);
        bool[] looks = [.. Enumerable.Range(0, 6).Select(_ => watch.Update(true, 0.25f))];
        Assert.Equal([false, true, false, true, false, true], looks);
    }

    private static (int Column, int Row)? Choose(
        MapData map, (int, int) start, (int, int) target, (int, int) blocker, float range = 8f, int steps = 6,
        HashSet<(int Column, int Row)>? occupied = null, Vector2[]? shooters = null)
    {
        HashSet<(int Column, int Row)> taken = [blocker, target, .. occupied ?? []];
        return FiringPlaces.Choose(
            map, 2f, start, At(map, target), taken, steps, range, 0.8f, 0.5f,
            [new Circle(At(map, blocker), 0.8f)], shooters ?? []);
    }

    private static int Steps((int Column, int Row) a, (int Column, int Row) b) =>
        System.Math.Abs(a.Column - b.Column) + System.Math.Abs(a.Row - b.Row);

    private static Vector2 At(MapData map, (int Column, int Row) cell)
    {
        (float x, float z) = map.CenterOf(cell.Column, cell.Row, 2f);
        return new Vector2(x, z);
    }
}
