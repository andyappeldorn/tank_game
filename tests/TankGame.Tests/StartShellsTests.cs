using TankGame.Core;
using Xunit;

namespace TankGame.Tests;

public class StartShellsTests
{
    [Fact]
    public void KeepTheAmountsOfTheTypesByDefault()
    {
        var shells = new StartShells();
        Assert.Equal([3, 10, 20], [shells.AmountOf(0, 3), shells.AmountOf(1, 10), shells.AmountOf(2, 20)]);
    }

    [Fact]
    public void ReplaceOnlyTheTypesThatAreSet()
    {
        var shells = new StartShells { Heavy = 0, Light = 45 };
        Assert.Equal([0, 10, 45], [shells.AmountOf(0, 3), shells.AmountOf(1, 10), shells.AmountOf(2, 20)]);
    }

    [Fact]
    public void LeaveATypeWithoutASettingAlone() =>
        Assert.Equal(7, new StartShells { Heavy = 1, Standard = 2, Light = 3 }.AmountOf(3, 7));
}
