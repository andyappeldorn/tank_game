using System;
using System.Collections.Generic;
using System.Linq;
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
}
