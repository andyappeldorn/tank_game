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

    [Fact]
    public void StopsAtZero()
    {
        var health = new Health(2);
        health.Damage(5);

        Assert.Equal(0, health.Current);
        Assert.True(health.IsDestroyed);
    }
}
