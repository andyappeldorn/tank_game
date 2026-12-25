using System;
using TankGame.Core;
using Xunit;

namespace TankGame.Tests;

public class SurvivalRunTests
{
    private static readonly TankCondition Worn = new(2, [1, 0, 7], 2);

    private static SurvivalRun Start(SurvivalValues? values = null) => new(values ?? new SurvivalValues(), MapOrder.First);

    private static void Finish(SurvivalRun run)
    {
        while (run.State == RoundState.Playing)
        {
            run.EnemyDestroyed("Scout", 20);
        }
    }

    [Fact]
    public void StartsOnTheFirstMapAtLevelOne()
    {
        SurvivalRun run = Start();
        Assert.Equal((1, MapOrder.First, 3, 10, 0), (run.Level, run.MapPath, run.EnemiesAtOnce, run.KillsLeft, run.Score));
        Assert.Null(run.Condition);
    }

    [Fact]
    public void KillsAddPointsAndFinishTheMap()
    {
        SurvivalRun run = Start();
        for (int kill = 0; kill < 9; kill++)
        {
            run.EnemyDestroyed("Heavy", 70);
        }

        Assert.Equal((RoundState.Playing, 1), (run.State, run.KillsLeft));
        run.EnemyDestroyed("Scout", 20);
        Assert.Equal((RoundState.Won, 0, 650), (run.State, run.KillsLeft, run.Score));
        Assert.Equal(9, run.KillsByType["Heavy"]);
        Assert.Equal(1, run.KillsByType["Scout"]);
    }

    [Fact]
    public void TheLevelGoesUpWhenTheMapsStartOver()
    {
        SurvivalRun run = Start();
        foreach (string map in MapOrder.All)
        {
            Assert.Equal((map, 1), (run.MapPath, run.Level));
            Finish(run);
            run.StartNextMap(Worn);
        }

        Assert.Equal((MapOrder.First, 2, 4, 15), (run.MapPath, run.Level, run.EnemiesAtOnce, run.KillsLeft));
        Assert.Equal(600, run.Score);
        Assert.Equal(30, run.KillsByType["Scout"]);
    }

    [Theory]
    [InlineData(6, 8, 35)]
    [InlineData(9, 8, 50)]
    public void EnemiesAtOnceHaveALimitButKillsDoNot(int level, int enemies, int kills)
    {
        SurvivalRun run = Start(new SurvivalValues { FirstLevel = level });
        Assert.Equal((enemies, kills), (run.EnemiesAtOnce, run.KillsToFinish));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheConditionCarriesOverOnlyWhenChosen(bool keeps)
    {
        SurvivalRun run = Start(new SurvivalValues { KeepsCondition = keeps });
        Finish(run);
        run.StartNextMap(Worn);
        Assert.Equal(keeps ? Worn : null, run.Condition);
    }

    [Fact]
    public void MinesStayForTheWholeRun()
    {
        SurvivalRun run = Start();
        run.Mines.CountKill(new MineValues { KillsPerMine = 1 });
        run.Mines.CountKill(new MineValues());
        Finish(run);
        run.StartNextMap(Worn);
        Assert.Equal((1, 1), (run.Mines.Held, run.Mines.Kills));
    }

    [Fact]
    public void TheFirstResultIsFinal()
    {
        SurvivalRun lost = Start();
        lost.PlayerDestroyed();
        lost.EnemyDestroyed("Scout", 20);
        Assert.Equal((RoundState.Lost, 0), (lost.State, lost.Score));
        Assert.Throws<InvalidOperationException>(() => lost.StartNextMap(Worn));

        SurvivalRun won = Start();
        Finish(won);
        won.PlayerDestroyed();
        won.EnemyDestroyed("Scout", 20);
        Assert.Equal((RoundState.Won, 200), (won.State, won.Score));
    }

    [Fact]
    public void ChangedValuesDoNotTouchARunningRun()
    {
        var values = new SurvivalValues();
        SurvivalRun run = Start(values);
        values.Kills = 1;
        Assert.Equal(10, run.KillsToFinish);
    }
}
