using System;
using System.Collections.Generic;
using System.Linq;

namespace TankGame.Core;

/// <summary>
/// The route of a siege: a map that is driven from the bottom to the top. Besides the symbols of
/// <see cref="MapParser"/> it has 'C' for the place where the player goes on after a checkpoint, 'G' for the goal,
/// '!' for a red strip and 'H' for a place where an enemy can hide. All of them are ground.
/// Checkpoints and the goal count for their whole row. Sections are counted from zero, and each begins at a checkpoint.
/// </summary>
public sealed class SiegeRoute
{
    private readonly HashSet<(int Column, int Row)> _strips;

    private SiegeRoute(
        MapData map,
        int goalRow,
        (int Column, int Row)[] checkpoints,
        HashSet<(int Column, int Row)> strips,
        (int Column, int Row)[] hidingPlaces)
    {
        Map = map;
        GoalRow = goalRow;
        Checkpoints = checkpoints;
        _strips = strips;
        HidingPlaces = hidingPlaces;
    }

    public MapData Map { get; }
    public int GoalRow { get; }

    /// <summary>Where the player goes on, in the order that they are reached.</summary>
    public IReadOnlyList<(int Column, int Row)> Checkpoints { get; }

    public IReadOnlyCollection<(int Column, int Row)> Strips => _strips;
    public IReadOnlyList<(int Column, int Row)> HidingPlaces { get; }
    public int Sections => Checkpoints.Count + 1;

    public bool IsStrip(int column, int row) => _strips.Contains((column, row));

    /// <summary>The section that a row belongs to. The row of a checkpoint belongs to the section that begins there.</summary>
    public int SectionAt(int row) => Checkpoints.Count(checkpoint => row <= checkpoint.Row);

    /// <summary>Where the player starts in a section.</summary>
    public (int Column, int Row) StartOf(int section) =>
        section == 0 ? (Map.PlayerColumn, Map.PlayerRow) : Checkpoints[section - 1];

    public IEnumerable<(int Column, int Row)> HidingPlacesIn(int section) =>
        HidingPlaces.Where(place => SectionAt(place.Row) == section);

    /// <summary>How far it is up to the near edge of the goal's row, in meters. Zero from there on.</summary>
    /// <param name="z">The place along the map, with the map centered on the origin.</param>
    public float MetersToGoal(float z, float cellSize) =>
        Math.Max(0f, z - (GoalRow + 1 - Map.Height / 2f) * cellSize);

    public static SiegeRoute Parse(string text)
    {
        // The numbers of the rows stay right, also when the first line is not part of the grid.
        MapData map = MapParser.Parse(text.Replace('C', '.').Replace('G', '.').Replace('!', '.').Replace('H', '.'));
        string[] rows = text.ReplaceLineEndings("\n").TrimEnd('\n').Split('\n')[^map.Height..];
        List<(int Column, int Row)> CellsOf(char symbol) =>
        [
            .. from row in Enumerable.Range(0, map.Height)
               from column in Enumerable.Range(0, map.Width)
               where rows[row][column] == symbol
               select (column, row),
        ];

        int[] goalRows = [.. CellsOf('G').Select(cell => cell.Row).Distinct()];
        if (goalRows.Length != 1)
        {
            throw new FormatException($"The route has goal cells 'G' in {goalRows.Length} rows; expected 1.");
        }

        (int Column, int Row)[] checkpoints = [.. CellsOf('C').OrderByDescending(cell => cell.Row)];
        int before = map.PlayerRow;
        foreach ((_, int row) in checkpoints.Append((0, goalRows[0])))
        {
            if (row >= before)
            {
                throw new FormatException("The start, each checkpoint and the goal must be in this order from bottom to top, in different rows.");
            }

            before = row;
        }

        return new SiegeRoute(map, goalRows[0], checkpoints, [.. CellsOf('!')], [.. CellsOf('H')]);
    }
}
