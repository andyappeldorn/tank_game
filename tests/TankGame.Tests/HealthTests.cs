using TankGame.Core;
using Xunit;

namespace TankGame.Tests;

public class HealthTests
{
    [Fact]
    public void IsDestroyedOnlyByTheLastHit()
    {
        var health = new Health(5);
        Assert.False(health.IsDamaged);

        for (int hit = 1; hit <= 4; hit++)
        {
            health.Damage(1);
            Assert.True(health.IsDamaged);
            Assert.False(health.IsDestroyed);
        }

        health.Damage(1);
        Assert.True(health.IsDestroyed);
    }

    [Theory]
    [InlineData(2, 2, 1, 1)]
    [InlineData(3, 3, 2, 1)]
    [InlineData(4, 4, 2, 1)]
    [InlineData(5, 5, 3, 2)]
    [InlineData(7, 7, 4, 2)]
    public void StrongerShellsNeedFewerHits(int hitPoints, int light, int standard, int heavy)
    {
        Assert.Equal(light, HitsNeeded(hitPoints, 1));
        Assert.Equal(standard, HitsNeeded(hitPoints, 2));
        Assert.Equal(heavy, HitsNeeded(hitPoints, 4));
    }

    private static int HitsNeeded(int hitPoints, int damage)
    {
        var health = new Health(hitPoints);
        int hits = 0;
        while (!health.IsDestroyed)
        {
            health.Damage(damage);
            hits++;
        }

        return hits;
    }

    [Theory]
    [InlineData(5, 3, 2, 4)]
    [InlineData(5, 1, 2, 5)]
    [InlineData(3, 2, 9, 3)]
    public void RepairStopsAtTheMaximum(int maximum, int damage, int repair, int expected)
    {
        var health = new Health(maximum);
        health.Damage(damage);

        Assert.True(health.Repair(repair));
        Assert.Equal(expected, health.Current);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    public void RepairNeedsDamageButNotAWreck(int damage)
    {
        var health = new Health(5);
        health.Damage(damage);

        Assert.False(health.Repair(2));
        Assert.Equal(5 - damage, health.Current);
    }

    [Fact]
    public void StopsAtZero()
    {
        var health = new Health(2);
        health.Damage(5);

        Assert.Equal(0, health.Current);
        Assert.True(health.IsDestroyed);
    }

    [Theory]
    [InlineData(5, 3, 3)]
    [InlineData(5, 5, 5)]
    [InlineData(5, 9, 5)]
    [InlineData(5, 0, 1)]
    [InlineData(1, -2, 1)]
    public void CanStartDamagedButNeverDestroyed(int maximum, int left, int expected)
    {
        var health = new Health(maximum, left);

        Assert.Equal((maximum, expected), (health.Maximum, health.Current));
        Assert.False(health.IsDestroyed);
        Assert.Equal(expected < maximum, health.IsDamaged);
    }
}
