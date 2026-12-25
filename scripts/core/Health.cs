using System;

namespace TankGame.Core;

/// <summary>Hit points between zero and the maximum.</summary>
public sealed class Health(int maximum)
{
    public int Maximum { get; } = maximum;
    public int Current { get; private set; } = maximum;

    /// <summary>Starts with less than the maximum, but always with at least one.</summary>
    public Health(int maximum, int left)
        : this(maximum) => Current = Math.Clamp(left, 1, maximum);

    public bool IsDamaged => Current < Maximum;
    public bool IsDestroyed => Current <= 0;

    public void Damage(int amount) => Current = Math.Max(0, Current - amount);

    /// <summary>Gives back hit points, up to the maximum. Returns false, changing nothing, when none are missing or all are gone.</summary>
    public bool Repair(int amount)
    {
        if (!IsDamaged || IsDestroyed)
        {
            return false;
        }

        Current = Math.Min(Maximum, Current + amount);
        return true;
    }
}
