using System;

namespace TankGame.Core;

/// <summary>
/// The arc of a shell under constant gravity, in meters and seconds. Results are exact for any length of time,
/// so the arc does not depend on the tick rate. Gravity is zero or positive and pulls down; upward speeds are positive.
/// </summary>
public static class ShellFlight
{
    /// <summary>How far gravity alone pulls the shell below a straight path in the given time.</summary>
    public static double Drop(double gravity, double seconds) => 0.5 * gravity * seconds * seconds;

    /// <summary>
    /// Time until a shell at this height above the ground lands. Zero if it is already below the ground,
    /// and infinite if it never comes down.
    /// </summary>
    public static double SecondsToGround(double height, double verticalSpeed, double gravity)
    {
        if (height < 0 || (height == 0 && verticalSpeed <= 0))
        {
            return 0;
        }

        double landingSpeed = Math.Sqrt(verticalSpeed * verticalSpeed + 2 * gravity * height);

        // Two forms of the same root. Each avoids subtracting nearly equal numbers, and both allow zero gravity.
        return verticalSpeed > 0
            ? (verticalSpeed + landingSpeed) / gravity
            : 2 * height / (landingSpeed - verticalSpeed);
    }

    /// <summary>
    /// Level distance from the muzzle to where the shell lands on open ground. A positive angle is above level.
    /// Infinite if it never comes down. Ignores the shell's lifetime, which can end the flight sooner.
    /// </summary>
    public static double Range(double height, double angleDegrees, double speed, double gravity)
    {
        double angle = double.DegreesToRadians(angleDegrees);
        return speed * Math.Cos(angle) * SecondsToGround(height, speed * Math.Sin(angle), gravity);
    }
}
