using System;
using System.Linq;
using TankGame.Core;
using Xunit;

namespace TankGame.Tests;

public class ShotSpreadTests
{
    private const float Tick = 1f / 60f;

    private readonly SpreadValues _values = new() { IsOn = true };
    private readonly ShotSpread _spread = new();

    [Fact]
    public void IsOffNormallyAndThenDrawsNoRandomNumber()
    {
        var off = new SpreadValues();
        _spread.Update(1f, 0f, off, Tick);
        var random = new Random(4);

        Assert.False(off.IsOn);
        Assert.Equal(0f, _spread.Degrees(off));
        Assert.Equal(0f, _spread.ChooseError(off, random));
        Assert.Equal(new Random(4).Next(), random.Next());
    }

    [Theory]
    [InlineData(0f, 0f, 0.5f)]
    [InlineData(0.5f, 0f, 1.75f)]
    [InlineData(1f, 0f, 3f)]
    [InlineData(1.5f, 0f, 3f)] // the speed power-up
    [InlineData(0f, 1f, 3f)]
    [InlineData(0.2f, 0.5f, 1.75f)]
    public void WidensAtOnceWithTheMovement(float speed, float turn, float degrees)
    {
        _spread.Update(speed, turn, _values, Tick);
        Assert.Equal(degrees, _spread.Degrees(_values), 4);
    }

    [Fact]
    public void NarrowsSteadilyInItsTimeAfterAStop()
    {
        _spread.Update(1f, 0f, _values, Tick);
        for (int tick = 1; tick <= 30; tick++)
        {
            float before = _spread.Degrees(_values);
            _spread.Update(0f, 0f, _values, Tick);
            Assert.Equal(2.5f / 30f, before - _spread.Degrees(_values), 4);
        }

        Assert.Equal(0.5f, _spread.Degrees(_values), 4);
        _spread.Update(0f, 0f, _values, Tick);
        Assert.Equal(0.5f, _spread.Degrees(_values));
    }

    [Fact]
    public void StopsNarrowingAtASlowerSpeed()
    {
        _spread.Update(1f, 0f, _values, Tick);
        for (int tick = 0; tick < 60; tick++)
        {
            _spread.Update(0.5f, 0f, _values, Tick);
        }

        Assert.Equal(1.75f, _spread.Degrees(_values), 4);
    }

    [Fact]
    public void NarrowsAtOnceWithoutATime()
    {
        _values.SettleSeconds = 0f;
        _spread.Update(1f, 0f, _values, Tick);
        _spread.Update(0f, 0f, _values, Tick);
        Assert.Equal(0.5f, _spread.Degrees(_values));
    }

    [Fact]
    public void IsNeverNarrowerMovingThanStandingStill()
    {
        _values.StillDegrees = 4f;
        _spread.Update(1f, 0f, _values, Tick);
        Assert.Equal(4f, _spread.Degrees(_values));
    }

    [Fact]
    public void SpreadsTheShotsEvenly()
    {
        _spread.Update(1f, 0f, _values, Tick);
        Random random = ShotSpread.RandomFor(1);
        float[] errors = [.. Enumerable.Range(0, 12000).Select(_ => _spread.ChooseError(_values, random))];

        Assert.All(errors, error => Assert.InRange(error, -3f, 3f));
        foreach (IGrouping<int, float> sixth in errors.GroupBy(error => (int)MathF.Floor(error)))
        {
            Assert.InRange(sixth.Count(), 1800, 2200);
        }
    }

    [Fact]
    public void RepeatsWithTheSeedButNotTheOtherChoicesOfTheTank()
    {
        Assert.Equal(ShotSpread.RandomFor(7).Next(), ShotSpread.RandomFor(7).Next());
        Assert.NotEqual(new Random(7).Next(), ShotSpread.RandomFor(7).Next());
    }
}
