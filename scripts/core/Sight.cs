using System;
using System.Numerics;

namespace TankGame.Core;

/// <summary>How far and how wide a tank sees. Distances are in meters, times in seconds.</summary>
public sealed record SightValues
{
    /// <summary>The tank always sees this far in all directions, or as far as the long range if that is less.</summary>
    public float ShortRange { get; init; } = 6f;

    /// <summary>How far the cone reaches after standing still long enough.</summary>
    public float LongRange { get; init; } = 16f;

    /// <summary>How long the cone takes to grow from the short to the long range. Zero is at once.</summary>
    public float ExtendSeconds { get; init; } = 3f;

    /// <summary>How long the cone takes to shrink from the long to the short range. Zero is at once.</summary>
    public float ShrinkSeconds { get; init; } = 1f;

    /// <summary>The full width of the cone. Zero leaves only the short range.</summary>
    public float ConeDegrees { get; init; } = 30f;

    /// <summary>A tank at or below this speed counts as standing still, in m/s.</summary>
    public float StillSpeed { get; init; } = 0.2f;

    /// <summary>These values for a tank that chases: it sees this many times as far as the long range, in all directions, also while it moves.</summary>
    /// <param name="factor">Less than 1 counts as 1, so that a chase never sees less than before.</param>
    public SightValues InChase(float factor)
    {
        float range = LongRange * Math.Max(1f, factor);
        return this with { ShortRange = range, LongRange = range };
    }
}

/// <summary>
/// Decides what is near enough for a tank to see: everything within the short range, and more along the
/// turret the longer the tank stands still. Walls are up to the caller. X and Y stand for the world's X and Z.
/// </summary>
public sealed class Sight(SightValues values)
{
    // Targets on the edge count as seen, although tick lengths and angles do not add up exactly.
    private const float Tolerance = 0.001f;

    // From 0 at the short range to 1 at the long range, so the reach stays valid when the values change.
    private float _extension;

    /// <summary>May change during a round. The reach follows at once.</summary>
    public SightValues Values { get; set; } = values;

    /// <summary>How far the cone reaches now.</summary>
    public float Reach => float.Lerp(AllAround, Values.LongRange, _extension);

    private float AllAround => Math.Min(Values.ShortRange, Values.LongRange);

    /// <summary>Call every tick with the speed the tank really has. Turning on the spot is not speed.</summary>
    public void Update(float speed, float delta)
    {
        bool isStill = Math.Abs(speed) <= Values.StillSpeed;
        float seconds = isStill ? Values.ExtendSeconds : Values.ShrinkSeconds;
        float change = seconds > 0f ? delta / seconds : 1f;
        _extension = Math.Clamp(_extension + (isStill ? change : -change), 0f, 1f);
    }

    /// <summary>Whether the target is near enough to see. A yaw of zero looks along negative Y, as in Godot.</summary>
    public bool IsWithin(Vector2 from, float turretYaw, Vector2 target)
    {
        Vector2 offset = target - from;
        float distance = offset.Length();
        if (distance <= AllAround + Tolerance)
        {
            return true;
        }

        if (distance > Reach + Tolerance || Values.ConeDegrees <= 0f)
        {
            return false;
        }

        (float sin, float cos) = MathF.SinCos(turretYaw);
        var forward = new Vector2(-sin, -cos);
        float across = forward.X * offset.Y - forward.Y * offset.X;
        float angle = MathF.Atan2(Math.Abs(across), Vector2.Dot(forward, offset));
        return angle <= float.DegreesToRadians(Values.ConeDegrees / 2f) + Tolerance;
    }
}
