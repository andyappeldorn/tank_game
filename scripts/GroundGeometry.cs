using Godot;
using TankGame.Core;

namespace TankGame;

/// <summary>Asks the ground with Godot's vectors, and turns the drawn parts of a tank to lie on it.</summary>
public static class GroundGeometry
{
    public static float HeightBelow(this Terrain ground, Vector3 point) => ground.HeightAt(point.X, point.Z);

    /// <summary>The direction that the ground faces at a point. Exactly up where it is level.</summary>
    public static Vector3 FacingAt(this Terrain ground, Vector3 point)
    {
        System.Numerics.Vector3 normal = ground.NormalAt(point.X, point.Z);
        return normal.X == 0f && normal.Z == 0f
            ? Vector3.Up
            : new Vector3(normal.X, normal.Y, normal.Z).Normalized();
    }

    /// <summary>Where a straight line first goes into the ground, or null.</summary>
    public static Vector3? StrikePoint(this Terrain ground, Vector3 from, Vector3 to) =>
        ground.Strike(ToNumerics(from), ToNumerics(to)) is { } share ? from.Lerp(to, share) : null;

    /// <summary>Whether a hill stands between two points above the ground.</summary>
    public static bool Hides(this Terrain ground, Vector3 from, Vector3 to) =>
        !ground.IsFlat && ground.Strike(ToNumerics(from), ToNumerics(to)) is not null;

    /// <summary>When a falling shell first meets the ground, or null if it does not within the time.</summary>
    public static double? SecondsToGround(
        this Terrain ground, Vector3 position, Vector3 velocity, double gravity, double mostSeconds) =>
        ground.SecondsToGround(ToNumerics(position), ToNumerics(velocity), gravity, mostSeconds);

    /// <summary>
    /// Something standing on a slope that faces up, with its front along the slope. Seen from above, the front
    /// points exactly where it did, so a tank drives where its hull points.
    /// </summary>
    public static Basis StandOn(Vector3 up, Vector3 levelForward)
    {
        Vector3 forward = levelForward with { Y = -(levelForward.X * up.X + levelForward.Z * up.Z) / up.Y };
        return Facing(up, forward.Normalized());
    }

    /// <summary>
    /// A turret standing on a slope that faces up, and the angle of its gun in it, for a barrel that points exactly
    /// in a direction in the world.
    /// </summary>
    public static (Basis Turret, float GunPitch) PointFrom(Vector3 up, Vector3 direction)
    {
        float rise = direction.Dot(up);
        return (Facing(up, (direction - up * rise).Normalized()), Mathf.Asin(Mathf.Clamp(rise, -1f, 1f)));
    }

    private static Basis Facing(Vector3 up, Vector3 forward) => new(forward.Cross(up), up, -forward);

    private static System.Numerics.Vector3 ToNumerics(Vector3 vector) => new(vector.X, vector.Y, vector.Z);
}
