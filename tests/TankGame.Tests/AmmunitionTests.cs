using System;
using TankGame.Core;
using Xunit;

namespace TankGame.Tests;

public class AmmunitionTests
{
    private readonly Ammunition _ammunition = new([3, 10, 20]);

    [Fact]
    public void StartsWithTheGivenAmounts() => AssertLeft(3, 10, 20);

    [Fact]
    public void UsesOneShellOfOneType()
    {
        Assert.True(_ammunition.TryUse(1));
        AssertLeft(3, 9, 20);
    }

    [Fact]
    public void AnEmptyTypeStaysAtZero()
    {
        for (int shot = 0; shot < 3; shot++)
        {
            Assert.True(_ammunition.TryUse(0));
        }

        Assert.False(_ammunition.TryUse(0));
        AssertLeft(0, 10, 20);
    }

    [Fact]
    public void AddsToOneTypeWithoutALimit()
    {
        _ammunition.Add(2, 500);
        AssertLeft(3, 10, 520);
    }

    [Fact]
    public void AnEmptyTypeCanBeUsedAgainAfterAdding()
    {
        var ammunition = new Ammunition([0]);
        ammunition.Add(0, 1);

        Assert.True(ammunition.TryUse(0));
        Assert.False(ammunition.TryUse(0));
    }

    [Fact]
    public void AddingANegativeAmountIsAnError()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => _ammunition.Add(0, -1));
        AssertLeft(3, 10, 20);
    }

    private void AssertLeft(params int[] amounts)
    {
        for (int type = 0; type < amounts.Length; type++)
        {
            Assert.Equal(amounts[type], _ammunition.Left(type));
        }
    }
}
