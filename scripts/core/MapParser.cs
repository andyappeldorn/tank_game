using System;
using System.Collections.Generic;
using System.Globalization;

namespace TankGame.Core;

public enum Cell
{
    Ground,
    Wall,
}

/// <summary>
/// A parsed map. Cells are indexed [column, row], with row 0 at the top of the grid. Enemies lists every
/// enemy start, and NormalEnemies is how many of them a normal round uses.
/// </summary>
public sealed record MapData(
    Cell[,] Cells,
    int PlayerColumn,
    int PlayerRow,
    IReadOnlyList<(int Column, int Row)> Targets,
    IReadOnlyList<(int Column, int Row)> Enemies,
    int NormalEnemies)
{
    public int Width => Cells.GetLength(0);
    public int Height => Cells.GetLength(1);

    /// <summary>Whether a tank can stand on the cell. False outside the map.</summary>
    public bool IsPassable(int column, int row) =>
        column >= 0 && column < Width && row >= 0 && row < Height && Cells[column, row] == Cell.Ground;

    /// <summary>Center of a cell, with the map centered on the origin.</summary>
    public (float X, float Z) CenterOf(int column, int row, float cellSize) => (
        (column + 0.5f - Width / 2f) * cellSize,
        (row + 0.5f - Height / 2f) * cellSize);

    /// <summary>
    /// The cell containing a point, the inverse of <see cref="CenterOf"/>. A shared edge belongs to
    /// the higher column or row. Points outside the map give the cell the grid would have there,
    /// which can be negative or past the last cell and is never passable.
    /// </summary>
    public (int Column, int Row) CellAt(float x, float z, float cellSize) => (
        (int)MathF.Floor(x / cellSize + Width / 2f),
        (int)MathF.Floor(z / cellSize + Height / 2f));
}

/// <summary>
/// Turns map text into a grid. '#' is a wall, '.' is ground, 'P' is the player start, 'E' is an enemy start, 'T' is a target.
/// An optional first line such as "enemies: 3" gives the normal number of enemies. Without it, every enemy start is used.
/// Error messages count that line as row 1, so that they match an editor.
/// </summary>
public static class MapParser
{
    private const string EnemiesLabel = "enemies:";

    public static MapData Parse(string text)
    {
        string[] rows = text.ReplaceLineEndings("\n").TrimEnd('\n').Split('\n');
        int? normalEnemies = ReadNormalEnemies(rows[0]);
        int firstRow = 1;
        if (normalEnemies is not null)
        {
            rows = rows[1..];
            firstRow = 2;
        }

        int width = rows.Length == 0 ? 0 : rows[0].Length;
        if (width == 0)
        {
            throw new FormatException("The map is empty or its first row is blank.");
        }

        var cells = new Cell[width, rows.Length];
        (int Column, int Row)? player = null;
        var targets = new List<(int Column, int Row)>();
        var enemies = new List<(int Column, int Row)>();

        for (int row = 0; row < rows.Length; row++)
        {
            if (rows[row].Length != width)
            {
                throw new FormatException(
                    $"Row {row + firstRow} has {rows[row].Length} cells; expected {width}.");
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
                    case 'E':
                        enemies.Add((column, row));
                        break;
                    case 'T':
                        targets.Add((column, row));
                        break;
                    case 'P' when player is null:
                        player = (column, row);
                        break;
                    case 'P':
                        throw new FormatException(
                            $"Second player start at row {row + firstRow}, column {column + 1}.");
                    default:
                        throw new FormatException(
                            $"Unknown symbol '{symbol}' at row {row + firstRow}, column {column + 1}.");
                }
            }
        }

        if (player is not { } start)
        {
            throw new FormatException("The map has no player start 'P'.");
        }

        if (normalEnemies > enemies.Count)
        {
            throw new FormatException(
                $"Row 1 asks for {normalEnemies} enemies, but the map has {enemies.Count} enemy starts 'E'.");
        }

        return new MapData(cells, start.Column, start.Row, targets, enemies, normalEnemies ?? enemies.Count);
    }

    /// <summary>Null when the line is not the one with the number of enemies.</summary>
    private static int? ReadNormalEnemies(string line)
    {
        if (!line.StartsWith(EnemiesLabel, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        string number = line[EnemiesLabel.Length..].Trim();
        return int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out int enemies)
            ? enemies
            : throw new FormatException($"'{number}' at row 1, column {EnemiesLabel.Length + 1} is not a number of enemies.");
    }
}
