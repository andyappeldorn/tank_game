using System;

namespace TankGame.Core;

/// <summary>Hit points that only go down, stopping at zero.</summary>
public sealed class Health(int maximum)
{
    public int Maximum { get; } = maximum;
    public int Current { get; private set; } = maximum;

    public bool IsDamaged => Current < Maximum;
    public bool IsDestroyed => Current <= 0;

    public void Damage(int amount) => Current = Math.Max(0, Current - amount);
}
