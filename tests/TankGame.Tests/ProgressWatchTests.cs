using TankGame.Core;
using Xunit;

namespace TankGame.Tests;

public class ProgressWatchTests
{
    [Fact]
    public void IsStuckOnlyAfterThePatienceRunsOut()
    {
        var watch = new ProgressWatch(1f);
        Assert.False(watch.IsStuck(1, 3f, 0.25f));
        Assert.False(watch.IsStuck(1, 3f, 0.25f));
        Assert.False(watch.IsStuck(1, 3f, 0.25f));
        Assert.False(watch.IsStuck(1, 3f, 0.25f));
        Assert.True(watch.IsStuck(1, 3f, 0.25f));
    }

    [Fact]
    public void ProgressAndANewLegStartTheWaitAgain()
    {
        var watch = new ProgressWatch(1f);
        watch.IsStuck(1, 3f, 0.25f);
        Assert.False(watch.IsStuck(1, 3f, 0.75f));
        Assert.False(watch.IsStuck(1, 2.5f, 0.75f));
        Assert.False(watch.IsStuck(1, 2.5f, 0.75f));
        Assert.False(watch.IsStuck(2, 9f, 0.75f));
        Assert.False(watch.IsStuck(2, 9f, 0.75f));
        Assert.True(watch.IsStuck(2, 9f, 0.75f));
    }

    [Fact]
    public void MovingBackAndForthOrCreepingIsNotProgress()
    {
        var watch = new ProgressWatch(1f);
        watch.IsStuck(1, 3f, 0.25f);
        Assert.False(watch.IsStuck(1, 3.5f, 0.4f));
        Assert.False(watch.IsStuck(1, 2.99f, 0.4f));
        Assert.True(watch.IsStuck(1, 2.98f, 0.4f));
    }
}
