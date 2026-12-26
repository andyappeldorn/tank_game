using System;
using System.Numerics;
using TankGame.Core;
using Xunit;

namespace TankGame.Tests;

public class SightTests
{
    private const float Tick = 1f / 60f;
    private const float Driving = 5f;
    private static readonly Vector2 From = new(3f, -2f);

    private readonly Sight _sight = new(new SightValues());

    [Fact]
    public void HasTheProposedDefaults()
    {
        var values = new SightValues();
        Assert.Equal(6f, values.ShortRange);
        Assert.Equal(16f, values.LongRange);
        Assert.Equal(3f, values.ExtendSeconds);
        Assert.Equal(1f, values.ShrinkSeconds);
        Assert.Equal(30f, values.ConeDegrees);
        Assert.Equal(0.2f, values.StillSpeed);
    }

    [Fact]
    public void StartsAtTheShortRange() => Assert.Equal(6f, _sight.Reach);

    [Fact]
    public void GrowsEvenlyWhileStandingStill()
    {
        Update(0f, seconds: 1.5f);
        Assert.Equal(11f, _sight.Reach, 0.001f);
        Update(0f, seconds: 1.5f);
        Assert.Equal(16f, _sight.Reach, 0.001f);
        Update(0f, seconds: 60f);
        Assert.Equal(16f, _sight.Reach);
    }

    [Fact]
    public void ShrinksAtItsOwnRateWhileMoving()
    {
        Extend();
        Update(Driving, seconds: 0.5f);
        Assert.Equal(11f, _sight.Reach, 0.001f);
        Update(Driving, seconds: 0.5f);
        Assert.Equal(6f, _sight.Reach, 0.001f);
        Update(Driving, seconds: 60f);
        Assert.Equal(6f, _sight.Reach);
    }

    [Theory]
    [InlineData(0f, 1, 6f)] // all of it at once
    [InlineData(1f, 30, 11f)]
    [InlineData(10f, 300, 11f)]
    [InlineData(10f, 600, 6f)]
    public void ShrinksInTheTimeThatIsSet(float seconds, int ticks, float reach)
    {
        Extend();
        _sight.Values = _sight.Values with { ShrinkSeconds = seconds };
        for (int i = 0; i < ticks; i++)
        {
            _sight.Update(Driving, Tick);
        }

        Assert.Equal(reach, _sight.Reach, 0.01f);

        // Growing takes its own time whatever this is.
        Update(0f, seconds: 3f);
        Assert.Equal(16f, _sight.Reach, 0.01f);
    }

    [Fact]
    public void ANewShrinkTimeGoesOnFromWhereTheSightIs()
    {
        Extend();
        Update(Driving, seconds: 0.5f);
        _sight.Values = _sight.Values with { ShrinkSeconds = 10f };
        Assert.Equal(11f, _sight.Reach, 0.001f);
        Update(Driving, seconds: 1f);
        Assert.Equal(10f, _sight.Reach, 0.001f);
    }

    [Fact]
    public void GrowsOnFromWhereAShortDriveLeftIt()
    {
        Extend();
        Update(Driving, seconds: 0.5f);
        Update(0f, seconds: 0.6f);
        Assert.Equal(13f, _sight.Reach, 0.001f);
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(0.1f)]
    [InlineData(1f / 60f)]
    [InlineData(1f / 144f)]
    public void TheTickLengthDoesNotMatter(float tick)
    {
        for (int i = 0; i < MathF.Round(3f / tick); i++)
        {
            _sight.Update(0f, tick);
        }

        Assert.Equal(16f, _sight.Reach, 0.001f);
        Assert.True(Sees(Ahead(16f)));
    }

    [Theory]
    [InlineData(0.2f, true)]
    [InlineData(-0.2f, true)]
    [InlineData(0.21f, false)]
    [InlineData(-5f, false)]
    public void StandsStillUpToTheStillSpeedInBothDirections(float speed, bool isStill)
    {
        _sight.Update(speed, 1f);
        Assert.Equal(isStill, _sight.Reach > 6f);
    }

    [Fact]
    public void ZeroSecondsGrowsAndShrinksAtOnce()
    {
        _sight.Values = new SightValues { ExtendSeconds = 0f, ShrinkSeconds = 0f };
        _sight.Update(0f, Tick);
        Assert.Equal(16f, _sight.Reach);
        _sight.Update(Driving, Tick);
        Assert.Equal(6f, _sight.Reach);
    }

    [Fact]
    public void SeesTheShortRangeInAllDirectionsEvenWhileMoving()
    {
        Update(Driving, seconds: 1f);
        for (int degrees = 0; degrees < 360; degrees += 15)
        {
            Assert.True(Sees(At(degrees, 6f)));
            Assert.False(Sees(At(degrees, 6.01f)));
        }
    }

    [Fact]
    public void SeesFartherOnlyInTheConeAndOnlyAsFarAsItReaches()
    {
        Update(0f, seconds: 1.5f);
        Assert.True(Sees(Ahead(11f)));
        Assert.False(Sees(Ahead(11.01f)));
        Assert.True(Sees(At(14.9f, 10f)));
        Assert.True(Sees(At(-14.9f, 10f)));
        Assert.False(Sees(At(15.1f, 10f)));
        Assert.False(Sees(At(-15.1f, 10f)));
        Assert.False(Sees(At(180f, 10f)));
    }

    [Theory]
    [InlineData(0f, 0f, -1f)]
    [InlineData(90f, -1f, 0f)]
    [InlineData(180f, 0f, 1f)]
    [InlineData(-90f, 1f, 0f)]
    public void TheConeFollowsTheTurretTheWayGodotTurns(float yawDegrees, float x, float y)
    {
        Extend();
        var target = From + new Vector2(x, y) * 15f;
        Assert.True(_sight.IsWithin(From, Radians(yawDegrees), target));
        Assert.False(_sight.IsWithin(From, Radians(yawDegrees + 20f), target));
        Assert.False(_sight.IsWithin(From, Radians(yawDegrees - 20f), target));
    }

    [Theory]
    [InlineData(175f, -175f)]
    [InlineData(-175f, 175f)]
    [InlineData(5f, 725f)]
    [InlineData(-5f, -725f)]
    public void AnglesWrap(float yawDegrees, float targetDegrees)
    {
        Extend();
        Assert.True(_sight.IsWithin(From, Radians(yawDegrees), At(targetDegrees, 15f)));
    }

    [Fact]
    public void TheEdgesOfTheConeCountAsSeen()
    {
        Extend();
        Assert.True(Sees(At(15f, 16f)));
        Assert.True(Sees(At(-15f, 16f)));
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-10f)]
    public void WithoutAConeOnlyTheShortRangeIsLeft(float coneDegrees)
    {
        _sight.Values = new SightValues { ConeDegrees = coneDegrees };
        Extend();
        Assert.True(Sees(Ahead(6f)));
        Assert.False(Sees(Ahead(6.01f)));
    }

    [Theory]
    [InlineData(360f)]
    [InlineData(400f)]
    public void AFullCircleSeesTheWholeReachAllAround(float coneDegrees)
    {
        _sight.Values = new SightValues { ConeDegrees = coneDegrees };
        Extend();
        for (int degrees = 0; degrees < 360; degrees += 15)
        {
            Assert.True(Sees(At(degrees, 16f)));
            Assert.False(Sees(At(degrees, 16.01f)));
        }
    }

    [Theory]
    [InlineData(6f)]
    [InlineData(0f)]
    public void AlwaysSeesATargetOnTheSameSpot(float shortRange)
    {
        _sight.Values = new SightValues { ShortRange = shortRange };
        Assert.True(Sees(From));
    }

    [Fact]
    public void ALongRangeBelowTheShortRangeIsTheSightInAllDirections()
    {
        _sight.Values = new SightValues { LongRange = 4f };
        AssertSeesFourMeters();
        Extend();
        AssertSeesFourMeters();
        Update(Driving, seconds: 0.5f);
        AssertSeesFourMeters();

        void AssertSeesFourMeters()
        {
            Assert.Equal(4f, _sight.Reach, 0.001f);
            foreach (float degrees in (float[])[0f, 90f, 180f, 270f])
            {
                Assert.True(Sees(At(degrees, 4f)));
                Assert.False(Sees(At(degrees, 4.01f)));
            }
        }
    }

    [Fact]
    public void TheReachFollowsWhenTheValuesChange()
    {
        Update(0f, seconds: 1.5f);
        _sight.Values = _sight.Values with { LongRange = 26f };
        Assert.Equal(16f, _sight.Reach, 0.001f);
        _sight.Values = _sight.Values with { LongRange = 4f };
        Assert.Equal(4f, _sight.Reach, 0.001f);
        _sight.Values = _sight.Values with { LongRange = 16f };
        Assert.Equal(11f, _sight.Reach, 0.001f);
    }

    [Fact]
    public void AChaseSeesFartherInAllDirectionsAlsoWhileMoving()
    {
        _sight.Values = new SightValues().InChase(1.25f);
        Update(Driving, seconds: 5f);
        foreach (float degrees in (float[])[0f, 90f, 180f, 270f])
        {
            Assert.True(Sees(At(degrees, 20f)));
            Assert.False(Sees(At(degrees, 20.01f)));
        }

        _sight.Values = new SightValues();
        Assert.False(Sees(Ahead(6.01f)));
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(0.5f)]
    public void AChaseNeverSeesLessThanTheLongRange(float factor) =>
        Assert.Equal(16f, new SightValues().InChase(factor).ShortRange);

    [Fact]
    public void AShortSightedTankStaysShortSightedInAChase() =>
        Assert.Equal(5f, (new SightValues { LongRange = 4f }).InChase(1.25f).ShortRange);

    private void Extend() => Update(0f, seconds: 4f);

    private void Update(float speed, float seconds)
    {
        for (int i = 0; i < MathF.Round(seconds / Tick); i++)
        {
            _sight.Update(speed, Tick);
        }
    }

    /// <summary>With the turret at yaw zero.</summary>
    private bool Sees(Vector2 target) => _sight.IsWithin(From, 0f, target);

    private static Vector2 Ahead(float distance) => At(0f, distance);

    private static Vector2 At(float yawDegrees, float distance)
    {
        (float sin, float cos) = MathF.SinCos(Radians(yawDegrees));
        return From + new Vector2(-sin, -cos) * distance;
    }

    private static float Radians(float degrees) => float.DegreesToRadians(degrees);
}
