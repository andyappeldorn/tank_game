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
    public void TakesAnyKindWhenAllAreOnTheMap() => Assert.Equal([0, 1, 2], ChooseMany(3, [0, 1, 2, 1]));

    private static List<int> ChooseMany(int kinds, int[] onMap)
    {
        var random = new Random(1);
        return [.. Enumerable.Range(0, 300).Select(_ => PowerUpChoice.Choose(kinds, onMap, random)).Distinct().Order()];
    }
}
