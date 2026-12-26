using System;
using System.Collections.Generic;
using System.Numerics;

namespace TankGame.Core;

/// <summary>Decides which cells an enemy drives to when it chases or searches, and where it goes when its start is taken.</summary>
public static class SearchRules
{
    /// <summary>
    /// The reachable cell nearest to the target in a straight line, which is the target itself unless
    /// other tanks are in the way. The start counts, so a tank that cannot get nearer stays.
    /// </summary>
    /// <param name="occupied">Cells that other tanks are in the way of. The start does not count.</param>
    public static (int Column, int Row) NearestReachable(
        MapData map,
        (int Column, int Row) start,
        (int Column, int Row) target,
        IReadOnlySet<(int Column, int Row)> occupied)
    {
        (int Column, int Row) nearest = start;
        int nearestSquared = DistanceSquared(start);
        foreach ((int Column, int Row) cell in ReachableFrom(map, start, occupied, int.MaxValue))
        {
            // Cells come in order of driving distance, so the shorter way wins a tie.
            int distanceSquared = DistanceSquared(cell);
            if (distanceSquared < nearestSquared)
            {
                nearest = cell;
                nearestSquared = distanceSquared;
            }
        }

        return nearest;

        int DistanceSquared((int Column, int Row) cell) =>
            (cell.Column - target.Column) * (cell.Column - target.Column) + (cell.Row - target.Row) * (cell.Row - target.Row);
    }

    /// <summary>
    /// A random cell at most the given number of steps from the center, other than the tank's own.
    /// Null when there is none.
    /// </summary>
    public static (int Column, int Row)? ChooseNearby(
        MapData map,
        (int Column, int Row) center,
        (int Column, int Row) own,
        IReadOnlySet<(int Column, int Row)> occupied,
        int mostSteps,
        Random random)
    {
        List<(int Column, int Row)> cells = ReachableFrom(map, center, occupied, mostSteps);
        cells.RemoveAll(cell => cell == own || occupied.Contains(cell));
        return cells.Count > 0 ? cells[random.Next(cells.Count)] : null;
    }

    /// <summary>
    /// The cell itself unless it is taken, otherwise the first one not taken by driving distance, also past
    /// taken ones and hills. Never one on a hill. The cell itself when all are taken.
    /// </summary>
    public static (int Column, int Row) NearestFree(
        MapData map, (int Column, int Row) cell, IReadOnlySet<(int Column, int Row)> taken)
    {
        foreach ((int Column, int Row) free in ReachableFrom(map, cell, new HashSet<(int Column, int Row)>(), int.MaxValue))
        {
            if (!taken.Contains(free) && map.IsPassable(free.Column, free.Row))
            {
                return free;
            }
        }

        return cell;
    }

    /// <summary>The cell of a point, or the nearest drivable one when that cell is not. X and Y stand for the world's X and Z.</summary>
    public static (int Column, int Row) NearestOpen(MapData map, float cellSize, Vector2 point)
    {
        (int Column, int Row) nearest = map.CellAt(point.X, point.Y, cellSize);
        if (map.IsDrivable(nearest.Column, nearest.Row))
        {
            return nearest;
        }

        float nearestSquared = float.PositiveInfinity;
        for (int row = 0; row < map.Height; row++)
        {
            for (int column = 0; column < map.Width; column++)
            {
                (float x, float z) = map.CenterOf(column, row, cellSize);
                float distanceSquared = Vector2.DistanceSquared(point, new Vector2(x, z));
                if (map.IsDrivable(column, row) && distanceSquared < nearestSquared)
                {
                    nearest = (column, row);
                    nearestSquared = distanceSquared;
                }
            }
        }

        return nearest;
    }

    /// <summary>The cells within the given number of steps that are not occupied, nearest first. The start always counts.</summary>
    internal static List<(int Column, int Row)> ReachableFrom(
        MapData map, (int Column, int Row) start, IReadOnlySet<(int Column, int Row)> occupied, int mostSteps)
    {
        (int width, int height) = (map.Width, map.Height);
        var closed = new bool[width * height]; // reached before, or occupied
        foreach ((int column, int row) in occupied)
        {
            Close(column, row);
        }

        Close(start.Column, start.Row);
        var cells = new List<(int Column, int Row)> { start };
        int steps = 0;
        int nextStep = 1; // index of the first cell that is one step farther
        for (int i = 0; i < cells.Count; i++)
        {
            if (i == nextStep)
            {
                steps++;
                nextStep = cells.Count;
            }

            if (steps >= mostSteps)
            {
                break;
            }

            // Random choices depend on this order.
            (int column, int row) = cells[i];
            Visit(column + 1, row);
            Visit(column - 1, row);
            Visit(column, row + 1);
            Visit(column, row - 1);
        }

        return cells;

        void Close(int column, int row)
        {
            if (column >= 0 && column < width && row >= 0 && row < height)
            {
                closed[row * width + column] = true;
            }
        }

        void Visit(int column, int row)
        {
            if (map.IsDrivable(column, row) && !closed[row * width + column])
            {
                closed[row * width + column] = true;
                cells.Add((column, row));
            }
        }
    }
}
