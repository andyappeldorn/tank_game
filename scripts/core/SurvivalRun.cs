using System;
using System.Collections.Generic;

namespace TankGame.Core;

/// <summary>What the player's tank had left at the end of a map.</summary>
/// <param name="Shells">The amount left of each type.</param>
public sealed record TankCondition(int HitPoints, IReadOnlyList<int> Shells, int LoadedShell);

/// <summary>
/// One run of survival, from the first map until the player is destroyed. The level goes up when the maps start over.
/// </summary>
public sealed class SurvivalRun
{
    /// <summary>The most enemies at once, however high the level is.</summary>
    public const int MostEnemies = 8;

    private readonly SurvivalValues _values;
    private readonly Dictionary<string, int> _killsByType = [];

    /// <param name="values">Copied, so a change only counts for the next run.</param>
    public SurvivalRun(SurvivalValues values, string firstMap)
    {
        _values = values with { };
        Level = _values.FirstLevel;
        MapPath = firstMap;
    }

    public int Level { get; private set; }
    public string MapPath { get; private set; }
    public int Score { get; private set; }

    /// <summary>Kills on this map.</summary>
    public int Kills { get; private set; }

    /// <summary>All kills of the run, by the name of the type.</summary>
    public IReadOnlyDictionary<string, int> KillsByType => _killsByType;

    public int KillsToFinish => Math.Max(1, _values.Kills + (Level - 1) * _values.MoreKills);
    public int KillsLeft => KillsToFinish - Kills;
    public int EnemiesAtOnce => Math.Clamp(_values.Enemies + Level - 1, 1, MostEnemies);

    /// <summary>The state of this map. Won means that it is finished and the next one can start.</summary>
    public RoundState State { get; private set; } = RoundState.Playing;

    /// <summary>The player's mines, which stay for the whole run.</summary>
    public MineSupply Mines { get; } = new();

    /// <summary>What the tank starts this map with. Null means full.</summary>
    public TankCondition? Condition { get; private set; }

    /// <summary>Whether test settings were in use at any time, so that the score does not count.</summary>
    public bool WasTested { get; set; }

    /// <summary>Ignored once the map is finished or the player is destroyed.</summary>
    public void EnemyDestroyed(string type, int points)
    {
        if (State != RoundState.Playing)
        {
            return;
        }

        Score += points;
        Kills++;
        _killsByType[type] = _killsByType.GetValueOrDefault(type) + 1;
        if (KillsLeft == 0)
        {
            State = RoundState.Won;
        }
    }

    /// <summary>Ends the run, unless the map is already finished.</summary>
    public void PlayerDestroyed()
    {
        if (State == RoundState.Playing)
        {
            State = RoundState.Lost;
        }
    }

    /// <summary>Goes on to the next map after this one is finished.</summary>
    /// <param name="condition">What the tank has left. Only used when the values say so.</param>
    public void StartNextMap(TankCondition condition)
    {
        if (State != RoundState.Won)
        {
            throw new InvalidOperationException("The map is not finished.");
        }

        if (MapOrder.IsLast(MapPath))
        {
            Level++;
        }

        MapPath = MapOrder.Next(MapPath);
        Condition = _values.KeepsCondition ? condition : null;
        Kills = 0;
        State = RoundState.Playing;
    }
}
