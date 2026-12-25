using System;
using TankGame.Core;
using Xunit;

namespace TankGame.Tests;

public class RoundTests
{
    [Fact]
    public void IsWonOnlyByDestroyingTheLastEnemy()
    {
        var round = new Round(3);
        Assert.Equal(3, round.EnemiesLeft);
        Assert.Equal(RoundState.Playing, round.State);

        for (int left = 2; left >= 1; left--)
        {
            round.EnemyDestroyed();
            Assert.Equal(left, round.EnemiesLeft);
            Assert.Equal(RoundState.Playing, round.State);
        }

        round.EnemyDestroyed();
        Assert.Equal(0, round.EnemiesLeft);
        Assert.Equal(RoundState.Won, round.State);
    }

    [Fact]
    public void IsLostWhenThePlayerIsDestroyed()
    {
        var round = new Round(3);
        round.EnemyDestroyed();
        round.PlayerDestroyed();

        Assert.Equal(RoundState.Lost, round.State);
        Assert.Equal(2, round.EnemiesLeft);
    }

    [Fact]
    public void StaysWonWhenThePlayerIsDestroyedAfterTheLastEnemy()
    {
        var round = new Round(1);
        round.EnemyDestroyed();
        round.PlayerDestroyed();

        Assert.Equal(RoundState.Won, round.State);
    }

    [Fact]
    public void StaysLostButCountsEnemiesDestroyedAfterThePlayer()
    {
        var round = new Round(2);
        round.PlayerDestroyed();
        round.EnemyDestroyed();
        Assert.Equal(RoundState.Lost, round.State);
        Assert.Equal(1, round.EnemiesLeft);

        round.EnemyDestroyed();
        Assert.Equal(RoundState.Lost, round.State);
        Assert.Equal(0, round.EnemiesLeft);
    }

    [Fact]
    public void IsNeverWonWithoutEnemies()
    {
        var round = new Round(0);
        Assert.Equal(RoundState.Playing, round.State);

        round.EnemyDestroyed();
        Assert.Equal(RoundState.Playing, round.State);
        Assert.Equal(0, round.EnemiesLeft);

        round.PlayerDestroyed();
        Assert.Equal(RoundState.Lost, round.State);
    }

    [Fact]
    public void IgnoresMoreEnemiesDestroyedThanExisted()
    {
        var round = new Round(1);
        round.EnemyDestroyed();
        round.EnemyDestroyed();

        Assert.Equal(0, round.EnemiesLeft);
        Assert.Equal(RoundState.Won, round.State);
    }

    [Fact]
    public void RejectsANegativeEnemyCount()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Round(-1));
    }
}
