using System;
using System.Collections.Generic;
using TankGame.Core;

namespace TankGame.Tests;

/// <summary>
/// The searches of <see cref="PatrolRules"/> and <see cref="SearchRules"/> as they were before they were made fast:
/// slow but plain. The fast ones must give the same results, because every round with a seed depends on them.
/// </summary>
internal static class PlainSearch
{
    public static (int Column, int Row)? ChooseDestination(
        MapData map,
        (int Column, int Row) start,
        IReadOnlySet<(int Column, int Row)> occupied,
        float leastCells,
        Random random)
    {
        var reached = new HashSet<(int Column, int Row)> { start };
        var toVisit = new Queue<(int Column, int Row)>([start]);
        var farEnough = new List<(int Column, int Row)>();
        (int Column, int Row)? farthest = null;
        float farthestSquared = 0f;

        while (toVisit.TryDequeue(out (int Column, int Row) cell))
        {
            float distanceSquared = Square(cell.Column - start.Column) + Square(cell.Row - start.Row);
            if (distanceSquared > farthestSquared)
            {
                farthest = cell;
                farthestSquared = distanceSquared;
            }

            if (cell != start && distanceSquared >= leastCells * leastCells)
            {
                farEnough.Add(cell);
            }

            Visit(cell.Column + 1, cell.Row);
            Visit(cell.Column - 1, cell.Row);
            Visit(cell.Column, cell.Row + 1);
            Visit(cell.Column, cell.Row - 1);
        }

        return farEnough.Count > 0 ? farEnough[random.Next(farEnough.Count)] : farthest;

        void Visit(int column, int row)
        {
            if (map.IsPassable(column, row) && !occupied.Contains((column, row)) && reached.Add((column, row)))
            {
                toVisit.Enqueue((column, row));
            }
        }

        static float Square(int value) => value * value;
    }

    public static (int Column, int Row) NearestReachable(
        MapData map,
        (int Column, int Row) start,
        (int Column, int Row) target,
        IReadOnlySet<(int Column, int Row)> occupied)
    {
        (int Column, int Row) nearest = start;
        foreach ((int Column, int Row) cell in ReachableFrom(map, start, occupied, int.MaxValue))
        {
            if (DistanceSquared(cell) < DistanceSquared(nearest))
            {
                nearest = cell;
            }
        }

        return nearest;

        int DistanceSquared((int Column, int Row) cell) =>
            (cell.Column - target.Column) * (cell.Column - target.Column) + (cell.Row - target.Row) * (cell.Row - target.Row);
    }

    public static List<(int Column, int Row)> ReachableFrom(
        MapData map, (int Column, int Row) start, IReadOnlySet<(int Column, int Row)> occupied, int mostSteps)
    {
        var steps = new Dictionary<(int Column, int Row), int> { [start] = 0 };
        var cells = new List<(int Column, int Row)> { start };
        for (int i = 0; i < cells.Count; i++)
        {
            (int column, int row) = cells[i];
            int next = steps[cells[i]] + 1;
            if (next > mostSteps)
            {
                break;
            }

            foreach ((int Column, int Row) cell in
                (ReadOnlySpan<(int, int)>)[(column + 1, row), (column - 1, row), (column, row + 1), (column, row - 1)])
            {
                if (map.IsPassable(cell.Column, cell.Row) && !occupied.Contains(cell) && steps.TryAdd(cell, next))
                {
                    cells.Add(cell);
                }
            }
        }

        return cells;
    }
}
