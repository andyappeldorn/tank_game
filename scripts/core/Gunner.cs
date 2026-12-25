using System;

namespace TankGame.Core;

/// <summary>
/// Decides when an enemy fires and how far off it aims. The error stays the same until the next shot,
/// so the turret is steady while it aims.
/// </summary>
/// <param name="range">The farthest the enemy fires, in meters.</param>
/// <param name="mostError">The largest aim error either way, in radians.</param>
public sealed class Gunner(float range, float mostError, Random random)
{
    /// <summary>How near the turret must be to its chosen direction, in radians.</summary>
    public const float AimTolerance = MathF.PI / 180f;

    /// <summary>How long a finished aim may be blocked before the enemy aims a little differently.</summary>
    public const float BlockedSeconds = 0.5f;

    // Tick lengths do not add up exactly.
    private const float Tolerance = 0.0001f;

    private float _blocked;

    /// <summary>
    /// How far away a shot fired now would land, in meters. The enemy does not fire at a player beyond that, even
    /// within its range.
    /// </summary>
    public float Reach { get; set; } = float.PositiveInfinity;

    /// <summary>How far beside the player to aim, in radians.</summary>
    public float AimError { get; private set; }

    /// <summary>Call when a chase starts and after every shot.</summary>
    public void ChooseError()
    {
        AimError = mostError * (2f * random.NextSingle() - 1f);
        _blocked = 0f;
    }

    /// <summary>Call every tick. Returns whether to fire if the gun is loaded.</summary>
    /// <param name="seesPlayer">Whether the player is in sight this tick.</param>
    /// <param name="distance">How far away the player is, in meters.</param>
    /// <param name="offAim">The angle between the turret and its chosen direction, in radians, either way.</param>
    /// <param name="isClear">Whether a shot along the turret would reach as far as the player.</param>
    public bool Update(EnemyState state, bool seesPlayer, float distance, float offAim, bool isClear, bool holdFire, float delta)
    {
        bool isAimed = state == EnemyState.Chase && seesPlayer && distance <= MathF.Min(range, Reach)
            && MathF.Abs(offAim) <= AimTolerance;
        if (!isAimed || isClear)
        {
            _blocked = 0f;
            return isAimed && !holdFire;
        }

        // The error may point at the corner that the player stands behind. Without a shot it would never change.
        _blocked += delta;
        if (_blocked >= BlockedSeconds - Tolerance)
        {
            ChooseError();
        }

        return false;
    }
}
