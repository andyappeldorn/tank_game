using TankGame.Core;
using Xunit;

namespace TankGame.Tests;

public class PowerUpValuesTests
{
    [Theory]
    [InlineData(16 * 16, 2)] // basic
    [InlineData(24 * 22, 2)] // town
    [InlineData(32 * 24, 2)] // lanes, the largest normal map
    [InlineData(1151, 2)]
    [InlineData(1152, 3)]
    [InlineData(2 * 768, 4)]
    [InlineData(128 * 96, 8)] // proving
    [InlineData(1000 * 1000, 8)]
    public void LargerMapsHaveMoreUpToTheMost(int mapCells, int expected) =>
        Assert.Equal(expected, PowerUpValues.NormalOnMap(mapCells));
}
