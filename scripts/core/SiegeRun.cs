using System;
using System.Collections.Generic;

namespace TankGame.Core;

/// <summary>
/// One run of a siege, from the start until the goal is reached or no lives are left. A destroyed player goes on at
/// the last checkpoint, with the score, kills and mines from when it was reached. The clock is never set back.
/// </summary>
public sealed class SiegeRun
{
    /// <summary>The rules of this run.</summary>
    public SiegeValues Values { get; }

    private Dictionary<string, int> _killsByType = [];
    private (int Score, Dictionary<string, int> Kills, MineSupply Mines) _saved = (0, [], new MineSupply());

    /// <param name="values">Copied, so a change only counts for the next run.</param>
    public SiegeRun(SiegeValues values)
    {
        Values = values with { };
        Lives = Math.Max(1, Values.Lives);
    }

    /// <summary>The lives left, with the one in use. Goes down as soon as the player is destroyed.</summary>
    public int Lives { get; private set; }

    /// <summary>The section that began at the last checkpoint, counted from zero.</summary>
    public int Section { get; private set; }

    public double Seconds { get; private set; }

    /// <summary>With the points for the goal, once it is reached.</summary>
    public int Score { get; private set; }

    /// <summary>All kills that count, by the name of the type.</summary>
    public IReadOnlyDictionary<string, int> KillsByType => _killsByType;

    /// <summary>The state of this attempt. Won means that the goal is reached. After a loss, see <see cref="CanGoOn"/>.</summary>
    public RoundState State { get; private set; } = RoundState.Playing;

    /// <summary>Whether the player was destroyed and has another life.</summary>
    public bool CanGoOn => State == RoundState.Lost && Lives > 0;

    /// <summary>The player's mines. Another supply takes its place after a loss.</summary>
    public MineSupply Mines { get; private set; } = new();

    /// <summary>Whether test settings were in use at any time, so that the score does not count.</summary>
    public bool WasTested { get; set; }

    /// <summary>The points for the goal, the lives and the time. Zero until the goal is reached.</summary>
    public (int Goal, int Lives, int Time) Bonus { get; private set; }

    /// <summary>Runs only while the player is driving.</summary>
    public void Advance(double seconds)
    {
        if (State == RoundState.Playing)
        {
            Seconds += seconds;
        }
    }

    /// <param name="points">What the type is worth in the other modes.</param>
    public void EnemyDestroyed(string type, int points)
    {
        if (State != RoundState.Playing)
        {
            return;
        }

        Score += points * Values.KillFactor;
        _killsByType[type] = _killsByType.GetValueOrDefault(type) + 1;
    }

    /// <summary>Call with the section that the player is in. Returns whether this is a new checkpoint. Driving back changes nothing.</summary>
    public bool Reach(int section)
    {
        if (State != RoundState.Playing || section <= Section)
        {
            return false;
        }

        Section = section;
        _saved = (Score, new(_killsByType), Mines.Copy());
        return true;
    }

    /// <summary>Ends the run with a win, unless the player is already destroyed.</summary>
    public void ReachGoal()
    {
        if (State != RoundState.Playing)
        {
            return;
        }

        State = RoundState.Won;
        Bonus = (
            Values.GoalPoints,
            (Lives - 1) * Values.LifePoints,
            Math.Max(0, (int)(Values.ParSeconds - Seconds)) * Values.SecondPoints);
        Score += Bonus.Goal + Bonus.Lives + Bonus.Time;
    }

    /// <summary>Takes a life, unless the goal is already reached.</summary>
    public void PlayerDestroyed()
    {
        if (State == RoundState.Playing)
        {
            State = RoundState.Lost;
            Lives--;
        }
    }

    /// <summary>Starts another attempt at the last checkpoint.</summary>
    public void GoOn()
    {
        if (!CanGoOn)
        {
            throw new InvalidOperationException("The run is over or still being played.");
        }

        Score = _saved.Score;
        _killsByType = new(_saved.Kills);
        Mines = _saved.Mines.Copy();
        State = RoundState.Playing;
    }
}
