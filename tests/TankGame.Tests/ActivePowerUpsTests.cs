using System;
using TankGame.Core;
using Xunit;

namespace TankGame.Tests;

public class ActivePowerUpsTests
{
    private const double Tick = 1d / 60d;

    private readonly ActivePowerUps _active = new();
    private readonly PowerUpValues _values = new();

    [Fact]
    public void ChangeNothingUntilOneIsTaken()
    {
        Assert.Empty(_active.Kinds);
        Assert.Equal(1f, _active.SpeedFactor);
        Assert.Equal(1f, _active.FireRateFactor);
        Assert.Equal(4, _active.Strengthen(4));
        Assert.Equal(0, _active.ShieldHitsLeft);
        Assert.False(_active.TryBlock());
        Assert.False(_active.Advance(Tick));
    }

    [Theory]
    [InlineData(PowerUpKind.Speed)]
    [InlineData(PowerUpKind.Shield)]
    [InlineData(PowerUpKind.Power)]
    [InlineData(PowerUpKind.FireRate)]
    public void EndAfterExactlyTheirTime(PowerUpKind kind)
    {
        _active.Take(kind, _values);
        for (int tick = 1; tick < 600; tick++)
        {
            Assert.False(_active.Advance(Tick));
            Assert.True(_active.IsActive(kind));
        }

        Assert.True(_active.Advance(Tick));
        Assert.False(_active.IsActive(kind));
        Assert.Equal(0f, _active.ShareLeft(kind));
    }

    [Theory]
    [InlineData(4, 6)]
    [InlineData(2, 3)]
    [InlineData(1, 2)]
    public void PowerRoundsDamageUp(int normal, int strengthened)
    {
        _active.Take(PowerUpKind.Power, _values);
        Assert.Equal(strengthened, _active.Strengthen(normal));
    }

    [Fact]
    public void WorkTogetherWithTheirOwnTimes()
    {
        _active.Take(PowerUpKind.FireRate, _values);
        _active.Advance(4);
        _active.Take(PowerUpKind.Speed, _values);
        Assert.Equal([PowerUpKind.Speed, PowerUpKind.FireRate], _active.Kinds);
        Assert.Equal(1.3f, _active.SpeedFactor);
        Assert.Equal(1.5f, _active.FireRateFactor);

        Assert.True(_active.Advance(6));
        Assert.Equal([PowerUpKind.Speed], _active.Kinds);
        Assert.Equal(4d, _active.SecondsLeft(PowerUpKind.Speed), 6);
        Assert.Equal(0.4f, _active.ShareLeft(PowerUpKind.Speed), 5);
    }

    [Fact]
    public void AShieldBreaksAfterItsHits()
    {
        _active.Take(PowerUpKind.Shield, _values);
        for (int left = 2; left >= 0; left--)
        {
            Assert.True(_active.TryBlock());
            Assert.Equal(left, _active.ShieldHitsLeft);
        }

        Assert.False(_active.IsActive(PowerUpKind.Shield));
        Assert.False(_active.TryBlock());
    }

    [Fact]
    public void TakingOneAgainStartsItAnewWithoutMakingItStronger()
    {
        _active.Take(PowerUpKind.Shield, _values);
        _active.Take(PowerUpKind.Speed, _values);
        _active.TryBlock();
        _active.Advance(7);
        _active.Take(PowerUpKind.Shield, _values);
        _active.Take(PowerUpKind.Speed, _values);

        Assert.Equal(3, _active.ShieldHitsLeft);
        Assert.Equal(10d, _active.SecondsLeft(PowerUpKind.Shield));
        Assert.Equal(10d, _active.SecondsLeft(PowerUpKind.Speed));
        Assert.Equal(1.3f, _active.SpeedFactor);
    }

    [Fact]
    public void KeepTheValuesTheyWereTakenWith()
    {
        _active.Take(PowerUpKind.Speed, _values);
        _values.SpeedPercent = 200;
        Assert.Equal(1.3f, _active.SpeedFactor);
    }

    [Fact]
    public void RepairDoesNotLast()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => _active.Take(PowerUpKind.Repair, _values));
    }
}
