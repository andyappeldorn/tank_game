using TankGame.Core;
using Xunit;

namespace TankGame.Tests;

public class MineSupplyTests
{
    private static readonly MineValues Values = new();

    [Fact]
    public void EverySecondKillEarnsAMine()
    {
        var mines = new MineSupply();
        Assert.False(mines.CountKill(Values));
        Assert.Equal((0, 1), (mines.Held, mines.Kills));
        Assert.True(mines.CountKill(Values));
        Assert.Equal((1, 0), (mines.Held, mines.Kills));
    }

    [Fact]
    public void KillsDoNotCountWhileNoMoreMinesCanBeHeld()
    {
        var mines = new MineSupply();
        for (int kill = 0; kill < 9; kill++)
        {
            mines.CountKill(Values);
        }

        Assert.Equal((3, 0), (mines.Held, mines.Kills));
        Assert.True(mines.TryUse());
        Assert.False(mines.CountKill(Values));
        Assert.True(mines.CountKill(Values));
        Assert.Equal(3, mines.Held);
    }

    [Fact]
    public void NoneCanBeUsedWhenNoneAreHeld()
    {
        var mines = new MineSupply();
        Assert.False(mines.TryUse());
        Assert.Equal(0, mines.Held);
    }

    [Fact]
    public void FewerKillsPerMineWorkAtOnce()
    {
        var mines = new MineSupply();
        mines.CountKill(new MineValues { KillsPerMine = 5 });
        mines.CountKill(new MineValues { KillsPerMine = 5 });
        Assert.True(mines.CountKill(new MineValues { KillsPerMine = 1 }));
        Assert.Equal((1, 0), (mines.Held, mines.Kills));
    }
}
