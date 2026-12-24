using System;

namespace TankGame.Core;

/// <summary>Limits how often a gun can fire.</summary>
public sealed class ReloadTimer
{
    // Tick lengths do not add up exactly, so a tiny remainder counts as loaded.
    private const double Tolerance = 1e-6;

    private double _remaining;

    public bool IsReady => _remaining <= Tolerance;

    public void Advance(double seconds) => _remaining = Math.Max(0, _remaining - seconds);

    /// <summary>Fires if loaded, starting a reload of the given length. Returns whether it fired.</summary>
    public bool TryFire(double reloadSeconds)
    {
        if (!IsReady)
        {
            return false;
        }

        _remaining = reloadSeconds;
        return true;
    }
}
