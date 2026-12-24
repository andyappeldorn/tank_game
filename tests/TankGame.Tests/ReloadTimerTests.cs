using TankGame.Core;
using Xunit;

namespace TankGame.Tests;

public class ReloadTimerTests
{
    [Fact]
    public void FiresImmediatelyThenWaitsForReload()
    {
        var timer = new ReloadTimer();

        Assert.True(timer.TryFire(0.5));
        Assert.False(timer.TryFire(0.5));

        timer.Advance(0.25);
        Assert.False(timer.TryFire(0.5));

        timer.Advance(0.25);
        Assert.True(timer.TryFire(0.5));
    }

    [Fact]
    public void IdleTimeDoesNotBankExtraShots()
    {
        var timer = new ReloadTimer();
        timer.Advance(10);

        Assert.True(timer.TryFire(0.5));
        Assert.False(timer.TryFire(0.5));
    }

    [Fact]
    public void ReloadTakesTheExactNumberOfTicks()
    {
        var timer = new ReloadTimer();
        timer.TryFire(0.5);

        for (int tick = 1; tick <= 29; tick++)
        {
            timer.Advance(1.0 / 60);
        }

        Assert.False(timer.IsReady);
        timer.Advance(1.0 / 60);
        Assert.True(timer.IsReady);
    }
}
