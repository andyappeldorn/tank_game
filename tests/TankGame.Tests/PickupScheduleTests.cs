using TankGame.Core;
using Xunit;

namespace TankGame.Tests;

public class PickupScheduleTests
{
    private const double Tick = 1d / 60;

    private readonly PickupSchedule _schedule = new(3, 15);

    [Fact]
    public void AllAreDueAtTheStart() => Assert.Equal([0, 1, 2], _schedule.Due());

    [Fact]
    public void NothingIsDueWhileAllAreOnTheMap()
    {
        PlaceAll();
        _schedule.Advance(1000);
        Assert.Empty(_schedule.Due());
    }

    [Fact]
    public void ATakenOneIsDueAfterTheReturnTimeAndNotATickSooner()
    {
        PlaceAll();
        _schedule.Taken(1);
        for (int tick = 0; tick < 15 * 60 - 1; tick++)
        {
            _schedule.Advance(Tick);
        }

        Assert.Empty(_schedule.Due());
        _schedule.Advance(Tick);
        Assert.Equal([1], _schedule.Due());
    }

    [Fact]
    public void EachHasItsOwnTime()
    {
        PlaceAll();
        _schedule.Taken(2);
        _schedule.Advance(10);
        _schedule.Taken(0);
        _schedule.Advance(5);

        Assert.Equal([2], _schedule.Due());
        _schedule.Placed(2);
        _schedule.Advance(10);
        Assert.Equal([0], _schedule.Due());
    }

    [Fact]
    public void StaysDueUntilPlacedAndTheMostOverdueComesFirst()
    {
        PlaceAll();
        _schedule.Taken(2);
        _schedule.Advance(5);
        _schedule.Taken(0);
        _schedule.Advance(1000);

        Assert.Equal([2, 0], _schedule.Due());
        Assert.Equal([2, 0], _schedule.Due());
    }

    [Fact]
    public void WithoutPickupsNothingIsEverDue()
    {
        var schedule = new PickupSchedule(0, 15);
        schedule.Advance(100);
        Assert.Empty(schedule.Due());
    }

    [Theory]
    [InlineData(16 * 16, 3)] // basic
    [InlineData(24 * 22, 3)] // town
    [InlineData(32 * 24, 3)] // lanes, the largest normal map
    [InlineData(1023, 3)]
    [InlineData(1024, 4)]
    [InlineData(2 * 768, 6)]
    [InlineData(128 * 96, 12)] // proving
    [InlineData(1000 * 1000, 12)]
    public void LargerMapsGetMorePickupsUpToTheMost(int mapCells, int expected) =>
        Assert.Equal(expected, PickupSchedule.CountFor(mapCells, 768, 3, 12));

    [Fact]
    public void ALargeMapKeepsACountOfZeroOrAboveTheMost()
    {
        Assert.Equal(0, PickupSchedule.CountFor(10000, 768, 0, 12));
        Assert.Equal(15, PickupSchedule.CountFor(10000, 768, 15, 12));
    }

    [Fact]
    public void AChangedReturnTimeCountsFromTheNextOneTaken()
    {
        double seconds = 20;
        var schedule = new PickupSchedule(2, () => seconds);
        schedule.Placed(0);
        schedule.Placed(1);
        schedule.Taken(0);
        seconds = 5;
        schedule.Taken(1);

        schedule.Advance(5);
        Assert.Equal([1], schedule.Due());
        schedule.Placed(1);
        schedule.Advance(14);
        Assert.Empty(schedule.Due());
        schedule.Advance(1);
        Assert.Equal([0], schedule.Due());
    }

    [Fact]
    public void ARemovedPickupIsDueAtOnce()
    {
        PlaceAll();
        _schedule.Removed(1);
        Assert.Equal([1], _schedule.Due());
    }

    private void PlaceAll()
    {
        foreach (int number in _schedule.Due())
        {
            _schedule.Placed(number);
        }
    }
}
