using TankGame.Core;
using Xunit;

namespace TankGame.Tests;

public class GameSettingsTests
{
    [Fact]
    public void AreNormalUntilSomethingIsSet()
    {
        Assert.True(new GameSettings().IsNormal);
        Assert.False(new GameSettings { SightRange = 12f }.IsNormal);
        Assert.False(new GameSettings { ChaseBlindSeconds = 1f }.IsNormal);
        Assert.False(new GameSettings { SightShrinkSeconds = 0f }.IsNormal);
        Assert.False(new GameSettings { EnemiesHoldFire = true }.IsNormal);
        Assert.False(new GameSettings { PlayerInvulnerable = true }.IsNormal);
        Assert.False(new GameSettings { PowerUpsOn = false }.IsNormal);
        Assert.False(new GameSettings { StartShells = { Heavy = 0 } }.IsNormal);
        Assert.False(new GameSettings { StartShells = { Standard = 0 } }.IsNormal);
        Assert.False(new GameSettings { StartShells = { Light = 0 } }.IsNormal);
        Assert.False(new GameSettings { PickupReturnSeconds = 5f }.IsNormal);
        Assert.False(new GameSettings { ShellGravityPercent = 0 }.IsNormal);
        Assert.False(new GameSettings { PowerUps = { ShieldHits = 4 } }.IsNormal);
        Assert.False(new GameSettings { PowerUps = { OnMap = 2 } }.IsNormal);
        Assert.False(new GameSettings { Mines = { MostHeld = 4 } }.IsNormal);
        Assert.False(new GameSettings { ShotSpread = { IsOn = true } }.IsNormal);
        Assert.False(new GameSettings { ShotSpread = { MovingDegrees = 4f } }.IsNormal);
        Assert.False(new GameSettings { Survival = { KeepsCondition = true } }.IsNormal);
        Assert.False(new GameSettings { MapPath = "res://maps/range.txt" }.IsNormal);
        Assert.False(new GameSettings { Enemies = 0 }.IsNormal);
    }

    [Fact]
    public void AreNormalAgainOnceEverythingIsSetBack()
    {
        var settings = new GameSettings { SightRange = 20f, EnemiesHoldFire = true, Enemies = 1, PowerUps = { OnMap = 8 } };
        settings.SightRange = null;
        settings.EnemiesHoldFire = false;
        Assert.False(settings.IsNormal);

        settings.Enemies = null;
        Assert.False(settings.IsNormal);

        settings.PowerUps.OnMap = null;
        Assert.True(settings.IsNormal);
    }

    [Theory]
    [InlineData(null, 1f)]
    [InlineData(0, 0f)]
    [InlineData(150, 1.5f)]
    public void ScaleTheGravityOfShells(int? percent, float factor) =>
        Assert.Equal(factor, new GameSettings { ShellGravityPercent = percent }.ShellGravityFactor);

    [Theory]
    [InlineData(null, 3, 5, 3)]
    [InlineData(null, 5, 5, 5)]
    [InlineData(null, 0, 0, 0)]
    [InlineData(0, 3, 5, 0)]
    [InlineData(1, 3, 5, 1)]
    [InlineData(5, 3, 5, 5)]
    [InlineData(6, 3, 5, 5)]
    [InlineData(2, 0, 0, 0)]
    [InlineData(-1, 3, 5, 0)]
    public void PlaceTheNormalNumberByDefaultAndNoMoreThanFit(int? requested, int normal, int starts, int placed)
    {
        Assert.Equal(placed, new GameSettings { Enemies = requested }.EnemiesToPlace(normal, starts));
    }
}
