using System;
using System.Collections.Generic;
using System.Numerics;

namespace TankGame.Core;

/// <summary>Something round to keep out of, such as another tank. X and Y stand for the world's X and Z.</summary>
public readonly record struct Circle(Vector2 Center, float Radius);

/// <summary>
/// Checks whether a straight drive leaves enough room. A tank that is already closer than it should be
/// may still leave: only getting closer still counts as blocked.
/// </summary>
public static class Clearance
{
    private const float Tolerance = 0.001f;

    /// <summary>The height of walls and rocks, in meters, as the map builder and the scene of the rock have it.</summary>
    private const float CoverHeight = 1.5f;

    /// <summary>The radius of the round rock on its cell, in meters, as in its scene.</summary>
    private const float RockRadius = 0.95f;

    /// <summary>Whether the middle of a tank may drive from one point to another past the circle.</summary>
    public static bool IsClear(Vector2 from, Vector2 to, Circle circle) =>
        DistanceToSegment(circle.Center, from, to)
            >= Math.Min(circle.Radius, Vector2.Distance(circle.Center, from) - Tolerance);

    /// <summary>
    /// Whether the middle of a tank may drive from one point to another while keeping its distance from
    /// walls. Half a cell is the most a one-cell passage allows.
    /// </summary>
    public static bool IsClear(MapData map, float cellSize, Vector2 from, Vector2 to, float room) =>
        IsClear(map, cellSize, from, to, room, Obstacles.ForTanks);

    /// <summary>
    /// Whether shells can fly from one point to another with room to spare beside everything that stops them.
    /// They get past fences and trees, which a tank cannot drive over. Hills are left out.
    /// At the end of the way less room is enough, because a target may stand close to a rock.
    /// </summary>
    public static bool IsClearForShells(MapData map, float cellSize, Vector2 from, Vector2 to, float room) =>
        IsClear(map, cellSize, from, to, room, Obstacles.ForShells);

    /// <summary>
    /// Whether a drive keeps its distance from walls and rocks. It may lead over other cells that a tank should not be on.
    /// </summary>
    public static bool IsClearOfWalls(MapData map, float cellSize, Vector2 from, Vector2 to, float room) =>
        IsClear(map, cellSize, from, to, room, Obstacles.WallsAndRocks);

    /// <summary>
    /// Whether no wall or rock is in the straight line from one point to another. From a hill it can lead over them.
    /// Heights are above level ground. Hills, fences and trees are left out.
    /// </summary>
    /// <param name="room">A line that comes this close to a wall is blocked, unless it starts there.</param>
    public static bool IsInSight(MapData map, float cellSize, Vector3 from, Vector3 to, float room)
    {
        if (from.Y > CoverHeight && to.Y > CoverHeight)
        {
            return true;
        }

        // Only the part of the line that is lower than walls and rocks matters.
        float share = (CoverHeight - from.Y) / (to.Y - from.Y);
        Vector2 start = new(from.X, from.Z);
        Vector2 low = from.Y > CoverHeight ? Vector2.Lerp(start, new(to.X, to.Z), share) : start;
        Vector2 end = to.Y > CoverHeight ? Vector2.Lerp(start, new(to.X, to.Z), share) : new(to.X, to.Z);

        float half = cellSize / 2f;
        (int fromColumn, int fromRow) = map.CellAt(low.X, low.Y, cellSize);
        (int toColumn, int toRow) = map.CellAt(end.X, end.Y, cellSize);
        for (int row = Math.Min(fromRow, toRow) - 1; row <= Math.Max(fromRow, toRow) + 1; row++)
        {
            for (int column = Math.Min(fromColumn, toColumn) - 1; column <= Math.Max(fromColumn, toColumn) + 1; column++)
            {
                if (!IsWallOrRock(map, column, row))
                {
                    continue;
                }

                (float x, float z) = map.CenterOf(column, row, cellSize);
                var center = new Vector2(x, z);
                bool isRock = column >= 0 && column < map.Width && row >= 0 && row < map.Height && map.Cells[column, row] == Cell.Rock;
                bool blocks = isRock
                    ? DistanceToSegment(center, low, end) < RockRadius
                    : DistanceToSquare(center, half, low, end)
                        < Math.Min(room, DistanceToSquare(center, half, start, start)) - Tolerance;
                if (blocks)
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>Whether the cell is filled up, so that no part of a tank fits in. True outside the map.</summary>
    internal static bool IsWallOrRock(MapData map, int column, int row) =>
        column < 0 || column >= map.Width || row < 0 || row >= map.Height || map.Cells[column, row] is Cell.Wall or Cell.Rock;

    private enum Obstacles
    {
        ForTanks,
        ForShells,
        WallsAndRocks,
    }

    private static bool IsClear(MapData map, float cellSize, Vector2 from, Vector2 to, float room, Obstacles obstacles)
    {
        float half = cellSize / 2f;
        (int fromColumn, int fromRow) = map.CellAt(from.X, from.Y, cellSize);
        (int toColumn, int toRow) = map.CellAt(to.X, to.Y, cellSize);
        for (int row = Math.Min(fromRow, toRow) - 1; row <= Math.Max(fromRow, toRow) + 1; row++)
        {
            for (int column = Math.Min(fromColumn, toColumn) - 1; column <= Math.Max(fromColumn, toColumn) + 1; column++)
            {
                bool isOpen = obstacles switch
                {
                    Obstacles.ForTanks => map.IsPassable(column, row),
                    Obstacles.ForShells => !map.StopsShells(column, row),
                    _ => !IsWallOrRock(map, column, row),
                };
                if (isOpen)
                {
                    continue;
                }

                (float x, float z) = map.CenterOf(column, row, cellSize);
                var center = new Vector2(x, z);
                float least = Math.Min(room, DistanceToSquare(center, half, from, from));
                if (obstacles == Obstacles.ForShells)
                {
                    least = Math.Min(least, DistanceToSquare(center, half, to, to));
                }

                if (DistanceToSquare(center, half, from, to) < least - Tolerance)
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>
    /// Replaces the steps from cell to cell with the longest straight drives that keep half a
    /// cell from walls, which suits every type of tank, and clear of circles. The first and last points stay.
    /// </summary>
    public static List<Vector2> Straighten(
        MapData map, float cellSize, IReadOnlyList<Vector2> points, IReadOnlyList<Circle> circles)
    {
        var route = new List<Vector2> { points[0] };
        int at = 0;
        while (at < points.Count - 1)
        {
            int next = points.Count - 1;
            while (next > at + 1 && !IsClearOfAll(points[at], points[next]))
            {
                next--;
            }

            route.Add(points[next]);
            at = next;
        }

        return route;

        bool IsClearOfAll(Vector2 from, Vector2 to)
        {
            foreach (Circle circle in circles)
            {
                if (!IsClear(from, to, circle))
                {
                    return false;
                }
            }

            return IsClear(map, cellSize, from, to, cellSize / 2f);
        }
    }

    private static float DistanceToSegment(Vector2 point, Vector2 from, Vector2 to)
    {
        Vector2 along = to - from;
        float lengthSquared = along.LengthSquared();
        float share = lengthSquared > 0f ? Math.Clamp(Vector2.Dot(point - from, along) / lengthSquared, 0f, 1f) : 0f;
        return Vector2.Distance(point, from + along * share);
    }

    /// <summary>Distance between a segment and an upright square, zero where they overlap.</summary>
    private static float DistanceToSquare(Vector2 center, float half, Vector2 from, Vector2 to)
    {
        if (Crosses(from - center, to - center, half))
        {
            return 0f;
        }

        // Without an overlap, the closest pair includes an end of the segment or a corner of the square.
        float distance = Math.Min(DistanceFromPoint(from), DistanceFromPoint(to));
        foreach (Vector2 corner in (ReadOnlySpan<Vector2>)[new(-half, -half), new(half, -half), new(-half, half), new(half, half)])
        {
            distance = Math.Min(distance, DistanceToSegment(center + corner, from, to));
        }

        return distance;

        float DistanceFromPoint(Vector2 point) =>
            Vector2.Max(Vector2.Abs(point - center) - new Vector2(half), Vector2.Zero).Length();
    }

    /// <summary>Whether a segment passes through a square centered on the origin.</summary>
    private static bool Crosses(Vector2 from, Vector2 to, float half)
    {
        float enter = 0f;
        float leave = 1f;
        return Clip(from.X, to.X - from.X) && Clip(from.Y, to.Y - from.Y);

        bool Clip(float start, float change)
        {
            if (change == 0f)
            {
                return Math.Abs(start) <= half;
            }

            float a = (-half - start) / change;
            float b = (half - start) / change;
            enter = Math.Max(enter, Math.Min(a, b));
            leave = Math.Min(leave, Math.Max(a, b));
            return enter <= leave;
        }
    }
}
