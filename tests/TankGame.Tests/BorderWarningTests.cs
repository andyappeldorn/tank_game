using TankGame.Core;
using Xunit;

namespace TankGame.Tests;

public class BorderWarningTests
{
    private const double Tick = 1d / 60d;
    private readonly BorderWarning _warning = new(3d, 2d);

    private int Stay(int ticks)
    {
        int lost = 0;
        for (int i = 0; i < ticks; i++)
        {
            lost += _warning.Update(true, Tick) ? 1 : 0;
        }

        return lost;
    }

    [Fact]
    public void WarnsFirstAndThenTakesAHitPointAgainAndAgain()
    {
        Assert.Equal(0, Stay(179));
        Assert.False(_warning.IsHarming);
        Assert.Equal(1, Stay(1));
        Assert.True(_warning.IsHarming);
        Assert.Equal(0, Stay(119));
        Assert.Equal(1, Stay(1));
        Assert.Equal(3, Stay(360));
    }

    private void Leave(int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            Assert.False(_warning.Update(false, Tick));
        }
    }

    [Fact]
    public void TheWarningComesBackAsSlowlyAsItWasUsedUp()
    {
        Assert.Equal(0, Stay(120));
        Leave(30);
        Assert.Null(_warning.SecondsLeft);
        Assert.Equal(0, Stay(89));
        Assert.Equal(1, Stay(1));
    }

    [Fact]
    public void LeavingAfterHarmGainsOnlyTheTimeAway()
    {
        Stay(200);
        Leave(1);
        Assert.False(_warning.IsHarming);
        Assert.Equal(0, Stay(100));
        Assert.Equal(1, Stay(1));
        Leave(9999);
        Assert.Equal(0, Stay(179));
        Assert.Equal(1, Stay(1));
    }
}
