using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace TankGame.Core;

/// <summary>Decides where a hiding enemy looks, fires from and takes cover. X and Y stand for the world's X and Z.</summary>
public static class AmbushPlaces
{
    /// <summary>One of this many nearest places is chosen, so that the enemy is not always at the same one.</summary>
    private const int Choices = 4;

    /// <summary>How many cells from cover a firing place is, so that the enemy only leans out of it.</summary>
    private const int CoverCells = 2;

    /// <summary>The enemy does not go nearer to the player than this if it can help it, in meters.</summary>
    private const float LeastDistance = 5f;

    /// <summary>
    /// The map as one hiding enemy may drive on it: red strips and all cells too far from its hiding place count as
    /// walls. The hiding place itself stays open. Trees near by stay trees, so that they can be felled.
    /// </summary>
    public static MapData Surroundings(SiegeRoute route, float cellSize, (int Column, int Row) home, float mostMeters)
    {
        MapData map = route.Map;
        Vector2 center = CenterOf(map, cellSize, home);
        var cells = new Cell[map.Width, map.Height];
        for (int row = 0; row < map.Height; row++)
        {
            for (int column = 0; column < map.Width; column++)
            {
                bool isNear = !route.IsStrip(column, row)
                    && Vector2.Distance(CenterOf(map, cellSize, (column, row)), center) <= mostMeters;
                cells[column, row] = (column, row) == home ? Cell.Ground : isNear ? map.Cells[column, row] : Cell.Wall;
            }
        }

        return map with { Cells = cells };
    }

    /// <summary>
    /// The point that a hidden enemy looks at: down the route, or past the nearest end of the wall or hill that it hides behind.
    /// </summary>
    /// <param name="map">The map without the red strips, because the player seldom comes from there.</param>
    public static Vector2 WatchPoint(MapData map, float cellSize, (int Column, int Row) home)
    {
        (int column, int row) = home;
        if (IsOpenDown(column))
        {
            return CenterOf(map, cellSize, (column, row + 1));
        }

        // Of two ends at the same distance, the one toward the middle has more to see.
        int inward = column < map.Width / 2 ? 1 : -1;
        bool[] isCut = [false, false];
        for (int step = 1; step < map.Width; step++)
        {
            for (int side = 0; side < 2; side++)
            {
                int beside = column + (side == 0 ? inward : -inward) * step;
                isCut[side] |= Blocks(beside, row);
                if (!isCut[side] && IsOpenDown(beside))
                {
                    // All that shows past the corner is above the line to its lower cell.
                    return (CenterOf(map, cellSize, (beside, row)) + CenterOf(map, cellSize, (beside, row + 1))) / 2f;
                }
            }
        }

        return CenterOf(map, cellSize, (column, row + 1));

        bool IsOpenDown(int at) => !Blocks(at, row + 1) && !Blocks(at, row + 2);

        bool Blocks(int atColumn, int atRow) => map.StopsShells(atColumn, atRow) || map.IsHill(atColumn, atRow);
    }

    /// <summary>
    /// A cell with a clear line to the player, close to cover where there is any. Null when there is none.
    /// </summary>
    /// <param name="map">The whole map, for the lines of sight.</param>
    /// <param name="ground">The hills of the map, for the same.</param>
    /// <param name="passesHills">Whether a shot from a place gets past the hills to the player.</param>
    /// <param name="reachable">Where the enemy can drive, nearest first.</param>
    /// <param name="range">How far the enemy fires, in meters.</param>
    /// <param name="room">Room to leave beside the line of fire, in meters, because aim is not exact.</param>
    /// <param name="others">The other enemies, where they are and where they are going.</param>
    /// <param name="last">The place it fired from before, which it only uses again when there is no other.</param>
    public static (int Column, int Row)? ChooseFiringPlace(
        MapData map,
        float cellSize,
        Terrain ground,
        Func<Vector2, bool> passesHills,
        IReadOnlyList<(int Column, int Row)> reachable,
        Vector2 player,
        float range,
        float room,
        IReadOnlyList<Circle> others,
        (int Column, int Row)? last,
        Random random)
    {
        Circle[] wide = [.. others.Select(other => other with { Radius = other.Radius + room })];
        List<(int Column, int Row)> clear =
        [
            .. reachable.Where(cell =>
            {
                Vector2 place = CenterOf(map, cellSize, cell);
                return Vector2.Distance(place, player) <= range
                    && Clearance.IsClearForShells(map, cellSize, place, player, room)
                    && !FiringPlaces.IsBlocked(place, player, wide)
                    && passesHills(place);
            }),
        ];
        if (last is { } before && clear.Remove(before) && clear.Count == 0)
        {
            return before;
        }

        var hidden = new Dictionary<(int Column, int Row), bool>();
        return Pick(clear.Where(cell => IsFarEnough(cell) && IsBesideCover(cell)))
            ?? Pick(clear.Where(IsFarEnough))
            ?? Pick(clear);

        (int Column, int Row)? Pick(IEnumerable<(int Column, int Row)> cells) => PickNear(cells, random);

        bool IsFarEnough((int Column, int Row) cell) =>
            Vector2.Distance(CenterOf(map, cellSize, cell), player) >= LeastDistance;

        bool IsBesideCover((int Column, int Row) cell) => reachable.Any(other =>
            Math.Abs(other.Column - cell.Column) + Math.Abs(other.Row - cell.Row) <= CoverCells && IsHiddenCell(other));

        bool IsHiddenCell((int Column, int Row) cell)
        {
            if (!hidden.TryGetValue(cell, out bool isHidden))
            {
                isHidden = SpawnRules.IsHidden(map, cellSize, player, CenterOf(map, cellSize, cell), ground);
                hidden.Add(cell, isHidden);
            }

            return isHidden;
        }
    }

    /// <summary>A cell near by that the player does not see. Null when there is none.</summary>
    /// <param name="reachable">Where the enemy can drive, nearest first.</param>
    /// <param name="ground">The hills of the map.</param>
    public static (int Column, int Row)? ChooseCover(
        MapData map, float cellSize, Terrain ground, IReadOnlyList<(int Column, int Row)> reachable, Vector2 player, Random random) =>
        PickNear(reachable.Where(cell => SpawnRules.IsHidden(
            map, cellSize, player, CenterOf(map, cellSize, cell), ground)), random);

    private static (int Column, int Row)? PickNear(IEnumerable<(int Column, int Row)> cells, Random random)
    {
        (int Column, int Row)[] nearest = [.. cells.Take(Choices)];
        return nearest.Length > 0 ? nearest[random.Next(nearest.Length)] : null;
    }

    private static Vector2 CenterOf(MapData map, float cellSize, (int Column, int Row) cell)
    {
        (float x, float z) = map.CenterOf(cell.Column, cell.Row, cellSize);
        return new Vector2(x, z);
    }
}
