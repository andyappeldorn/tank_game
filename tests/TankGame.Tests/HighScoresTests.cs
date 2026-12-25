using System.Linq;
using TankGame.Core;
using Xunit;

namespace TankGame.Tests;

public class HighScoresTests
{
    private static HighScore Run(int score, string tank = "Standard") => new(score, 1, tank, "2026-12-25");

    [Fact]
    public void KeepsTheBestFiveInOrder()
    {
        var scores = new HighScores([Run(30), Run(50), Run(10), Run(40), Run(20), Run(60)]);
        Assert.Equal([60, 50, 40, 30, 20], scores.All.Select(run => run.Score));
        Assert.Equal(2, scores.Add(Run(45)));
        Assert.Null(scores.Add(Run(5)));
        Assert.Equal([60, 50, 45, 40, 30], scores.All.Select(run => run.Score));
    }

    [Fact]
    public void TheOlderOfTwoEqualScoresStaysAhead()
    {
        var scores = new HighScores([Run(30, "Scout")]);
        Assert.Equal(1, scores.Add(Run(30, "Heavy")));
        Assert.Equal(["Scout", "Heavy"], scores.All.Select(run => run.Tank));
    }

    [Fact]
    public void ARunWithoutPointsIsNotListed()
    {
        var scores = new HighScores([]);
        Assert.Null(scores.Add(Run(0)));
        Assert.Empty(scores.All);
    }
}
