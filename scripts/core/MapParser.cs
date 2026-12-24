using System;
using System.Collections.Generic;

namespace TankGame.Core;

public enum Cell
{
    Ground,
    Wall,
}

/// <summary>A parsed map. Cells are indexed [column, row], with row 0 at the top of the file.</summary>
public sealed record MapData(
    Cell[,] Cells,
    int PlayerColumn,
    int PlayerRow,
    IReadOnlyList<(int Column, int Row)> Targets)
{
    public int Width => Cells.GetLength(0);
    public int Height => Cells.GetLength(1);
}

/// <summary>Turns map text into a grid. '#' is a wall, '.' is ground, 'P' is the player start, 'T' is a target.</summary>
public static class MapParser
{
    public static MapData Parse(string text)
    {
        string[] rows = text.ReplaceLineEndings("\n").TrimEnd('\n').Split('\n');
        int width = rows[0].Length;
        if (width == 0)
        {
            throw new FormatException("The map is empty or its first row is blank.");
        }

        var cells = new Cell[width, rows.Length];
        (int Column, int Row)? player = null;
        var targets = new List<(int Column, int Row)>();

        for (int row = 0; row < rows.Length; row++)
        {
            if (rows[row].Length != width)
            {
                throw new FormatException(
                    $"Row {row + 1} has {rows[row].Length} cells; expected {width}.");
            }

            for (int column = 0; column < width; column++)
            {
                char symbol = rows[row][column];
                switch (symbol)
                {
                    case '#':
                        cells[column, row] = Cell.Wall;
                        break;
                    case '.':
                        break;
                    case 'T':
                        targets.Add((column, row));
                        break;
                    case 'P' when player is null:
                        player = (column, row);
                        break;
                    case 'P':
                        throw new FormatException(
                            $"Second player start at row {row + 1}, column {column + 1}.");
                    default:
                        throw new FormatException(
                            $"Unknown symbol '{symbol}' at row {row + 1}, column {column + 1}.");
                }
            }
        }

        if (player is not { } start)
        {
            throw new FormatException("The map has no player start 'P'.");
        }

        return new MapData(cells, start.Column, start.Row, targets);
    }
}
