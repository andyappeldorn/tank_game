using System;
using System.Linq;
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
    public void ReadsEnemiesAsGround()
    {
        MapData map = MapParser.Parse("P.E\nET.");

        Assert.Equal([(2, 0), (0, 1)], map.Enemies);
        Assert.Equal([(1, 1)], map.Targets);
        Assert.Equal(Cell.Ground, map.Cells[2, 0]);
    }

    [Theory]
    [InlineData('#', Cell.Wall)]
    [InlineData('O', Cell.Rock)]
    [InlineData('Y', Cell.Tree)]
    [InlineData('=', Cell.Fence)]
    public void ReadsObjectsThatBlockTanks(char symbol, Cell expected)
    {
        MapData map = MapParser.Parse($"P{symbol}.");

        Assert.Equal(expected, map.Cells[1, 0]);
        Assert.False(map.IsPassable(1, 0));
        Assert.True(map.IsPassable(2, 0));
    }

    [Fact]
    public void OpensOnlyTheCellOfATree()
    {
        const string text = "PYY.\n#O=.";
        MapData map = MapParser.Parse(text);

        Assert.True(map.OpenTree(1, 0));
        Assert.True(map.IsPassable(1, 0));
        Assert.False(map.OpenTree(1, 0));
        Assert.False(map.IsPassable(2, 0)); // the other tree still stands

        Assert.False(MapParser.Parse(text).IsPassable(1, 0)); // a map read again has all its trees
    }

    [Theory]
    [InlineData(0, 1)] // wall
    [InlineData(1, 1)] // rock
    [InlineData(2, 1)] // fence
    [InlineData(3, 1)] // ground
    [InlineData(-1, 0)]
    [InlineData(4, 0)]
    [InlineData(1, -1)]
    [InlineData(1, 2)]
    public void OpensNothingWithoutATree(int column, int row)
    {
        MapData map = MapParser.Parse("PYY.\n#O=.");
        var before = (Cell[,])map.Cells.Clone();

        Assert.False(map.OpenTree(column, row));
        Assert.Equal(before.Cast<Cell>(), map.Cells.Cast<Cell>());
    }

    [Theory]
    [InlineData("enemies: 1\nhill: 3, 2, 1, 0.5\n")]
    [InlineData("hill:3,2,1,0.5\nEnemies: 1\n")]
    public void ReadsHillsAndEnemiesInAnyOrder(string lines)
    {
        MapData map = MapParser.Parse(lines + "P....E\n......\n......\n......\nE.....");

        Assert.Equal([new Hill(3, 2, 1f, 0.5f)], map.Hills);
        Assert.Equal(1, map.NormalEnemies);
        Assert.Equal(
            [(2, 1), (2, 2), (2, 3), (3, 1), (3, 2), (3, 3), (4, 1), (4, 2), (4, 3)],
            from column in Enumerable.Range(0, 6)
            from row in Enumerable.Range(0, 5)
            where map.Cells[column, row] == Cell.Hill
            select (column, row));
        Assert.False(map.IsPassable(3, 2));
        Assert.False(map.StopsShells(3, 2));
        Assert.True(map.IsHill(3, 2));
        Assert.False(map.IsHill(0, 0));
        Assert.False(map.IsHill(-1, 2));
    }

    [Theory]
    [InlineData("hill: 2, 2, 1", "row 1 needs four numbers")]
    [InlineData("hill:", "row 1 needs four numbers")]
    [InlineData("enemies: 0\nhill: 2, 2, 1, x", "'x' of the hill at row 2")]
    [InlineData("hill: 2, 2, 1,5, 3", "row 1 needs four numbers")]
    [InlineData("hill: -1, 2, 1, 1", "'-1' of the hill at row 1")]
    [InlineData("hill: 2.5, 2, 1, 1", "'2.5' of the hill at row 1")]
    [InlineData("hill: 2, 2, 0, 1", "'0' of the hill at row 1 is not a size above 0")]
    [InlineData("hill: 2, 2, 1, -3", "'-3' of the hill at row 1 is not a size above 0")]
    [InlineData("hill: 2, 2, 3, 1", "row 1 reaches outside the map")]
    [InlineData("hill: 60, 2, 1, 1", "row 1 reaches outside the map")]
    [InlineData("hill: 1, 1, 1, 1", "row 1 touches 'P' at column 0, row 0")]
    [InlineData("hill: 2, 2, 1, 1\nhill: 4, 2, 1, 1", "row 2 touches another hill at column 3, row 1")]
    public void RejectsBadHills(string lines, string expectedMessage)
    {
        var error = Assert.Throws<FormatException>(() => MapParser.Parse(lines + "\nP.....\n......\n......\n......\n......"));
        Assert.Contains(expectedMessage, error.Message);
    }

    [Theory]
    [InlineData("hill: 1, 1, 1, 1\nenemies: 3\nP.E", "Row 2 asks for 3 enemies")]
    [InlineData("hill: 1, 1, 1, 1\nP.\n.?", "Unknown symbol '?' at row 3, column 2")]
    [InlineData("hill: 1, 1, 1, 1", "empty")]
    public void CountsHillLinesInOtherErrors(string text, string expectedMessage)
    {
        var error = Assert.Throws<FormatException>(() => MapParser.Parse(text));
        Assert.Contains(expectedMessage, error.Message);
    }

    [Theory]
    [InlineData(1, 1, true, false)] // alone
    [InlineData(3, 1, true, false)] // in a row
    [InlineData(4, 1, true, true)] // corner
    [InlineData(4, 2, false, true)] // in a column
    [InlineData(4, 3, true, true)] // three ways
    [InlineData(5, 3, true, false)] // beside the edge of the map
    [InlineData(1, 3, true, false)] // beside a wall, which is not a fence
    [InlineData(0, 4, true, false)] // touching another only at the corner
    public void FencesLineUpWithTheFencesBesideThem(int column, int row, bool alongRow, bool alongColumn)
    {
        MapData map = MapParser.Parse("P.....\n.=.==.\n....=.\n#=..==\n=...=.");

        Assert.Equal(Cell.Fence, map.Cells[column, row]);
        Assert.Equal(alongRow, map.FenceRunsAlongRow(column, row));
        Assert.Equal(alongColumn, map.FenceRunsAlongColumn(column, row));
    }

    [Fact]
    public void EnemiesAreOptional()
    {
        Assert.Empty(MapParser.Parse("P.T").Enemies);
    }

    [Theory]
    [InlineData("P.E\nE..", 2)] // without the line, all starts
    [InlineData("enemies: 1\nP.E\nE..", 1)]
    [InlineData("Enemies:2 \r\nP.E\r\nE..\r\n", 2)]
    [InlineData("enemies: 0\nP.E\nE..", 0)]
    public void ReadsTheNormalNumberOfEnemies(string text, int expected)
    {
        MapData map = MapParser.Parse(text);

        Assert.Equal(expected, map.NormalEnemies);
        Assert.Equal((3, 2), (map.Width, map.Height));
        Assert.Equal([(2, 0), (0, 1)], map.Enemies);
    }

    [Theory]
    [InlineData("enemies: 3\nP.E\nE..", "Row 1 asks for 3 enemies, but the map has 2 enemy starts")]
    [InlineData("enemies: two\nP.E", "'two' at row 1, column 9 is not a number of enemies")]
    [InlineData("enemies: -1\nP.E", "'-1' at row 1")]
    [InlineData("enemies:\nP.E", "'' at row 1")]
    [InlineData("enemies: 1", "empty")]
    [InlineData("P.E\nenemies: 1", "Row 2 has 10 cells; expected 3")]
    [InlineData("enemies: 1\nP.E\n.?.", "Unknown symbol '?' at row 3, column 2")]
    [InlineData("enemies: 1\nP.E\n..", "Row 3 has 2 cells; expected 3")]
    public void RejectsAWrongNumberOfEnemies(string text, string expectedMessage)
    {
        var error = Assert.Throws<FormatException>(() => MapParser.Parse(text));
        Assert.Contains(expectedMessage, error.Message);
    }

    [Theory]
    [InlineData(0, 0, true)] // player
    [InlineData(1, 0, true)] // enemy
    [InlineData(2, 0, true)] // target
    [InlineData(0, 1, true)] // ground
    [InlineData(1, 1, false)] // wall
    [InlineData(-1, 0, false)]
    [InlineData(3, 0, false)]
    [InlineData(0, -1, false)]
    [InlineData(0, 2, false)]
    public void OnlyGroundInsideTheMapIsPassable(int column, int row, bool expected)
    {
        Assert.Equal(expected, MapParser.Parse("PET\n.#.").IsPassable(column, row));
    }

    [Theory]
    [InlineData(0, 0, false)] // ground
    [InlineData(1, 0, false)] // tree
    [InlineData(2, 0, false)] // fence
    [InlineData(3, 0, true)] // rock
    [InlineData(4, 0, true)] // wall
    [InlineData(-1, 0, true)]
    [InlineData(5, 0, true)]
    [InlineData(0, -1, true)]
    [InlineData(0, 1, true)]
    public void WallsRocksAndTheEdgeOfTheMapStopShells(int column, int row, bool expected)
    {
        Assert.Equal(expected, MapParser.Parse("PY=O#").StopsShells(column, row));
    }

    [Theory]
    [InlineData("P..\n...", 2f)] // odd width, even height
    [InlineData("P...\n....\n....", 1.3f)]
    public void CellAtReversesCenterOf(string text, float cellSize)
    {
        MapData map = MapParser.Parse(text);

        // Includes a ring of cells outside the map.
        for (int row = -1; row <= map.Height; row++)
        {
            for (int column = -1; column <= map.Width; column++)
            {
                (float x, float z) = map.CenterOf(column, row, cellSize);
                float near = cellSize * 0.49f;

                Assert.Equal((column, row), map.CellAt(x, z, cellSize));
                Assert.Equal((column, row), map.CellAt(x - near, z - near, cellSize));
                Assert.Equal((column, row), map.CellAt(x + near, z + near, cellSize));
            }
        }
    }

    [Fact]
    public void CellAtGivesSharedEdgesToTheHigherCell()
    {
        MapData map = MapParser.Parse("P...\n....");

        Assert.Equal((2, 1), map.CellAt(0f, 0f, 2f));
        Assert.Equal((0, 0), map.CellAt(-4f, -2f, 2f));
        Assert.Equal((4, 2), map.CellAt(4f, 2f, 2f));
        Assert.False(map.IsPassable(4, 2));
    }
}
