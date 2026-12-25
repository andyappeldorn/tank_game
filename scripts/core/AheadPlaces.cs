using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace TankGame.Core;

/// <summary>
/// Decides where items appear in a siege: always some way up the route from the player. In positions, X and Y stand
/// for the world's X and Z, with the map centered on the origin.
/// </summary>
/// <param name="mostAhead">How far up the route from the player an item appears at most, in meters.</param>
/// <param name="tankRoom">Distance that the middle of an item keeps from the middle of every enemy, in meters.</param>
/// <param name="leastDistance">Distance between items, in meters.</param>
public sealed class AheadPlaces(SiegeRoute route, float cellSize, float mostAhead, float tankRoom, float leastDistance)
{
    /// <summary>How far up the route from the player an item appears at least, in meters.</summary>
    public const float LeastAhead = 12f;

    /// <summary>An item stays until the player has passed it, or has driven back from it, by this much more, in meters.</summary>
    public const float Slack = 10f;

    /// <summary>The middles of all cells where an item can be. Searched once, because the route is long.</summary>
    private readonly ((int Column, int Row) Cell, Vector2 Middle)[] _places =
        [.. FreeCells(route).Select(cell => (cell, CenterOf(route.Map, cell, cellSize)))];

    /// <summary>
    /// A random cell ahead of the player, away from the enemies and the other items. Null when there is none, as
    /// close to the goal.
    /// </summary>
    /// <param name="enemies">Only asked for when there is room for them to matter, because close to the goal this may
    /// be called every tick.</param>
    /// <param name="items">Cells with an item.</param>
    public (int Column, int Row)? Choose(
        Vector2 player,
        IEnumerable<Vector2> enemies,
        IReadOnlyCollection<(int Column, int Row)> items,
        Random random)
    {
        Vector2[] others = [.. items.Select(cell => CenterOf(route.Map, cell, cellSize))];
        ((int Column, int Row) Cell, Vector2 Middle)[] free =
        [
            .. from place in _places
               let ahead = player.Y - place.Middle.Y
               where ahead >= LeastAhead && ahead <= mostAhead
                   && others.All(other => Vector2.Distance(other, place.Middle) >= leastDistance)
               select place,
        ];
        if (free.Length == 0)
        {
            return null;
        }

        Vector2[] tanks = [.. enemies];
        free = [.. free.Where(place => tanks.All(tank => Vector2.Distance(tank, place.Middle) >= tankRoom))];
        return free.Length > 0 ? free[random.Next(free.Length)].Cell : null;
    }

    /// <summary>Whether an item is so far behind the player, or so far ahead after driving back, that it should move.</summary>
    public bool IsOutOfPlace((int Column, int Row) cell, Vector2 player)
    {
        float ahead = player.Y - CenterOf(route.Map, cell, cellSize).Y;
        return ahead < -Slack || ahead > mostAhead + Slack;
    }

    /// <summary>
    /// The cells before the goal that can be reached without driving over a red strip. Enemies do not cut off a cell,
    /// because they move or can be destroyed. Practice targets do.
    /// </summary>
    private static IEnumerable<(int Column, int Row)> FreeCells(SiegeRoute route)
    {
        (int Column, int Row) start = route.StartOf(0);
        HashSet<(int Column, int Row)> kept = [start, .. route.Checkpoints, .. route.HidingPlaces];
        return SearchRules.ReachableFrom(route.Map, start, route.Strips.Concat(route.Map.Targets).ToHashSet(), int.MaxValue)
            .Where(cell => cell.Row > route.GoalRow && !kept.Contains(cell));
    }

    private static Vector2 CenterOf(MapData map, (int Column, int Row) cell, float cellSize)
    {
        (float x, float z) = map.CenterOf(cell.Column, cell.Row, cellSize);
        return new Vector2(x, z);
    }
}
