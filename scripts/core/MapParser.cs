using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace TankGame.Core;

public enum Cell
{
    Ground,
    Wall,

    /// <summary>Blocks tanks, shells and sight, like a wall.</summary>
    Rock,

    /// <summary>Blocks tanks until a shell fells it.</summary>
    Tree,

    /// <summary>Blocks tanks. Shells fly over it.</summary>
    Fence,

    /// <summary>Rises from the flat ground. Only the player drives there: enemies, pickups and power-ups stay off.</summary>
    Hill,
}

/// <summary>A round hill. Its middle is the middle of a cell, its radius is in cells and its height in meters. See <see cref="Terrain"/>.</summary>
public sealed record Hill(int Column, int Row, float Radius, float Height);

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
    public IReadOnlyList<Hill> Hills { get; init; } = [];

    public int Width => Cells.GetLength(0);
    public int Height => Cells.GetLength(1);

    /// <summary>The height of the ground of this map, in meters.</summary>
    public Terrain TerrainFor(float cellSize) => Hills.Count == 0 ? Terrain.Flat : new Terrain(Hills.Select(hill =>
    {
        (float x, float z) = CenterOf(hill.Column, hill.Row, cellSize);
        return (x, z, hill.Radius * cellSize, hill.Height);
    }));

    public bool IsHill(int column, int row) =>
        column >= 0 && column < Width && row >= 0 && row < Height && Cells[column, row] == Cell.Hill;

    /// <summary>
    /// Whether the cell is open level ground, where things can lie and new enemies can stand. False outside the map
    /// and on hills. For driving, ask <see cref="IsDrivable"/>.
    /// </summary>
    public bool IsPassable(int column, int row) =>
        column >= 0 && column < Width && row >= 0 && row < Height && Cells[column, row] == Cell.Ground;

    /// <summary>Whether tanks can drive on the cell, which they can also do on hills. False outside the map.</summary>
    public bool IsDrivable(int column, int row) => IsPassable(column, row) || IsHill(column, row);

    /// <summary>
    /// Whether shells cannot get past the cell. True outside the map. Fences are too low, and trees fall. A hill does
    /// not count, because it depends on the height of the shell: ask <see cref="TerrainFor"/>.
    /// </summary>
    public bool StopsShells(int column, int row) =>
        column < 0 || column >= Width || row < 0 || row >= Height || Cells[column, row] is Cell.Wall or Cell.Rock;

    /// <summary>
    /// Turns the cell of a felled tree into ground, for everyone who shares this map. Returns false, and changes
    /// nothing, when there is no tree. Every round reads its map anew, so the tree is back in the next one.
    /// </summary>
    public bool OpenTree(int column, int row)
    {
        if (column < 0 || column >= Width || row < 0 || row >= Height || Cells[column, row] != Cell.Tree)
        {
            return false;
        }

        Cells[column, row] = Cell.Ground;
        return true;
    }

    /// <summary>Whether a fence cell has a piece along its row: when a fence is beside it, or when it stands alone.</summary>
    public bool FenceRunsAlongRow(int column, int row) =>
        IsFence(column - 1, row) || IsFence(column + 1, row) || !FenceRunsAlongColumn(column, row);

    /// <summary>
    /// Whether a fence cell has a piece along its column: when a fence is above or below it. A corner has both
    /// pieces, which cross in the middle of the cell and leave no gap.
    /// </summary>
    public bool FenceRunsAlongColumn(int column, int row) => IsFence(column, row - 1) || IsFence(column, row + 1);

    private bool IsFence(int column, int row) =>
        column >= 0 && column < Width && row >= 0 && row < Height && Cells[column, row] == Cell.Fence;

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
/// Turns map text into a grid. '#' is a wall, '.' is ground, 'P' is the player start, 'E' is an enemy start, 'T' is a target,
/// 'O' is a rock, 'Y' is a tree, '=' is a fence.
/// Optional lines come before the grid, in any order. "enemies: 3" gives the normal number of enemies; without it, every
/// enemy start is used. "hill: 95, 72, 7, 3" puts a hill on open ground: the column and row of its middle cell, counted
/// from 0, its radius in cells and its height in meters.
/// Error messages count these lines too, so that the rows match an editor.
/// </summary>
public static class MapParser
{
    private const string EnemiesLabel = "enemies:";
    private const string HillLabel = "hill:";

    public static MapData Parse(string text)
    {
        string[] rows = text.ReplaceLineEndings("\n").TrimEnd('\n').Split('\n');
        int? normalEnemies = null;
        int enemiesRow = 0;
        var hills = new List<(Hill Hill, int FileRow)>();
        int firstRow = 1;
        for (; firstRow <= rows.Length; firstRow++)
        {
            string line = rows[firstRow - 1];
            if (normalEnemies is null && line.StartsWith(EnemiesLabel, StringComparison.OrdinalIgnoreCase))
            {
                normalEnemies = ReadNormalEnemies(line, firstRow);
                enemiesRow = firstRow;
            }
            else if (line.StartsWith(HillLabel, StringComparison.OrdinalIgnoreCase))
            {
                hills.Add((ReadHill(line, firstRow), firstRow));
            }
            else
            {
                break;
            }
        }

        rows = rows[(firstRow - 1)..];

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
                    case 'O':
                        cells[column, row] = Cell.Rock;
                        break;
                    case 'Y':
                        cells[column, row] = Cell.Tree;
                        break;
                    case '=':
                        cells[column, row] = Cell.Fence;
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
                $"Row {enemiesRow} asks for {normalEnemies} enemies, but the map has {enemies.Count} enemy starts 'E'.");
        }

        foreach ((Hill hill, int fileRow) in hills)
        {
            PlaceHill(hill, fileRow, rows, cells);
        }

        return new MapData(cells, start.Column, start.Row, targets, enemies, normalEnemies ?? enemies.Count)
        {
            Hills = [.. hills.Select(hill => hill.Hill)],
        };
    }

    private static int ReadNormalEnemies(string line, int fileRow)
    {
        string number = line[EnemiesLabel.Length..].Trim();
        return int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out int enemies)
            ? enemies
            : throw new FormatException($"'{number}' at row {fileRow}, column {EnemiesLabel.Length + 1} is not a number of enemies.");
    }

    private static Hill ReadHill(string line, int fileRow)
    {
        string[] parts = line[HillLabel.Length..].Split(',', StringSplitOptions.TrimEntries);
        if (parts.Length != 4)
        {
            throw new FormatException($"The hill at row {fileRow} needs four numbers: column, row, radius, height.");
        }

        return new Hill(ReadCell(parts[0]), ReadCell(parts[1]), ReadSize(parts[2]), ReadSize(parts[3]));

        int ReadCell(string number) =>
            int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out int cell)
                ? cell
                : throw new FormatException($"'{number}' of the hill at row {fileRow} is not the number of a cell.");

        float ReadSize(string number) =>
            float.TryParse(number, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out float size)
                && size > 0f && float.IsFinite(size)
                ? size
                : throw new FormatException($"'{number}' of the hill at row {fileRow} is not a size above 0.");
    }

    /// <summary>Marks every cell whose square the hill touches. All of them must be open ground.</summary>
    private static void PlaceHill(Hill hill, int fileRow, string[] rows, Cell[,] cells)
    {
        (int width, int height) = (cells.GetLength(0), cells.GetLength(1));
        if (hill.Column + 0.5f - hill.Radius < 0f || hill.Column + 0.5f + hill.Radius > width
            || hill.Row + 0.5f - hill.Radius < 0f || hill.Row + 0.5f + hill.Radius > height)
        {
            throw new FormatException($"The hill at row {fileRow} reaches outside the map.");
        }

        for (int row = 0; row < height; row++)
        {
            for (int column = 0; column < width; column++)
            {
                // To the nearest point of the square, from the middle of the hill.
                float across = MathF.Max(Math.Abs(column - hill.Column) - 0.5f, 0f);
                float down = MathF.Max(Math.Abs(row - hill.Row) - 0.5f, 0f);
                if (across * across + down * down >= hill.Radius * hill.Radius)
                {
                    continue;
                }

                if (cells[column, row] == Cell.Hill)
                {
                    throw new FormatException($"The hill at row {fileRow} touches another hill at column {column}, row {row} of the grid.");
                }

                if (rows[row][column] != '.')
                {
                    throw new FormatException(
                        $"The hill at row {fileRow} touches '{rows[row][column]}' at column {column}, row {row} of the grid.");
                }

                cells[column, row] = Cell.Hill;
            }
        }
    }
}
