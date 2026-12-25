using System;

namespace TankGame.Core;

public enum RoundState
{
    Playing,
    Won,
    Lost,
}

/// <summary>Decides who won. The first result is final, and a round with no enemies is never won.</summary>
public sealed class Round
{
    public Round(int enemies)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(enemies);
        EnemiesLeft = enemies;
    }

    public RoundState State { get; private set; } = RoundState.Playing;
    public int EnemiesLeft { get; private set; }

    /// <summary>Counted even after the player has lost, but the result stays. Ignored when no enemies are left.</summary>
    public void EnemyDestroyed()
    {
        if (EnemiesLeft == 0)
        {
            return;
        }

        EnemiesLeft--;
        if (EnemiesLeft == 0 && State == RoundState.Playing)
        {
            State = RoundState.Won;
        }
    }

    /// <summary>Ignored once the round is over.</summary>
    public void PlayerDestroyed()
    {
        if (State == RoundState.Playing)
        {
            State = RoundState.Lost;
        }
    }
}
