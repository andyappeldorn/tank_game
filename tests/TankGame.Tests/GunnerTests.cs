using System;
using System.Collections.Generic;
using System.Linq;
using TankGame.Core;
using Xunit;

namespace TankGame.Tests;

public class GunnerTests
{
    private const float Range = 10f;
    private const float MostError = 0.07f;
    private const float Tick = 0.1f;

    private readonly Gunner _gunner = new(Range, MostError, new Random(1));

    [Fact]
    public void FiresWhenEverythingIsRight() => Assert.True(Update());

    [Theory]
    [InlineData(EnemyState.Patrol)]
    [InlineData(EnemyState.Search)]
    public void FiresOnlyInAChase(EnemyState state) => Assert.False(Update(state: state));

    [Fact]
    public void DoesNotFireAtAPlayerOutOfSight() => Assert.False(Update(seesPlayer: false));

    [Fact]
    public void FiresUpToItsRange()
    {
        Assert.True(Update(distance: Range));
        Assert.False(Update(distance: Range + 0.01f));
    }

    [Fact]
    public void FiresNoFartherThanAShotReaches()
    {
        _gunner.Reach = Range - 2f;
        Assert.True(Update(distance: Range - 2f));
        Assert.False(Update(distance: Range - 1.99f));

        _gunner.Reach = Range + 2f;
        Assert.True(Update(distance: Range));
        Assert.False(Update(distance: Range + 0.01f));
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(-1f)]
    public void WaitsForTheTurretFromEitherSide(float side)
    {
        Assert.True(Update(offAim: side * Gunner.AimTolerance));
        Assert.False(Update(offAim: side * Gunner.AimTolerance * 1.1f));
    }

    [Fact]
    public void DoesNotFireWhenTheShotIsBlocked() => Assert.False(Update(isClear: false));

    [Fact]
    public void HoldsFireOnlyWhileTold()
    {
        Assert.False(Update(holdFire: true));
        Assert.True(Update());
    }

    [Fact]
    public void ErrorsStayWithinTheLimitAndGoBothWays()
    {
        List<float> errors = Errors(_gunner, 1000);
        Assert.All(errors, error => Assert.InRange(error, -MostError, MostError));
        Assert.True(errors.Min() < -0.9f * MostError);
        Assert.True(errors.Max() > 0.9f * MostError);
    }

    [Fact]
    public void TheSameSeedRepeatsTheSameErrors()
    {
        Assert.Equal(Errors(Seeded(7), 20), Errors(Seeded(7), 20));
        Assert.NotEqual(Errors(Seeded(7), 20), Errors(Seeded(8), 20));

        static Gunner Seeded(int seed) => new(Range, MostError, new Random(seed));
    }

    [Fact]
    public void TheErrorIsSteadyWhileAiming()
    {
        _gunner.ChooseError();
        float error = _gunner.AimError;
        for (int i = 0; i < 50; i++)
        {
            Update();
            Update(holdFire: true);
            Update(offAim: 1f, isClear: false);
        }

        Assert.Equal(error, _gunner.AimError);
    }

    [Fact]
    public void AimsDifferentlyAfterBeingBlockedForAWhile()
    {
        _gunner.ChooseError();
        float first = _gunner.AimError;
        Block(ticks: 4);
        Assert.Equal(first, _gunner.AimError);
        Block(ticks: 1);
        float second = _gunner.AimError;
        Assert.NotEqual(first, second);

        // The wait starts again.
        Block(ticks: 4);
        Assert.Equal(second, _gunner.AimError);
    }

    [Fact]
    public void AClearMomentRestartsTheBlockedWait()
    {
        _gunner.ChooseError();
        float error = _gunner.AimError;
        Block(ticks: 4);
        Update();
        Block(ticks: 4);
        Assert.Equal(error, _gunner.AimError);
    }

    private static List<float> Errors(Gunner gunner, int count) => [.. Enumerable.Range(0, count).Select(_ =>
    {
        gunner.ChooseError();
        return gunner.AimError;
    })];

    private void Block(int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            Assert.False(Update(isClear: false));
        }
    }

    private bool Update(
        EnemyState state = EnemyState.Chase, bool seesPlayer = true, float distance = 5f, float offAim = 0f,
        bool isClear = true, bool holdFire = false) =>
        _gunner.Update(state, seesPlayer, distance, offAim, isClear, holdFire, Tick);
}
