using System;
using TankGame.Core;
using Xunit;

namespace TankGame.Tests;

public class SiegeRouteTests
{
    private const string Text = """
        #######
        #!GGG!#
        #!H..!#
        #!.C.!#
        #!..H!#
        #!C..!#
        #!.H.!#
        #!.P.!#
        #######
        """;

    private static readonly SiegeRoute Route = SiegeRoute.Parse(Text);

    [Fact]
    public void ReadsTheMarksAsGround()
    {
        Assert.Equal((1, 3), (Route.GoalRow, Route.Sections));
        Assert.Equal([(2, 5), (3, 3)], Route.Checkpoints);
        Assert.Equal(14, Route.Strips.Count);
        Assert.True(Route.IsStrip(1, 4));
        Assert.False(Route.IsStrip(2, 4));
        foreach ((int column, int row) in (ReadOnlySpan<(int, int)>)[(2, 1), (1, 1), (2, 5), (4, 4)])
        {
            Assert.True(Route.Map.IsPassable(column, row));
        }
    }

    [Theory]
    [InlineData(7, 0)]
    [InlineData(6, 0)]
    [InlineData(5, 1)]
    [InlineData(4, 1)]
    [InlineData(3, 2)]
    [InlineData(1, 2)]
    public void ASectionBeginsAtTheRowOfItsCheckpoint(int row, int section) => Assert.Equal(section, Route.SectionAt(row));

    [Fact]
    public void SectionsHaveAStartAndHidingPlaces()
    {
        Assert.Equal([(3, 7), (2, 5), (3, 3)], [Route.StartOf(0), Route.StartOf(1), Route.StartOf(2)]);
        Assert.Equal([(3, 6)], Route.HidingPlacesIn(0));
        Assert.Equal([(4, 4)], Route.HidingPlacesIn(1));
        Assert.Equal([(2, 2)], Route.HidingPlacesIn(2));
    }

    [Fact]
    public void MeasuresToTheNearEdgeOfTheGoal()
    {
        (_, float start) = Route.Map.CenterOf(3, 7, 2f);
        Assert.Equal(11f, Route.MetersToGoal(start, 2f), 0.001f);
        (_, float goal) = Route.Map.CenterOf(3, 1, 2f);
        Assert.Equal(0f, Route.MetersToGoal(goal, 2f));
    }

    [Theory]
    [InlineData("GGG", "...")]
    [InlineData("#!H..!#", "#!G..!#")]
    [InlineData("#!C..!#", "#!CC.!#")]
    [InlineData("#!.P.!#", "#!CP.!#")]
    public void RejectsAWrongOrderOrGoal(string old, string changed) =>
        Assert.Throws<FormatException>(() => SiegeRoute.Parse(Text.Replace(old, changed)));

    [Fact]
    public void ALineWithTheNumberOfEnemiesDoesNotMoveTheRows() =>
        Assert.Equal(Route.Checkpoints, SiegeRoute.Parse("enemies: 0\n" + Text).Checkpoints);
}
