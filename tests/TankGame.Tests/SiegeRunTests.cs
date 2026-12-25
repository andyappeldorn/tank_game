using System;
using TankGame.Core;
using Xunit;

namespace TankGame.Tests;

public class SiegeRunTests
{
    private static readonly MineValues Mines = new();
    private readonly SiegeRun _run = new(new SiegeValues());

    private void Kill(string type, int points)
    {
        _run.EnemyDestroyed(type, points);
        _run.Mines.CountKill(Mines);
    }

    [Fact]
    public void GoesOnWithWhatItHadAtTheCheckpoint()
    {
        Kill("Scout", 20);
        Kill("Scout", 20);
        Assert.True(_run.Reach(1));
        Kill("Heavy", 70);
        Assert.True(_run.Mines.TryUse());
        _run.Advance(30d);
        _run.PlayerDestroyed();
        Assert.Equal((RoundState.Lost, 2, true, 110), (_run.State, _run.Lives, _run.CanGoOn, _run.Score));

        _run.GoOn();
        Assert.Equal((RoundState.Playing, 1, 40, 30d), (_run.State, _run.Section, _run.Score, _run.Seconds));
        Assert.Equal((1, 0), (_run.Mines.Held, _run.Mines.Kills));
        Assert.Equal(2, _run.KillsByType["Scout"]);
        Assert.False(_run.KillsByType.ContainsKey("Heavy"));
    }

    [Fact]
    public void EveryLossGoesBackToTheSameThings()
    {
        Kill("Scout", 20);
        Kill("Scout", 20);
        _run.Reach(1);
        for (int life = 0; life < 2; life++)
        {
            Assert.True(_run.Mines.TryUse());
            Kill("Heavy", 70);
            _run.PlayerDestroyed();
            _run.GoOn();
            Assert.Equal((40, 1, 1), (_run.Score, _run.Mines.Held, _run.KillsByType.Count));
        }
    }

    [Fact]
    public void WithoutACheckpointItStartsFromNothing()
    {
        Kill("Scout", 20);
        _run.PlayerDestroyed();
        _run.GoOn();
        Assert.Equal((0, 0, 0), (_run.Section, _run.Score, _run.Mines.Kills));
    }

    [Fact]
    public void TheLastLifeEndsTheRun()
    {
        for (int life = 0; life < 2; life++)
        {
            _run.PlayerDestroyed();
            _run.GoOn();
        }

        _run.EnemyDestroyed("Scout", 20);
        _run.PlayerDestroyed();
        Assert.Equal((0, false, 20), (_run.Lives, _run.CanGoOn, _run.Score));
        Assert.Throws<InvalidOperationException>(_run.GoOn);
    }

    [Fact]
    public void OnlyANewCheckpointCounts()
    {
        Assert.True(_run.Reach(2));
        Assert.False(_run.Reach(2));
        Assert.False(_run.Reach(1));
        Assert.Equal(2, _run.Section);
    }

    [Fact]
    public void TheGoalGivesPointsForLivesAndTime()
    {
        _run.EnemyDestroyed("Heavy", 70);
        _run.Advance(300.5d);
        _run.ReachGoal();
        Assert.Equal((500, 400, 358), _run.Bonus);
        Assert.Equal(1328, _run.Score);
    }

    [Fact]
    public void ASlowFinishLosesNoPoints()
    {
        _run.PlayerDestroyed();
        _run.GoOn();
        _run.Advance(9999d);
        _run.ReachGoal();
        Assert.Equal((500, 200, 0), _run.Bonus);
    }

    [Fact]
    public void TheFirstResultIsFinal()
    {
        _run.ReachGoal();
        int score = _run.Score;
        _run.PlayerDestroyed();
        _run.EnemyDestroyed("Scout", 20);
        _run.Advance(10d);
        Assert.Equal((RoundState.Won, 3, score, 0d), (_run.State, _run.Lives, _run.Score, _run.Seconds));

        var lost = new SiegeRun(new SiegeValues());
        lost.PlayerDestroyed();
        lost.ReachGoal();
        lost.PlayerDestroyed();
        Assert.False(lost.Reach(1));
        Assert.Equal((RoundState.Lost, 2, 0), (lost.State, lost.Lives, lost.Score));
    }

    [Fact]
    public void ChangedValuesOnlyCountForTheNextRun()
    {
        var values = new SiegeValues { GoalPoints = 100, LifePoints = 0, SecondPoints = 0 };
        var run = new SiegeRun(values);
        values.GoalPoints = 900;
        run.ReachGoal();
        Assert.Equal(100, run.Score);
    }
}
