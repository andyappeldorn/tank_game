using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace TankGame.Core;

/// <summary>
/// Decides where a tank goes first when its middle is on a cell that it should not be on, such as the edge of a fence
/// or tree that it was pushed onto. X and Y stand for the world's X and Z.
/// </summary>
public static class WayOut
{
    /// <summary>
    /// The nearest open cell from which the tank can get to its destination, or null when there is none to drive to.
    /// Prefers one that the tank can drive to straight. When none leads to the destination, or without one, it is
    /// the cell with the most room to go on from.
    /// </summary>
    /// <param name="occupied">Cells that other tanks are in the way of.</param>
    /// <param name="canDrive">
    /// Whether nothing stands between the tank and a point. A map does not tell how much of its cell an object fills.
    /// </param>
    public static (int Column, int Row)? Choose(
        MapData map,
        float cellSize,
        Vector2 from,
        float radius,
        IReadOnlySet<(int Column, int Row)> occupied,
        (int Column, int Row)? destination,
        Func<Vector2, bool> canDrive)
    {
        List<(int Column, int Row)> exits = Exits(map, cellSize, from, radius);
        exits.RemoveAll(occupied.Contains);
        List<(int Column, int Row)> free = [.. exits.Where(exit => canDrive(CenterOf(map, cellSize, exit)))];
        return ChooseFrom(free) ?? ChooseFrom(exits);

        (int Column, int Row)? ChooseFrom(List<(int Column, int Row)> choices)
        {
            var searched = new HashSet<(int Column, int Row)>();
            (int Column, int Row)? roomiest = null;
            int mostCells = 0;
            foreach ((int Column, int Row) exit in choices)
            {
                if (searched.Contains(exit))
                {
                    continue; // on the same side as a nearer one
                }

                List<(int Column, int Row)> cells = SearchRules.ReachableFrom(map, exit, occupied, int.MaxValue);
                if (destination is { } wanted && cells.Contains(wanted))
                {
                    return exit;
                }

                searched.UnionWith(cells);
                if (cells.Count > mostCells)
                {
                    roomiest = exit;
                    mostCells = cells.Count;
                }
            }

            return roomiest;
        }
    }

    /// <summary>
    /// The open cells around the blocked ones that the tank is on, nearest first. A straight drive to each keeps the
    /// tank off walls and rocks, but may lead over other blocked cells.
    /// </summary>
    public static List<(int Column, int Row)> Exits(MapData map, float cellSize, Vector2 from, float radius)
    {
        (int Column, int Row) start = map.CellAt(from.X, from.Y, cellSize);
        var reached = new HashSet<(int Column, int Row)> { start };
        var blocked = new Queue<(int Column, int Row)>([start]);
        var exits = new List<(int Column, int Row)>();
        while (blocked.TryDequeue(out (int Column, int Row) cell))
        {
            for (int row = cell.Row - 1; row <= cell.Row + 1; row++)
            {
                for (int column = cell.Column - 1; column <= cell.Column + 1; column++)
                {
                    if (Clearance.IsWallOrRock(map, column, row) || !reached.Add((column, row)))
                    {
                        continue;
                    }

                    if (map.IsPassable(column, row))
                    {
                        exits.Add((column, row));
                    }
                    else
                    {
                        blocked.Enqueue((column, row));
                    }
                }
            }
        }

        return
        [
            .. exits.Where(exit => Clearance.IsClearOfWalls(map, cellSize, from, CenterOf(map, cellSize, exit), radius))
                .OrderBy(exit => Vector2.DistanceSquared(from, CenterOf(map, cellSize, exit))),
        ];
    }

    private static Vector2 CenterOf(MapData map, float cellSize, (int Column, int Row) cell)
    {
        (float x, float z) = map.CenterOf(cell.Column, cell.Row, cellSize);
        return new Vector2(x, z);
    }
}
