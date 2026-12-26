using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace TankGame.Core;

/// <summary>Decides from where an enemy can fire when another one stands in its line. X and Y stand for the world's X and Z.</summary>
public static class FiringPlaces
{
    /// <summary>Whether one of the tanks is on the straight line to the target.</summary>
    public static bool IsBlocked(Vector2 from, Vector2 target, IEnumerable<Circle> tanks) =>
        tanks.Any(tank => !Clearance.IsClear(from, target, tank));

    /// <summary>
    /// The nearest cell by driving distance with a clear line to the target, or null when there is none.
    /// Shells get past fences and trees, but the way there leads around them.
    /// It is never in the line of another enemy, so that the problem does not move on to that one.
    /// </summary>
    /// <param name="occupied">Cells that a tank cannot drive over because of others.</param>
    /// <param name="mostSteps">How many cells away the place may be, which also limits the work on a large map.</param>
    /// <param name="range">How far the place may be from the target, in meters.</param>
    /// <param name="radius">Radius of the tank that looks for a place.</param>
    /// <param name="room">Room to leave beside a line of fire, in meters, because aim is not exact.</param>
    /// <param name="tanks">The other enemies, where they are or are going to be.</param>
    /// <param name="shooters">Where other enemies fire at the target from.</param>
    /// <param name="passesHills">Whether a shot from a place gets past the hills to the target. Null on a map without hills.</param>
    public static (int Column, int Row)? Choose(
        MapData map,
        float cellSize,
        (int Column, int Row) start,
        Vector2 target,
        IReadOnlySet<(int Column, int Row)> occupied,
        int mostSteps,
        float range,
        float radius,
        float room,
        IReadOnlyList<Circle> tanks,
        IReadOnlyList<Vector2> shooters,
        Func<Vector2, bool>? passesHills = null)
    {
        List<Circle> wideTanks = [.. tanks.Select(tank => tank with { Radius = tank.Radius + room })];
        foreach ((int Column, int Row) cell in SearchRules.ReachableFrom(map, start, occupied, mostSteps))
        {
            (float x, float z) = map.CenterOf(cell.Column, cell.Row, cellSize);
            var place = new Vector2(x, z);
            if (!occupied.Contains(cell)
                && Vector2.Distance(place, target) <= range
                && Clearance.IsClearForShells(map, cellSize, place, target, room)
                && !IsBlocked(place, target, wideTanks)
                && !shooters.Any(shooter => IsBlocked(shooter, target, [new Circle(place, radius + room)]))
                && passesHills?.Invoke(place) != false)
            {
                return cell;
            }
        }

        return null;
    }
}

/// <summary>Notices when an enemy's line of fire has been blocked for so long that it should go somewhere else.</summary>
public sealed class BlockedLineWatch(float patienceSeconds)
{
    // Tick lengths do not add up exactly.
    private const float Tolerance = 0.0001f;

    private float _blocked;

    /// <summary>
    /// Call every tick. Returns true once the line has been blocked without a break for longer than the
    /// patience, and then starts again, so that an enemy with nowhere to go looks again later.
    /// </summary>
    public bool Update(bool isBlocked, float delta)
    {
        _blocked = isBlocked ? _blocked + delta : 0f;
        if (_blocked < patienceSeconds - Tolerance)
        {
            return false;
        }

        _blocked = 0f;
        return true;
    }

    /// <summary>Call after a shot. An enemy that gets to fire has no need to move.</summary>
    public void Restart() => _blocked = 0f;
}
