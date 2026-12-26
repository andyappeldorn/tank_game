using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace TankGame.Core;

/// <summary>
/// The height of the ground, in meters, on a map centered on the origin. Flat ground is at height 0, and hills rise
/// from it as smooth, round waves. Nothing in here collides: everything that stands on or hits the ground asks for its height.
/// </summary>
public sealed class Terrain
{
    /// <summary>A search treats a stretch as straight once its curve moves the ground by less than this, in meters.</summary>
    private const double Tolerance = 1e-6;

    public static Terrain Flat { get; } = new([]);

    public bool IsFlat => _hills.Length == 0;

    private readonly Mound[] _hills;

    /// <summary>The hills must not overlap. Use <see cref="MapData.TerrainFor"/> for the ground of a map.</summary>
    /// <param name="hills">The middle, the radius and the height of each, in meters.</param>
    internal Terrain(IEnumerable<(float X, float Z, float Radius, float Height)> hills) =>
        _hills = [.. hills.Select(hill => new Mound(hill.X, hill.Z, hill.Radius, hill.Height))];

    public float HeightAt(float x, float z)
    {
        double height = 0;
        foreach (Mound hill in _hills)
        {
            height += hill.HeightAt(x, z);
        }

        return (float)height;
    }

    /// <summary>The direction straight out of the ground, of length 1.</summary>
    public Vector3 NormalAt(float x, float z)
    {
        foreach (Mound hill in _hills)
        {
            double dx = x - hill.X;
            double dz = z - hill.Z;
            double distance = Math.Sqrt(dx * dx + dz * dz);
            if (distance > 0 && distance < hill.Radius)
            {
                double fall = hill.Height / 2 * Math.PI / hill.Radius * Math.Sin(Math.PI * distance / hill.Radius);
                return Vector3.Normalize(new Vector3((float)(fall * dx / distance), 1f, (float)(fall * dz / distance)));
            }
        }

        return Vector3.UnitY;
    }

    /// <summary>
    /// The part of the way, from 0 to 1, at which a straight line first goes from above to below the ground.
    /// Null if it does not, and 0 if it starts below.
    /// </summary>
    public float? Strike(Vector3 from, Vector3 to)
    {
        // The ground is nowhere lower than 0, so a line that gets there has met it by then.
        double level = from.Y < 0 ? 0 : to.Y < 0 ? from.Y / ((double)from.Y - to.Y) : double.PositiveInfinity;
        Vector3 way = to - from;
        double? hill = FirstBelow(from, way, 0, Math.Min(level, 1));
        return hill is { } part ? (float)part : level <= 1 ? (float)level : null;
    }

    /// <summary>
    /// Whether a shell fired level gets as far as a target before it meets the ground, and is not below the target
    /// by then. A tank stands upright on a slope, so a shell can pass under its near side.
    /// </summary>
    /// <param name="target">The middle of the target. X and Y stand for the world's X and Z.</param>
    /// <param name="targetRadius">The shell only has to get to the near side of the target.</param>
    public bool LetsLevelShotPass(
        Vector3 muzzle, Vector2 target, float targetRadius, float speed, double gravity)
    {
        var way = new Vector2(target.X - muzzle.X, target.Y - muzzle.Z);
        float distance = way.Length() - targetRadius;
        if (distance <= 0f)
        {
            return true;
        }

        if (muzzle.Y - ShellFlight.Drop(gravity, way.Length() / speed) < HeightAt(target.X, target.Y))
        {
            return false;
        }

        Vector2 velocity = Vector2.Normalize(way) * speed;
        return SecondsToGround(muzzle, new Vector3(velocity.X, 0f, velocity.Y), gravity, distance / speed) is null;
    }

    /// <summary>
    /// When a falling shell first meets the ground, or null if it does not within the given time. Zero if it is
    /// already below the ground. Gravity is as in <see cref="ShellFlight.Drop"/>.
    /// </summary>
    public double? SecondsToGround(Vector3 position, Vector3 velocity, double gravity, double mostSeconds)
    {
        double level = ShellFlight.SecondsToGround(position.Y, velocity.Y, gravity);
        return FirstBelow(position, velocity, gravity, Math.Min(level, mostSeconds))
            ?? (level <= mostSeconds && double.IsFinite(level) ? level : null);
    }

    /// <summary>The first time up to the given one at which something in flight is below a hill, or null.</summary>
    private double? FirstBelow(Vector3 start, Vector3 speed, double gravity, double until)
    {
        double? first = null;
        foreach (Mound hill in _hills)
        {
            if (hill.TimesAbove(start, speed) is var (enter, leave) && Math.Max(enter, 0) <= Math.Min(leave, until))
            {
                enter = Math.Max(enter, 0);
                leave = Math.Min(leave, until);
                double levelSquared = (double)speed.X * speed.X + (double)speed.Z * speed.Z;
                if (double.IsFinite(leave)
                    && FirstNegative(Clearance, enter, leave, gravity + hill.MostCurve * levelSquared) is { } time)
                {
                    first = Math.Min(first ?? time, time);
                }
            }

            double Clearance(double time) =>
                start.Y + speed.Y * time - ShellFlight.Drop(gravity, time)
                    - hill.HeightAt(start.X + speed.X * time, start.Z + speed.Z * time);
        }

        return first;
    }

    /// <summary>
    /// The first point of a stretch at which a smooth function is below zero, or null. A function that bends by at most
    /// <paramref name="mostBend"/> (its second derivative) cannot dip further below its ends than that allows, so a stretch
    /// is only left out when it is certain that nothing in it is missed.
    /// </summary>
    private static double? FirstNegative(Func<double, double> function, double from, double to, double mostBend)
    {
        return Search(from, function(from), to, function(to));

        double? Search(double a, double atA, double b, double atB)
        {
            if (atA < 0)
            {
                return a;
            }

            double mostDip = mostBend * (b - a) * (b - a) / 8;
            if (Math.Min(atA, atB) >= mostDip)
            {
                return null;
            }

            double middle = (a + b) / 2;
            if (mostDip > Tolerance)
            {
                double atMiddle = function(middle);
                return Search(a, atA, middle, atMiddle) ?? Search(middle, atMiddle, b, atB);
            }

            if (atB >= 0)
            {
                return null; // touches the ground at most
            }

            while (middle > a && middle < b)
            {
                (a, b) = function(middle) < 0 ? (a, middle) : (middle, b);
                middle = (a + b) / 2;
            }

            return a;
        }
    }

    /// <summary>One hill: half a wave of a cosine, turned around its middle.</summary>
    private sealed record Mound(double X, double Z, double Radius, double Height)
    {
        /// <summary>The most that the slope changes per meter in any direction.</summary>
        public double MostCurve { get; } = Height / 2 * (Math.PI / Radius) * (Math.PI / Radius);

        public double HeightAt(double x, double z)
        {
            double distance = Math.Sqrt((x - X) * (x - X) + (z - Z) * (z - Z));
            return distance < Radius ? Height * (1 + Math.Cos(Math.PI * distance / Radius)) / 2 : 0;
        }

        /// <summary>When something that moves in a straight line, seen from above, is over the hill. Null if it never is.</summary>
        public (double Enter, double Leave)? TimesAbove(Vector3 start, Vector3 speed)
        {
            double x = start.X - X;
            double z = start.Z - Z;
            double a = (double)speed.X * speed.X + (double)speed.Z * speed.Z;
            double b = x * speed.X + z * speed.Z;
            double c = x * x + z * z - Radius * Radius;
            if (a == 0)
            {
                return c < 0 ? (0, double.PositiveInfinity) : null;
            }

            double root = b * b - a * c;
            return root > 0 ? ((-b - Math.Sqrt(root)) / a, (-b + Math.Sqrt(root)) / a) : null;
        }
    }
}
