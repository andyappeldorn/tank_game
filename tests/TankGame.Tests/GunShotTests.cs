using System;
using System.Linq;
using System.Numerics;
using TankGame.Core;
using Xunit;

namespace TankGame.Tests;

public class GunShotTests
{
    private const float Lowest = -10f * MathF.PI / 180f;
    private const float Highest = 12f * MathF.PI / 180f;

    /// <summary>One hill in the middle of the world.</summary>
    private static readonly Terrain Hill = new([(0f, 0f, 14f, 3f)]);

    private static GunShot From(Vector3 pivot, double gravity = 4) => new(pivot, 1.2f, 22f, gravity);

    private static GunShot FromHill(float x) => From(new(x, Hill.HeightAt(x, 0f) + 0.77f, 0f));

    private static bool Reaches(GunShot shot, float target, float pitch) =>
        shot.Reaches(Hill, new(target, 0f), 0.8f, 1f, pitch);

    private static float PitchTo(GunShot shot, float target) =>
        shot.PitchTo(new(target, Hill.HeightAt(target, 0f) + 0.7f, 0f), Lowest, Highest);

    [Theory]
    [InlineData(0, 8f, 1.2f)]
    [InlineData(4, 8f, 1.2f)]
    [InlineData(4, 10f, -0.9f)]
    [InlineData(40, 5f, 0.3f)]
    public void TheShellGoesThroughThePointAimedAt(double gravity, float distance, float rise)
    {
        GunShot shot = From(new(2f, 0.8f, -3f), gravity);
        float pitch = shot.PitchTo(new(2f, 0.8f + rise, -3f + distance), -1f, 1f);
        Assert.Equal(0.8f + rise, shot.HeightAt(distance, pitch), 1e-3f);

        // The same as the flight of a shell from the tip of the barrel.
        double seconds = (distance - 1.2 * Math.Cos(pitch)) / (22 * Math.Cos(pitch));
        double height = 0.8 + 1.2 * Math.Sin(pitch) + 22 * Math.Sin(pitch) * seconds - ShellFlight.Drop(gravity, seconds);
        Assert.Equal(height, shot.HeightAt(distance, pitch), 1e-3);
    }

    [Fact]
    public void TheGunStopsAtItsLimits()
    {
        GunShot shot = From(new(0f, 0.8f, 0f));
        Assert.Equal(Highest, shot.PitchTo(new(5f, 4f, 0f), Lowest, Highest));
        Assert.Equal(Lowest, shot.PitchTo(new(5f, -4f, 0f), Lowest, Highest));
        Assert.Equal(0f, shot.PitchTo(new(0f, 5f, 0f), Lowest, Highest));
    }

    [Theory]
    [InlineData(-20f, -14.5f, true)] // in front of the hill
    [InlineData(-20f, -12f, true)] // at its foot, where it is low
    [InlineData(-20f, -7f, false)] // half way up
    [InlineData(-20f, 0f, false)] // on top
    [InlineData(-20f, 18f, false)] // behind it
    [InlineData(-16f, -16.5f, true)] // the target reaches over the gun
    public void ALevelShotReachesOnlyALowTarget(float gun, float target, bool reaches)
    {
        Assert.Equal(reaches, Reaches(From(new(gun, 0.77f, 0f)), target, 0f));
        Assert.True(From(new(gun, 0.77f, 0f)).Reaches(Terrain.Flat, new(gun + 8f, 0f), 0.8f, 1f, 0f));
    }

    [Theory]
    [InlineData(-20f, -12f, true)] // at its foot
    [InlineData(-17f, -10f, true)] // on the lower slope
    [InlineData(-15f, -6f, true)] // steeper than the gun goes, but it still hits the lower part
    [InlineData(-10f, -4f, true)]
    [InlineData(-5f, 3f, true)] // both near the top
    [InlineData(1f, 9f, false)] // down past the edge of the top, which hides the target
    [InlineData(-20f, 18f, false)] // behind the hill
    public void ARaisedGunReachesUpASlopeAsFarAsItGoes(float gun, float target, bool reaches)
    {
        GunShot shot = FromHill(gun);
        Assert.Equal(reaches, Reaches(shot, target, PitchTo(shot, target)));
    }

    [Fact]
    public void AShotAboveOrBelowTheTargetMisses()
    {
        GunShot shot = From(new(-24f, 0.77f, 0f));
        Assert.True(Reaches(shot, -16f, 0f));
        Assert.False(Reaches(shot, -16f, Highest));
        Assert.False(Reaches(shot, -16f, Lowest));
    }

    [Fact]
    public void ABarrelInTheSlopeDoesNotReach() =>
        Assert.False(Reaches(From(new(-8f, Hill.HeightAt(-8f, 0f) + 0.1f, 0f)), 0f, 0f));

    [Fact]
    public void TheDropOfTheShellCountsOnASlope()
    {
        // Without gravity the shell gets farther up the slope.
        float Farthest(double gravity) =>
            Enumerable.Range(0, 200).Select(step => -15f + step * 0.05f)
                .TakeWhile(x => Reaches(From(new(-20f, 0.77f, 0f), gravity), x, 0f)).Last();
        Assert.InRange(Farthest(0) - Farthest(4), 0.2f, 1.5f);
    }
}
