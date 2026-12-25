using TankGame.Core;
using Xunit;

namespace TankGame.Tests;

public class SelectionTests
{
    [Fact]
    public void BeginsWithTheStart() => Assert.Equal(1, new Selection(3, 1).Index);

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void ChangesToAnotherChoice(int index)
    {
        var selection = new Selection(3, 1);

        Assert.True(selection.Select(index));
        Assert.Equal(index, selection.Index);
    }

    [Theory]
    [InlineData(1)] // already chosen
    [InlineData(-1)]
    [InlineData(3)]
    public void KeepsTheChoiceOtherwise(int index)
    {
        var selection = new Selection(3, 1);

        Assert.False(selection.Select(index));
        Assert.Equal(1, selection.Index);
    }
}
