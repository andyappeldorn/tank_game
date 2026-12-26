using System;
using System.Numerics;

namespace TankGame.Core;

/// <summary>
/// A shot from a gun that can be raised and lowered, over ground with hills. Angles are in radians above level, and
/// distances are level ones from the pivot, in meters.
/// </summary>
/// <param name="Pivot">Where the line of the barrel passes the middle of the turret.</param>
/// <param name="Barrel">How far the tip of the barrel is from the pivot. The shell falls from there on.</param>
/// <param name="Gravity">As in <see cref="ShellFlight.Drop"/>.</param>
public readonly record struct GunShot(Vector3 Pivot, float Barrel, float Speed, double Gravity)
{
    /// <summary>The angle that sends the shell through a point, or the nearest one that the gun can take.</summary>
    public float PitchTo(Vector3 point, float lowest, float highest)
    {
        float distance = Vector2.Distance(new(Pivot.X, Pivot.Z), new(point.X, point.Z));
        if (distance <= 0f)
        {
            return 0f;
        }

        // The time to the point hardly depends on the angle, so a few rounds give it exactly.
        float pitch = 0f;
        for (int i = 0; i < 4; i++)
        {
            double rise = point.Y - Pivot.Y + ShellFlight.Drop(Gravity, SecondsTo(distance, pitch));
            pitch = Math.Clamp((float)Math.Atan2(rise, distance), lowest, highest);
        }

        return pitch;
    }

    /// <summary>The height of the shell above level ground when it is this far away.</summary>
    public float HeightAt(float distance, float pitch) =>
        Pivot.Y + distance * MathF.Tan(pitch) - (float)ShellFlight.Drop(Gravity, SecondsTo(distance, pitch));

    /// <summary>
    /// Whether the shell gets as far as a target before it meets the ground, and is neither below nor above it by then.
    /// A tank stands upright on a slope, so a shell can pass under its near side.
    /// </summary>
    /// <param name="target">The middle of the target. X and Y stand for the world's X and Z.</param>
    /// <param name="radius">The shell only has to get to the near side of the target.</param>
    /// <param name="height">How high the target is.</param>
    public bool Reaches(Terrain ground, Vector2 target, float radius, float height, float pitch)
    {
        var way = new Vector2(target.X - Pivot.X, target.Y - Pivot.Z);
        float distance = way.Length();
        float level = MathF.Cos(pitch);
        float flight = distance - radius - Barrel * level;
        if (flight <= 0f)
        {
            return true;
        }

        float over = HeightAt(distance, pitch) - ground.HeightAt(target.X, target.Y);
        if (over < 0f || over > height)
        {
            return false;
        }

        Vector2 ahead = way / distance * level;
        var direction = new Vector3(ahead.X, MathF.Sin(pitch), ahead.Y);
        Vector3 muzzle = Pivot + direction * Barrel;
        return ground.Strike(Pivot, muzzle) is null
            && ground.SecondsToGround(muzzle, direction * Speed, Gravity, flight / (level * Speed)) is null;
    }

    private double SecondsTo(float distance, float pitch) => Math.Max(distance / Math.Cos(pitch) - Barrel, 0) / Speed;
}
