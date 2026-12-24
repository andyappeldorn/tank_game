using System;
using System.IO;
using TankGame.Core;
using Xunit;

namespace TankGame.Tests;

public class MapParserTests
{
    [Theory]
    [InlineData("####\n#P.#\n####\n")]
    [InlineData("####\r\n#P.#\r\n####\r\n")]
    public void ParsesValidMap(string text)
    {
        MapData map = MapParser.Parse(text);

        Assert.Equal((4, 3), (map.Width, map.Height));
        Assert.Equal((1, 1), (map.PlayerColumn, map.PlayerRow));
        Assert.Equal(Cell.Wall, map.Cells[0, 0]);
        Assert.Equal(Cell.Ground, map.Cells[1, 1]);
        Assert.Equal(Cell.Ground, map.Cells[2, 1]);
        Assert.Equal(Cell.Wall, map.Cells[3, 1]);
    }

    [Theory]
    [InlineData("", "empty")]
    [InlineData("P.?", "Unknown symbol '?' at row 1, column 3")]
    [InlineData("P..\n..", "Row 2 has 2 cells; expected 3")]
    [InlineData("...", "no player start")]
    [InlineData("P.\n.P", "Second player start at row 2, column 2")]
    public void RejectsInvalidMap(string text, string expectedMessage)
    {
        var error = Assert.Throws<FormatException>(() => MapParser.Parse(text));
        Assert.Contains(expectedMessage, error.Message);
    }

    [Fact]
    public void ReadsTargetsAsGround()
    {
        MapData map = MapParser.Parse("P.T\nT..");

        Assert.Equal([(2, 0), (0, 1)], map.Targets);
        Assert.Equal(Cell.Ground, map.Cells[2, 0]);
    }

    [Fact]
    public void BasicMapIsValidAndEnclosed()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "maps", "basic.txt");
        MapData map = MapParser.Parse(File.ReadAllText(path));

        Assert.Equal((16, 16), (map.Width, map.Height));
        for (int i = 0; i < 16; i++)
        {
            Assert.Equal(Cell.Wall, map.Cells[i, 0]);
            Assert.Equal(Cell.Wall, map.Cells[i, 15]);
            Assert.Equal(Cell.Wall, map.Cells[0, i]);
            Assert.Equal(Cell.Wall, map.Cells[15, i]);
        }
    }
}
