using System;
using System.Collections.Generic;
using System.Linq;
using TankGame.Core;
using Xunit;

namespace TankGame.Tests;

public class SiegeStartsTests
{
    /// <summary>Three rows with places side by side, as on the test route.</summary>
    private static readonly (int Column, int Row)[] Rows =
        [(6, 12), (11, 12), (3, 20), (8, 20), (14, 20), (6, 28), (11, 28)];

    [Fact]
    public void SpreadsThemOutAlongTheRoute()
    {
        for (int seed = 0; seed < 200; seed++)
        {
            Assert.Equal([12, 20, 28], SiegeStarts.Choose(Rows, 3, new Random(seed)).Select(place => place.Row).Order());
        }
    }

    [Fact]
    public void EveryPlaceIsUsedSometimes()
    {
        var used = new HashSet<(int, int)>(
            Enumerable.Range(0, 200).SelectMany(seed => SiegeStarts.Choose(Rows, 3, new Random(seed))));
        Assert.Equal(Rows.Length, used.Count);
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(5, 5)]
    [InlineData(6, 6)]
    [InlineData(7, 7)]
    [InlineData(20, 7)]
    public void ChoosesAsManyDifferentPlacesAsThereAre(int count, int expected)
    {
        for (int seed = 0; seed < 50; seed++)
        {
            (int, int)[] chosen = SiegeStarts.Choose(Rows, count, new Random(seed));
            Assert.Equal(expected, chosen.Length);
            Assert.Equal(expected, chosen.Distinct().Count());
            Assert.Subset(Rows.ToHashSet(), chosen.ToHashSet());
        }
    }

    [Fact]
    public void NeighborsAreUsedWhenThereIsNothingElse()
    {
        Assert.Equal(2, SiegeStarts.Choose([(1, 1), (2, 1), (3, 1)], 2, new Random(1)).Distinct().Count());
        Assert.Empty(SiegeStarts.Choose([], 3, new Random(1)));
    }

    [Fact]
    public void TheSameSeedRepeatsTheChoice() =>
        Assert.Equal(SiegeStarts.Choose(Rows, 3, new Random(5)), SiegeStarts.Choose(Rows, 3, new Random(5)));
}
