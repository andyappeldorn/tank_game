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
}
