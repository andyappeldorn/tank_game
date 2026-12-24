using System;
using System.Numerics;
using TankGame.Core;
using Xunit;

namespace TankGame.Tests;

public class RouteFollowerTests
{
    private const float Delta = 1f / 60f;

    /// <summary>Speed and hull turn of each enemy type, in m/s and degrees per second.</summary>
    public static TheoryData<float, float> Types => new()
    {
        { 7f, 150f }, { 6f, 110f }, { 5f, 100f }, { 4f, 130f }, { 3f, 70f },
    };

    [Theory]
    [MemberData(nameof(Types))]
    public void DrivesAroundCornersCloseToTheRouteAndStopsAtItsEnd(float speed, float turnDegrees)
    {
        // Starts facing -Y, away from the first leg, then turns right angles both ways.
        Vector2[] route = [new(0f, 0f), new(0f, 6f), new(6f, 6f), new(6f, 12f), new(4f, 14f)];
        var follower = new RouteFollower(route, HandlingFor(speed, turnDegrees));
        Vector2 position = route[0];
        float yaw = 0f;
        float farthestOff = 0f;

        int ticks = 0;
        for (; !follower.HasArrived && ticks < 60 * 60; ticks++)
        {
            DriveCommand command = follower.Steer(position, yaw, Delta);
            Assert.InRange(command.Throttle, 0f, 1f);
            Assert.InRange(command.Turn, -1f, 1f);
            yaw += command.Turn * float.DegreesToRadians(turnDegrees) * Delta;
            position += new Vector2(-MathF.Sin(yaw), -MathF.Cos(yaw)) * (command.Throttle * speed * Delta);
            farthestOff = Math.Max(farthestOff, DistanceToRoute(route, position));
        }

        Assert.True(follower.HasArrived);
        Assert.InRange(Vector2.Distance(position, route[^1]), 0f, 0.1f);
        Assert.InRange(farthestOff, 0f, 0.12f);
        Assert.Equal(0f, follower.Steer(position, yaw, Delta).Throttle);
    }

    [Fact]
    public void TurnsInPlaceBeforeDrivingAndTakesTheShortWayRound()
    {
        Handling handling = HandlingFor(5f, 100f);

        // Facing -Y, a target toward -X is on the left.
        DriveCommand left = new RouteFollower([Vector2.Zero, new(-5f, 0f)], handling).Steer(Vector2.Zero, 0f, Delta);
        Assert.Equal((0f, 1f), (left.Throttle, left.Turn));

        DriveCommand right = new RouteFollower([Vector2.Zero, new(5f, 0f)], handling).Steer(Vector2.Zero, 0f, Delta);
        Assert.Equal((0f, -1f), (right.Throttle, right.Turn));

        // Facing just past +Y on one side, with the target just past it on the other.
        var behind = new RouteFollower([Vector2.Zero, new(1f, 5f)], handling);
        Assert.Equal(1f, behind.Steer(Vector2.Zero, float.DegreesToRadians(170f), Delta).Turn);

        DriveCommand ahead = new RouteFollower([Vector2.Zero, new(0f, -5f)], handling).Steer(Vector2.Zero, 0f, Delta);
        Assert.Equal((1f, 0f), (ahead.Throttle, ahead.Turn));
    }

    [Fact]
    public void AStationaryRouteHasAlreadyArrived()
    {
        var follower = new RouteFollower([Vector2.One, Vector2.One], HandlingFor(5f, 100f));
        Assert.Equal(new DriveCommand(0f, 0f, 1f, 0f), follower.Steer(Vector2.One, 1f, Delta));
        Assert.True(follower.HasArrived);
    }

    private static Handling HandlingFor(float speed, float turnDegrees) =>
        new(speed, float.DegreesToRadians(turnDegrees), LookAhead: 1f, DriveWithin: float.DegreesToRadians(20f));

    private static float DistanceToRoute(Vector2[] route, Vector2 point)
    {
        float nearest = float.PositiveInfinity;
        for (int i = 1; i < route.Length; i++)
        {
            Vector2 along = route[i] - route[i - 1];
            float share = Math.Clamp(Vector2.Dot(point - route[i - 1], along) / along.LengthSquared(), 0f, 1f);
            nearest = Math.Min(nearest, Vector2.Distance(point, route[i - 1] + along * share));
        }

        return nearest;
    }
}
