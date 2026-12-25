using System;
using System.Collections.Generic;
using System.Linq;

namespace TankGame.Core;

/// <summary>
/// The power-ups that work on one tank now. Each kind has its own time, and taking it again starts that anew.
/// Values count from the moment a power-up is taken, so later changes to them do not touch it.
/// </summary>
public sealed class ActivePowerUps
{
    // Tick lengths do not add up exactly, so a tiny remainder counts as over.
    private const double Tolerance = 1e-6;

    /// <param name="Strength">A percentage, or the hits left for a shield.</param>
    private readonly record struct Effect(double Left, double Duration, int Strength);

    private readonly SortedDictionary<PowerUpKind, Effect> _effects = [];

    /// <summary>The kinds that are active, always in the same order.</summary>
    public IReadOnlyList<PowerUpKind> Kinds => [.. _effects.Keys];

    /// <summary>How many hits the shield still blocks. Zero without one.</summary>
    public int ShieldHitsLeft => StrengthOf(PowerUpKind.Shield, 0);

    public float SpeedFactor => StrengthOf(PowerUpKind.Speed, 100) / 100f;
    public float FireRateFactor => StrengthOf(PowerUpKind.FireRate, 100) / 100f;

    public bool IsActive(PowerUpKind kind) => _effects.ContainsKey(kind);

    public double SecondsLeft(PowerUpKind kind) => _effects.GetValueOrDefault(kind).Left;

    /// <summary>How much of its time is left, from 1 when it is taken to 0.</summary>
    public float ShareLeft(PowerUpKind kind) =>
        _effects.TryGetValue(kind, out Effect effect) ? (float)(effect.Left / effect.Duration) : 0f;

    /// <summary>The damage of a shell fired now, rounded up to whole hit points.</summary>
    public int Strengthen(int damage) => (damage * StrengthOf(PowerUpKind.Power, 100) + 99) / 100;

    /// <summary>Starts a power-up that lasts. Repair works at once and does not belong here.</summary>
    public void Take(PowerUpKind kind, PowerUpValues values)
    {
        int strength = kind switch
        {
            PowerUpKind.Speed => values.SpeedPercent,
            PowerUpKind.Shield => values.ShieldHits,
            PowerUpKind.Power => values.PowerPercent,
            PowerUpKind.FireRate => values.FireRatePercent,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Does not last."),
        };
        _effects[kind] = new Effect(values.DurationSeconds, values.DurationSeconds, strength);
    }

    /// <summary>Lets time pass. Returns whether any power-up ended.</summary>
    public bool Advance(double seconds)
    {
        bool ended = false;
        foreach ((PowerUpKind kind, Effect effect) in _effects.ToArray())
        {
            double left = effect.Left - seconds;
            if (left <= Tolerance)
            {
                _effects.Remove(kind);
                ended = true;
            }
            else
            {
                _effects[kind] = effect with { Left = left };
            }
        }

        return ended;
    }

    /// <summary>Uses up one hit of the shield, whatever the damage. Returns false without a shield.</summary>
    public bool TryBlock()
    {
        if (!_effects.TryGetValue(PowerUpKind.Shield, out Effect shield))
        {
            return false;
        }

        if (shield.Strength <= 1)
        {
            _effects.Remove(PowerUpKind.Shield);
        }
        else
        {
            _effects[PowerUpKind.Shield] = shield with { Strength = shield.Strength - 1 };
        }

        return true;
    }

    public void Clear() => _effects.Clear();

    private int StrengthOf(PowerUpKind kind, int normal) =>
        _effects.TryGetValue(kind, out Effect effect) ? effect.Strength : normal;
}
