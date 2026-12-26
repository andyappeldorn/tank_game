using System;

namespace TankGame.Core;

/// <summary>How far off shots can go. A record, so that a change from the normal values shows.</summary>
public sealed record SpreadValues
{
    /// <summary>Without this, shots go exactly where the gun points.</summary>
    public bool IsOn { get; set; }

    /// <summary>The largest error to either side of a tank that stands still, in degrees.</summary>
    public float StillDegrees { get; set; } = 0.5f;

    /// <summary>The largest error to either side at full speed. Below the one standing still, it counts as that one.</summary>
    public float MovingDegrees { get; set; } = 3f;

    /// <summary>How long the spread takes to narrow after a stop from full speed.</summary>
    public float SettleSeconds { get; set; } = 0.5f;
}

/// <summary>
/// The error of a tank's shots to the left or right. It widens at once with the movement of the tank and narrows
/// steadily afterward. The tank keeps one of these, and it follows the movement also while the spread is off.
/// </summary>
public sealed class ShotSpread
{
    /// <summary>How unsteady the tank is, from 0 standing still to 1 at full speed.</summary>
    public float Unrest { get; private set; }

    /// <summary>Random numbers for the shots of one tank, apart from those that decide what it does, which has the same seed.</summary>
    public static Random RandomFor(int seed) => new(seed ^ 0x5A17_3C29);

    /// <summary>Call every tick, after the tank has moved.</summary>
    /// <param name="speedShare">The real speed as a part of the normal full speed. Above 1 counts as 1.</param>
    /// <param name="turnShare">How fast the hull turns, as a part of the fastest it can. Counts like driving.</param>
    public void Update(float speedShare, float turnShare, SpreadValues values, float delta)
    {
        float now = Math.Clamp(MathF.Max(speedShare, turnShare), 0f, 1f);
        float settled = values.SettleSeconds > 0f ? Unrest - delta / values.SettleSeconds : 0f;
        Unrest = MathF.Max(now, settled);
    }

    /// <summary>The largest error to either side of a shot fired now, in degrees. Zero while the spread is off.</summary>
    public float Degrees(SpreadValues values) => values.IsOn
        ? values.StillDegrees + (MathF.Max(values.MovingDegrees, values.StillDegrees) - values.StillDegrees) * Unrest
        : 0f;

    /// <summary>
    /// The error of a shot fired now, in degrees. Every error within the spread is equally likely. Draws a random
    /// number only while the spread is on.
    /// </summary>
    public float ChooseError(SpreadValues values, Random random) =>
        values.IsOn ? Degrees(values) * (2f * random.NextSingle() - 1f) : 0f;
}
