using System;
using TankGame.Core;
using Xunit;

namespace TankGame.Tests;

public class ShellFlightTests
{
    [Theory]
    [InlineData(0, 2, 0)]
    [InlineData(10, 1, 5)]
    [InlineData(10, 2, 20)]
    public void DropGrowsWithTheSquareOfTime(double gravity, double seconds, double expected) =>
        Assert.Equal(expected, ShellFlight.Drop(gravity, seconds), 9);

    [Theory]
    [InlineData(5, 0, 10, 1)]    // dropped
    [InlineData(0, 10, 10, 2)]   // up from the ground and back
    [InlineData(15, 10, 10, 3)]  // up from a height
    [InlineData(15, -10, 10, 1)] // thrown down
    [InlineData(6, -3, 0, 2)]    // straight down without gravity
    public void FindsTheLandingTime(double height, double verticalSpeed, double gravity, double expected) =>
        Assert.Equal(expected, ShellFlight.SecondsToGround(height, verticalSpeed, gravity), 9);

    [Theory]
    [InlineData(1, 0)]
    [InlineData(1, 5)]
    [InlineData(0, 5)]
    public void NeverLandsWithoutGravityUnlessAimedDown(double height, double verticalSpeed) =>
        Assert.Equal(double.PositiveInfinity, ShellFlight.SecondsToGround(height, verticalSpeed, 0));

    [Theory]
    [InlineData(-0.1, 5, 0)]
    [InlineData(-0.1, -5, 10)]
    [InlineData(0, 0, 0)]
    [InlineData(0, -5, 10)]
    public void HasAlreadyLandedAtOrBelowTheGround(double height, double verticalSpeed, double gravity) =>
        Assert.Equal(0, ShellFlight.SecondsToGround(height, verticalSpeed, gravity));

    [Theory]
    [InlineData(0, 45, 20, 10, 40)] // v² / g from the ground
    [InlineData(0, 30, 20, 10, 34.641016)]
    [InlineData(5, 0, 20, 10, 20)]
    [InlineData(2, -45, 20, 0, 2)]
    [InlineData(1, 0, 20, 0, double.PositiveInfinity)]
    public void FindsTheRange(double height, double angle, double speed, double gravity, double expected) =>
        Assert.Equal(expected, ShellFlight.Range(height, angle, speed, gravity), 5);

    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(144)]
    public void SteppingLandsAtTheSamePlaceAtAnyTickRate(int ticksPerSecond)
    {
        const double height = 0.77, angle = 10, speed = 22, gravity = 4;
        double tick = 1.0 / ticksPerSecond;
        double forward = speed * Math.Cos(double.DegreesToRadians(angle));
        double rising = speed * Math.Sin(double.DegreesToRadians(angle));
        double x = 0, y = height;

        double landing;
        while ((landing = ShellFlight.SecondsToGround(y, rising, gravity)) > tick)
        {
            x += forward * tick;
            y += rising * tick - ShellFlight.Drop(gravity, tick);
            rising -= gravity * tick;
        }

        Assert.Equal(ShellFlight.Range(height, angle, speed, gravity), x + forward * landing, 6);
    }
}
