using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TankGame.Core;
using Xunit;

namespace TankGame.Tests;

public class TerrainTests
{
    private const float Radius = 14f;
    private const float Height = 3f;

    /// <summary>One hill in the middle of the world.</summary>
    private static readonly Terrain Hill = new([(0f, 0f, Radius, Height)]);

    private static readonly Terrain Two = new([(-20f, 3f, 14f, 3f), (15f, -4f, 9f, 2f)]);

    [Fact]
    public void RisesSmoothlyFromFlatGround()
    {
        Assert.Equal(Height, Hill.HeightAt(0f, 0f), 1e-6f);
        Assert.Equal(Height / 2f, Hill.HeightAt(Radius / 2f, 0f), 1e-5f);
        Assert.Equal(Hill.HeightAt(5f, 0f), Hill.HeightAt(3f, -4f), 1e-5f);
        Assert.Equal(0f, Hill.HeightAt(0f, Radius));
        Assert.Equal(0f, Hill.HeightAt(100f, 0f));
        Assert.InRange(Hill.HeightAt(Radius - 0.1f, 0f), 0f, 0.001f);
        Assert.False(Hill.IsFlat);
    }

    [Theory]
    [InlineData(-20f, -14.5f, true)] // in front of the hill
    [InlineData(-20f, -12f, true)] // at its foot, where it is low
    [InlineData(-20f, -7f, false)] // half way up
    [InlineData(-20f, 0f, false)] // on top
    [InlineData(-20f, 18f, false)] // behind it
    [InlineData(-16f, -16.5f, true)] // the target reaches over the gun
    public void LetsALevelShotPassOnlyToALowTarget(float gun, float target, bool passes)
    {
        Assert.Equal(passes, Hill.LetsLevelShotPass(new(gun, 0.77f, 0f), new(target, 0f), 0.8f, 22f, 4));
        Assert.Equal(passes, Hill.LetsLevelShotPass(new(0f, 0.77f, gun), new(0f, target), 0.8f, 22f, 4));
        Assert.True(Terrain.Flat.LetsLevelShotPass(new(gun, 0.77f, 0f), new(gun + 8f, 0f), 0.8f, 22f, 4));
    }

    [Fact]
    public void AShotDoesNotPassWhenItIsLowerThanTheTargetStands()
    {
        // A target above the shell at the end of the way, although the slope in front of it is still lower.
        float x = Enumerable.Range(0, 200).Select(step => -15f + step * 0.05f).First(x => Hill.HeightAt(x, 0f) > 0.75f);
        var muzzle = new Vector3(x - 4f, 0.77f, 0f);
        Assert.False(Hill.LetsLevelShotPass(muzzle, new(x, 0f), 0.8f, 22f, 4));
        Assert.Null(Hill.SecondsToGround(muzzle, new(22f, 0f, 0f), 4, 3.2 / 22));
    }

    [Fact]
    public void TheDropOfTheShellCountsOnASlope()
    {
        // Without gravity the shell gets farther up the slope.
        float Farthest(double gravity) =>
            Enumerable.Range(0, 200).Select(step => -15f + step * 0.05f)
                .TakeWhile(x => Hill.LetsLevelShotPass(new(-20f, 0.77f, 0f), new(x, 0f), 0.8f, 22f, gravity)).Last();
        Assert.InRange(Farthest(0) - Farthest(4), 0.2f, 1.5f);
    }

    [Fact]
    public void FlatGroundIsLevelEverywhere()
    {
        Assert.True(Terrain.Flat.IsFlat);
        Assert.Equal(0f, Terrain.Flat.HeightAt(3f, 4f));
        Assert.Equal(Vector3.UnitY, Terrain.Flat.NormalAt(3f, 4f));
        Assert.Equal(0.25f, Terrain.Flat.Strike(new(0f, 1f, 0f), new(8f, -3f, 0f)));
        Assert.Null(Terrain.Flat.Strike(new(0f, 1f, 0f), new(8f, 1f, 0f)));
        Assert.Equal(
            ShellFlight.SecondsToGround(0.8, 2, 4),
            Terrain.Flat.SecondsToGround(new(0f, 0.8f, 0f), new(20f, 2f, 0f), 4, 10)!.Value, 1e-6);
    }

    [Fact]
    public void NormalFollowsTheSlope()
    {
        const float step = 0.01f;
        for (float x = -16f; x <= 16f; x += 0.7f)
        {
            for (float z = -16f; z <= 16f; z += 0.7f)
            {
                float slopeX = (Hill.HeightAt(x + step, z) - Hill.HeightAt(x - step, z)) / (2f * step);
                float slopeZ = (Hill.HeightAt(x, z + step) - Hill.HeightAt(x, z - step)) / (2f * step);
                Vector3 expected = Vector3.Normalize(new(-slopeX, 1f, -slopeZ));
                Assert.InRange(Vector3.Distance(expected, Hill.NormalAt(x, z)), 0f, 0.002f);
            }
        }

        double steepest = double.RadiansToDegrees(Math.Acos(Hill.NormalAt(Radius / 2f, 0f).Y));
        Assert.Equal(18.6, steepest, 0.05);
    }

    [Fact]
    public void LineStrikesTheNearSideOfAHill()
    {
        var from = new Vector3(-30f, 1.5f, 0f);
        var to = new Vector3(30f, 1.5f, 0f);

        Assert.Equal(-Radius / 2f, Vector3.Lerp(from, to, Hill.Strike(from, to)!.Value).X, 1e-3f);
    }

    [Fact]
    public void LineThatStartsBelowStrikesAtOnce()
    {
        Assert.Equal(0f, Hill.Strike(new(0f, 2f, 0f), new(30f, 5f, 0f)));
        Assert.Equal(0f, Hill.Strike(new(40f, -0.1f, 0f), new(40f, 5f, 0f)));
    }

    [Theory]
    [InlineData(3.001f, false)]
    [InlineData(2.9999f, true)]
    public void LineGrazesTheTopOrStrikesIt(float height, bool strikes)
    {
        // Long lines, and the top not in the middle, so that no even division falls on it.
        Assert.Equal(strikes, Hill.Strike(new(-137.3f, height, 0f), new(911.9f, height, 0f)) is not null);
        Assert.Equal(strikes, Hill.Strike(new(0f, height, 3000.7f), new(0f, height, -41.3f)) is not null);
        Assert.Equal(strikes, Hill.SecondsToGround(new(-137.3f, height, 0f), new(5000f, 0f, 0f), 0, 10) is not null);
    }

    [Fact]
    public void LineOverAHillMeetsTheGroundBehindIt()
    {
        var from = new Vector3(-20f, 5f, 0f);
        var to = new Vector3(60f, -1f, 0f);
        Assert.Equal(5f / 6f, Hill.Strike(from, to)!.Value, 1e-5f);
    }

    [Fact]
    public void MeetsTheFirstOfTwoHills()
    {
        Assert.InRange(Along(-60f, 60f), -34f, -20f);
        Assert.InRange(Along(60f, -60f), 15f, 24f);

        static float Along(float from, float to)
        {
            var a = new Vector3(from, 1f, 0f);
            var b = new Vector3(to, 1f, 0f);
            return Vector3.Lerp(a, b, Two.Strike(a, b)!.Value).X;
        }
    }

    [Fact]
    public void ShellFallingOnTheTopLandsThere() =>
        Assert.Equal(1.0, Hill.SecondsToGround(new(0f, 5f, 0f), Vector3.Zero, 4, 10)!.Value, 1e-5);

    [Fact]
    public void ShellThatDoesNotComeDownInTimeHasNoLanding()
    {
        Assert.Null(Hill.SecondsToGround(new(0f, 5f, 0f), Vector3.Zero, 4, 0.99));
        Assert.Null(Hill.SecondsToGround(new(0f, 5f, 0f), Vector3.UnitY, 0, double.PositiveInfinity));
        Assert.Equal(0.0, Hill.SecondsToGround(new(0f, 1f, 0f), Vector3.UnitY, 4, 10));
    }

    /// <summary>A shell passes over the ground from tick to tick, so its steps together must land where one long search does.</summary>
    [Fact]
    public void AgreesWithSmallStepsOnRandomLinesAndFlights()
    {
        var random = new Random(4);
        int hits = 0;
        for (int i = 0; i < 3000; i++)
        {
            var start = new Vector3(Between(-50f, 50f), 0f, Between(-30f, 30f));
            start.Y = Two.HeightAt(start.X, start.Z) + Between(0.01f, 3f);
            float angle = Between(0f, MathF.Tau);
            float speed = Between(5f, 60f);
            var velocity = new Vector3(MathF.Cos(angle) * speed, Between(-0.25f, 0.25f) * speed, MathF.Sin(angle) * speed);
            double gravity = i % 2 == 0 ? 0 : Between(1f, 12f);
            const double most = 3;

            double? expected = null;
            for (double time = 0; time <= most && expected is null; time += 0.0005)
            {
                if (HeightOver(time) < 0)
                {
                    expected = time;
                }
            }

            double? found = Two.SecondsToGround(start, velocity, gravity, most);
            if (expected is { } hit)
            {
                hits++;
                Assert.True(found is { } time && time <= hit + 1e-6, $"flight {i}: {found}, expected {hit}");

                // Earlier than the small steps saw only where the ground is really touched.
                Assert.InRange(HeightOver(found!.Value), -0.001, 0.001);
            }
            else if (found is { } early)
            {
                Assert.InRange(HeightOver(early), -0.001, 0.001);
            }

            if (gravity == 0)
            {
                float? part = Two.Strike(start, start + velocity * (float)most);
                Assert.Equal(found is null, part is null);
                Assert.Equal(found ?? 0, (part ?? 0f) * most, 1e-3);
            }

            double HeightOver(double time) =>
                start.Y + velocity.Y * time - ShellFlight.Drop(gravity, time)
                    - Two.HeightAt((float)(start.X + velocity.X * time), (float)(start.Z + velocity.Z * time));
        }

        Assert.InRange(hits, 1000, 2999);

        float Between(float least, float most) => least + (most - least) * random.NextSingle();
    }

    [Fact]
    public void MapPutsItsHillsInMeters()
    {
        MapData map = MapParser.Parse("hill: 3, 2, 1.5, 0.75\nP......\n.......\n.......\n.......\n.......");
        Terrain terrain = map.TerrainFor(2f);
        (float x, float z) = map.CenterOf(3, 2, 2f);

        Assert.Equal(0.75f, terrain.HeightAt(x, z), 1e-6f);
        Assert.Equal(0.375f, terrain.HeightAt(x + 1.5f, z), 1e-5f);
        Assert.Equal(0f, terrain.HeightAt(x + 3f, z));
        Assert.Same(Terrain.Flat, MapParser.Parse("P").TerrainFor(2f));
    }
}
