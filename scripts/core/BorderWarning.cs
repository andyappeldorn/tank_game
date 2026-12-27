using System;

namespace TankGame.Core;

/// <summary>
/// Decides when a tank on a red strip loses hit points. The time of the warning comes back off the strip only as fast
/// as it was used up, so that leaving for an instant does not help.
/// </summary>
public sealed class BorderWarning(double warningSeconds, double harmSeconds)
{
    // Tick lengths do not add up exactly.
    private const double Tolerance = 1e-6;

    // Null until the first time on a strip.
    private double? _left;

    /// <summary>How long until the next hit point is lost. Null off the strip.</summary>
    public double? SecondsLeft { get; private set; }

    /// <summary>Whether a hit point has been lost since the tank came onto the strip.</summary>
    public bool IsHarming { get; private set; }

    /// <summary>Call every tick. Returns whether a hit point is lost now.</summary>
    public bool Update(bool isOnStrip, double delta)
    {
        if (!isOnStrip)
        {
            _left = Math.Min(warningSeconds, (_left ?? warningSeconds) + delta);
            SecondsLeft = null;
            IsHarming = false;
            return false;
        }

        _left = (_left ?? warningSeconds) - delta;
        bool isHarmed = _left <= Tolerance;
        if (isHarmed)
        {
            _left = harmSeconds;
            IsHarming = true;
        }

        SecondsLeft = _left;
        return isHarmed;
    }
}
