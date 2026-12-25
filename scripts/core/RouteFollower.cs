using System;
using System.Collections.Generic;
using System.Numerics;

namespace TankGame.Core;

/// <summary>What a tank can do, and how it steers. Angles are in radians.</summary>
/// <param name="LookAhead">How far along the route to steer for. Shorter returns to the line sooner.</param>
/// <param name="DriveWithin">The tank turns in place until it faces the route within this angle, then picks up speed.</param>
public readonly record struct Handling(float Speed, float TurnRate, float LookAhead, float DriveWithin);

/// <summary>Throttle and turn as a driver gives them, -1 to 1 with positive turn to the left, and what they aim for.</summary>
/// <param name="Yaw">Where the route goes from here.</param>
/// <param name="Left">Distance to the next point.</param>
public readonly record struct DriveCommand(float Throttle, float Turn, float Yaw, float Left);

/// <summary>
/// Steers a tank along straight legs from point to point, turning at each one. X and Y stand for the
/// world's X and Z. A yaw of zero faces -Y and grows to the left, as in Godot.
/// </summary>
public sealed class RouteFollower(IReadOnlyList<Vector2> route, Handling handling)
{
    private const float Reached = 0.05f;

    private int _leg = 1;

    public bool HasArrived => _leg >= route.Count;

    /// <summary>The point the tank is driving to, counted along the route.</summary>
    public int Leg => _leg;

    /// <summary>
    /// The least time to reach the next point, counting both turning and driving. It keeps falling as
    /// long as the tank gets anywhere.
    /// </summary>
    public float SecondsToNextPoint { get; private set; }

    /// <param name="speedFactor">
    /// How much faster than its normal speed the tank drives now. The time to the next point leaves it out, so that
    /// it does not jump up when the tank slows down again.
    /// </param>
    public DriveCommand Steer(Vector2 position, float yaw, float delta, float speedFactor = 1f)
    {
        while (!HasArrived)
        {
            Vector2 leg = route[_leg] - route[_leg - 1];
            float length = leg.Length();
            Vector2 direction = length > 0f ? leg / length : Vector2.Zero;
            float left = length - Vector2.Dot(position - route[_leg - 1], direction);
            if (left <= Reached)
            {
                _leg++;
                continue;
            }

            // Steering for a point on the leg brings the tank back to it after a turn or a bump.
            Vector2 toTarget = route[_leg] + direction * (handling.LookAhead - left) - position;
            float wanted = MathF.Atan2(-toTarget.X, -toTarget.Y);
            float error = MathF.IEEERemainder(wanted - yaw, MathF.Tau);
            float turn = Math.Clamp(error / (handling.TurnRate * delta), -1f, 1f);
            float remaining = MathF.Abs(error - turn * handling.TurnRate * delta);
            float throttle = Math.Clamp(1f - remaining / handling.DriveWithin, 0f, 1f);

            SecondsToNextPoint = left / handling.Speed + MathF.Abs(error) / handling.TurnRate;
            return new DriveCommand(Math.Min(throttle, left / (handling.Speed * speedFactor * delta)), turn, wanted, left);
        }

        SecondsToNextPoint = 0f;
        return new DriveCommand(0f, 0f, yaw, 0f);
    }
}
