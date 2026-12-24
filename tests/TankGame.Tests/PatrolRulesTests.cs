using System;
using System.Collections.Generic;
using System.Linq;
using TankGame.Core;
using Xunit;

namespace TankGame.Tests;

public class PatrolRulesTests
{
    private static readonly HashSet<(int Column, int Row)> Nobody = [];

    [Fact]
    public void ChoosesEveryReachableCellFarEnoughAwayAndNoOther()
    {
        MapData map = MapParser.Parse("P.....#.\n......#.\n..####..\n");
        var chosen = ChooseMany(map, (0, 0), Nobody, 4f);

        Assert.Equal([(4, 0), (4, 1), (5, 0), (5, 1)], chosen);
    }

    [Fact]
    public void TakesTheFarthestCellWhenAllAreNear()
    {
        MapData map = MapParser.Parse("P..#....");
        Assert.Equal([(2, 0)], ChooseMany(map, (0, 0), Nobody, 5f));
    }

    [Fact]
    public void DoesNotPassOrChooseOccupiedCells()
    {
        MapData map = MapParser.Parse("P.......");
        Assert.Equal([(3, 0)], ChooseMany(map, (0, 0), new HashSet<(int, int)> { (4, 0) }, 5f));
    }

    [Fact]
    public void HasNowhereToGoWhenBoxedIn()
    {
        MapData map = MapParser.Parse("P#\n##");
        Assert.Null(PatrolRules.ChooseDestination(map, (0, 0), Nobody, 0f, new Random(1)));

        MapData open = MapParser.Parse("P..");
        Assert.Null(PatrolRules.ChooseDestination(open, (0, 0), new HashSet<(int, int)> { (1, 0) }, 0f, new Random(1)));
    }

    [Fact]
    public void CanLeaveACellThatCountsAsOccupied()
    {
        MapData map = MapParser.Parse("P..");
        Assert.Equal([(2, 0)], ChooseMany(map, (0, 0), new HashSet<(int, int)> { (0, 0) }, 2f));
    }

    [Fact]
    public void TheSameSeedRepeatsTheSameChoices()
    {
        MapData map = MapParser.Parse(string.Join('\n', Enumerable.Repeat("..........", 9).Append("P.........")));
        Assert.Equal(Choices(7), Choices(7));
        Assert.NotEqual(Choices(7), Choices(8));

        List<(int, int)?> Choices(int seed)
        {
            var random = new Random(seed);
            return [.. Enumerable.Range(0, 20).Select(_ => PatrolRules.ChooseDestination(map, (5, 5), Nobody, 3f, random))];
        }
    }

    private static List<(int Column, int Row)> ChooseMany(
        MapData map, (int, int) start, IReadOnlySet<(int Column, int Row)> occupied, float leastCells)
    {
        var random = new Random(1);
        return [.. Enumerable.Range(0, 200)
            .Select(_ => PatrolRules.ChooseDestination(map, start, occupied, leastCells, random)!.Value)
            .Distinct().Order()];
    }
}
