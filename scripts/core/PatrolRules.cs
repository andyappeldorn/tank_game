using System;
using System.Collections.Generic;

namespace TankGame.Core;

/// <summary>Decides where a patrolling tank goes next.</summary>
public static class PatrolRules
{
    /// <summary>
    /// A random cell that can be reached and is at least the given number of cells away in a straight
    /// line, or the farthest one when all are nearer. Null when there is nowhere to go.
    /// </summary>
    /// <param name="occupied">Cells that other tanks are in the way of. The start does not count.</param>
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
}
