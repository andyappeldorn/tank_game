using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace TankGame.Core;

/// <summary>Decides where the enemies of a round start, and where new ones appear during it.</summary>
public static class SpawnRules
{
    /// <summary>A line of sight that comes this close to a wall is blocked, in meters.</summary>
    private const float SightRoom = 0.01f;

    /// <summary>Lines of sight run this far above the ground, in meters, as those of the enemies do.</summary>
    private const float SightHeight = 0.7f;

    /// <summary>How much of the half cell beside its middle a tank fills, as the largest ones do.</summary>
    private const float TankShare = 0.95f;

    /// <summary>Different starts chosen at random, as many as asked for or all there are.</summary>
    public static (int Column, int Row)[] ChooseStarts(
        IReadOnlyList<(int Column, int Row)> starts, int count, Random random)
    {
        (int Column, int Row)[] shuffled = [.. starts];
        random.Shuffle(shuffled);
        return shuffled[..Math.Min(count, shuffled.Length)];
    }

    /// <summary>
    /// A random cell for a new enemy that is far enough from the player and out of its sight. If there is none,
    /// a far enough one in sight, and then the farthest there is. Null when no cell is free.
    /// Other tanks do not cut off a cell, because they move. Practice targets do, even after they are destroyed.
    /// While the player is on a hill or on the cell of a fence or tree, the cells count that can be reached from its start.
    /// </summary>
    /// <param name="player">Where the player is. X and Y stand for the world's X and Z.</param>
    /// <param name="leastDistance">Distance to keep from the player where the map allows, in meters.</param>
    /// <param name="tanks">The room that all tanks, also the player, take up for the middle of the new one.</param>
    public static (int Column, int Row)? ChoosePlace(
        MapData map, float cellSize, Vector2 player, float leastDistance, IReadOnlyCollection<Circle> tanks, Random random)
    {
        (int Column, int Row) start = map.CellAt(player.X, player.Y, cellSize);
        if (!map.IsPassable(start.Column, start.Row))
        {
            // Not the nearest open cell, because that can be a gap that no tank can leave.
            start = (map.PlayerColumn, map.PlayerRow);
        }

        var farEnough = new List<(int Column, int Row)>();
        (int Column, int Row)? farthest = null;
        float farthestDistance = 0f;
        foreach ((int Column, int Row) cell in SearchRules.ReachableFrom(
            map, start, map.Targets.ToHashSet(), int.MaxValue))
        {
            Vector2 place = CenterOf(cell);
            if (tanks.Any(tank => Vector2.Distance(tank.Center, place) < tank.Radius))
            {
                continue;
            }

            float distance = Vector2.Distance(player, place);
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

        if (farEnough.Count == 0)
        {
            return farthest;
        }

        (int Column, int Row)[] shuffled = [.. farEnough];
        random.Shuffle(shuffled);
        foreach ((int Column, int Row) cell in shuffled)
        {
            if (IsHidden(map, cellSize, player, CenterOf(cell)))
            {
                return cell;
            }
        }

        return shuffled[0];

        Vector2 CenterOf((int Column, int Row) cell)
        {
            (float x, float z) = map.CenterOf(cell.Column, cell.Row, cellSize);
            return new Vector2(x, z);
        }
    }

    /// <summary>The direction with the most open cells ahead, as one step from the cell.</summary>
    public static (int Column, int Row) OpenDirection(MapData map, (int Column, int Row) cell)
    {
        (int Column, int Row)[] directions = [(0, -1), (1, 0), (0, 1), (-1, 0)];
        return directions.MaxBy(direction =>
        {
            int open = 0;
            while (map.IsPassable(cell.Column + direction.Column * (open + 1), cell.Row + direction.Row * (open + 1)))
            {
                open++;
            }

            return open;
        });
    }

    /// <summary>Whether walls hide a tank from the player: its middle and both of its sides.</summary>
    /// <param name="ground">Makes it as for the sight of the enemies: hills hide a tank too, but trees and fences do not.</param>
    internal static bool IsHidden(MapData map, float cellSize, Vector2 player, Vector2 place, Terrain? ground = null)
    {
        Vector2 along = Vector2.Normalize(place - player);
        Vector2 side = new Vector2(-along.Y, along.X) * (cellSize / 2f * TankShare);
        return !IsClear(place) && !IsClear(place + side) && !IsClear(place - side);

        bool IsClear(Vector2 point) => ground is null
            ? Clearance.IsClear(map, cellSize, player, point, SightRoom)
            : Clearance.IsClearForShells(map, cellSize, player, point, SightRoom)
                && ground.Strike(EyeAt(player), EyeAt(point)) is null;

        Vector3 EyeAt(Vector2 point) => new(point.X, ground!.HeightAt(point.X, point.Y) + SightHeight, point.Y);
    }
}
