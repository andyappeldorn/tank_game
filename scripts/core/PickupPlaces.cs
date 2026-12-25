using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace TankGame.Core;

/// <summary>
/// Decides where pickups appear. In positions, X and Y stand for the world's X and Z, with the map
/// centered on the origin.
/// </summary>
/// <param name="tankRoom">Distance that the middle of a pickup keeps from the middle of every tank, in meters.</param>
/// <param name="leastDistance">Distance to keep, where the map allows, from the places to avoid and the player, in meters.</param>
public sealed class PickupPlaces(MapData map, float cellSize, float tankRoom, float leastDistance)
{
    /// <summary>
    /// A random cell that the player can drive to and that is far enough from the player, the other pickups and
    /// the places to avoid, or the one farthest from them when all are nearer. Null when no cell is free.
    /// </summary>
    /// <param name="enemies">Tanks that are in the player's way.</param>
    /// <param name="pickups">Cells with a pickup. They are not chosen again.</param>
    /// <param name="avoided">Other cells to keep away from, such as where the last pickup was taken.</param>
    public (int Column, int Row)? Choose(
        Vector2 player,
        IReadOnlyCollection<Vector2> enemies,
        IReadOnlyCollection<(int Column, int Row)> pickups,
        IEnumerable<(int Column, int Row)> avoided,
        Random random)
    {
        Vector2[] keepAway = [player, .. pickups.Concat(avoided).Select(CenterOf)];
        var farEnough = new List<(int Column, int Row)>();
        (int Column, int Row)? farthest = null;
        float farthestDistance = 0f;

        foreach ((int Column, int Row) cell in Reachable(player, enemies))
        {
            if (cell == (map.PlayerColumn, map.PlayerRow) || pickups.Contains(cell) || IsNear(cell, player))
            {
                continue;
            }

            float distance = keepAway.Min(place => Vector2.Distance(place, CenterOf(cell)));
            if (distance >= leastDistance)
            {
                farEnough.Add(cell);
            }

            if (farthest is null || distance > farthestDistance)
            {
                farthest = cell;
                farthestDistance = distance;
            }
        }

        return farEnough.Count > 0 ? farEnough[random.Next(farEnough.Count)] : farthest;
    }

    /// <summary>
    /// The cells that the player can reach from middle to middle, which leaves room for a tank everywhere.
    /// Practice targets count as walls even after they are destroyed.
    /// </summary>
    private List<(int Column, int Row)> Reachable(Vector2 player, IReadOnlyCollection<Vector2> enemies)
    {
        (int Column, int Row) start = map.CellAt(player.X, player.Y, cellSize);
        var seen = new HashSet<(int Column, int Row)>(map.Targets) { start };
        var reached = new List<(int Column, int Row)>();
        var toVisit = new Queue<(int Column, int Row)>([start]);
        while (toVisit.TryDequeue(out (int Column, int Row) cell))
        {
            // The player can leave its own cell even with an enemy close by, but nothing is placed there.
            bool isFree = !enemies.Any(enemy => IsNear(cell, enemy));
            if (isFree)
            {
                reached.Add(cell);
            }
            else if (cell != start)
            {
                continue;
            }

            Visit(cell.Column + 1, cell.Row);
            Visit(cell.Column - 1, cell.Row);
            Visit(cell.Column, cell.Row + 1);
            Visit(cell.Column, cell.Row - 1);
        }

        return reached;

        void Visit(int column, int row)
        {
            if (map.IsPassable(column, row) && seen.Add((column, row)))
            {
                toVisit.Enqueue((column, row));
            }
        }
    }

    private bool IsNear((int Column, int Row) cell, Vector2 tank) => Vector2.Distance(CenterOf(cell), tank) < tankRoom;

    private Vector2 CenterOf((int Column, int Row) cell)
    {
        (float x, float z) = map.CenterOf(cell.Column, cell.Row, cellSize);
        return new Vector2(x, z);
    }
}
