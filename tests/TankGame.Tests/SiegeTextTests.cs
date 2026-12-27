using TankGame.Core;
using Xunit;

namespace TankGame.Tests;

public class SiegeTextTests
{
    [Fact]
    public void SectionsAreCountedFromOne()
    {
        var run = new SiegeRun(new SiegeValues());
        Assert.Equal(1, SiegeText.Reached(run, 5));
        run.Reach(2);
        run.PlayerDestroyed();
        Assert.Equal(3, SiegeText.Reached(run, 5));
    }

    [Fact]
    public void TheGoalIsBeyondTheLastSection()
    {
        var run = new SiegeRun(new SiegeValues());
        run.Reach(4);
        Assert.Equal(5, SiegeText.Reached(run, 5));
        run.ReachGoal();
        Assert.Equal(6, SiegeText.Reached(run, 5));
    }

    [Theory]
    [InlineData(1, "Section 1")]
    [InlineData(5, "Section 5")]
    [InlineData(6, "Goal")]
    public void DescribesWhatWasReached(int reached, string text) => Assert.Equal(text, SiegeText.Describe(reached, 5));

    [Theory]
    [InlineData(0, "0:00")]
    [InlineData(59.99, "0:59")]
    [InlineData(60, "1:00")]
    [InlineData(605.5, "10:05")]
    [InlineData(3661, "61:01")]
    public void TimeIsInMinutesAndSeconds(double seconds, string text) => Assert.Equal(text, SiegeText.Time(seconds));

    [Theory]
    [InlineData(0f, "0 m")]
    [InlineData(0.1f, "1 m")]
    [InlineData(640f, "640 m")]
    public void DistanceIsInFullMeters(float meters, string text) => Assert.Equal(text, SiegeText.Distance(meters));
}
