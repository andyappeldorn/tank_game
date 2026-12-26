using System;
using System.Collections.Generic;
using System.Linq;
using TankGame.Core;
using Xunit;

namespace TankGame.Tests;

public class PowerUpChoiceTests
{
    [Fact]
    public void AnyKindCanComeFirst() => Assert.Equal([0, 1, 2, 3, 4], ChooseMany(5, []));

    [Fact]
    public void TakesOnlyKindsThatAreNotOnTheMap() => Assert.Equal([0, 2, 4], ChooseMany(5, [3, 1]));

    [Fact]
    public void TakesTheRarestKindsWhenAllAreOnTheMap()
    {
        Assert.Equal([0, 1, 2], ChooseMany(3, [2, 0, 1]));
        Assert.Equal([0, 2], ChooseMany(3, [0, 1, 2, 1]));
        Assert.Equal([2], ChooseMany(3, [0, 1, 2, 1, 0]));
    }

    [Theory]
    [InlineData(5)]
    [InlineData(8)]
    [InlineData(12)]
    public void KindsRepeatAsEvenlyAsPossible(int number)
    {
        for (int seed = 0; seed < 50; seed++)
        {
            var random = new Random(seed);
            var onMap = new List<int>();
            for (int i = 0; i < number; i++)
            {
                onMap.Add(PowerUpChoice.Choose(5, onMap, random));
            }

            int[] counts = [.. Enumerable.Range(0, 5).Select(kind => onMap.Count(other => other == kind))];
            Assert.InRange(counts.Max() - counts.Min(), 0, 1);
        }
    }

    private static List<int> ChooseMany(int kinds, int[] onMap)
    {
        var random = new Random(1);
        return [.. Enumerable.Range(0, 300).Select(_ => PowerUpChoice.Choose(kinds, onMap, random)).Distinct().Order()];
    }
}
