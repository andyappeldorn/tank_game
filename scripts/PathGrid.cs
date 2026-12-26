using System;
using System.Collections.Generic;
using Godot;
using TankGame.Core;
using Point = System.Numerics.Vector2;

namespace TankGame;

/// <summary>
/// Finds routes across a map centered on the world's origin, around walls and other tanks.
/// All enemies share one.
/// </summary>
public sealed class PathGrid
{
    /// <summary>Room a moving tank keeps from walls when it skips the middle of its cell, in meters.</summary>
    private const float LeastWallGap = 0.02f;

    /// <summary>The least room beside a line of fire, in meters. With none at all, walls would not count.</summary>
    private const float LeastLineRoom = 0.01f;

    /// <summary>How far away a firing place may be when there is none nearer, in cells driven.</summary>
    private const int FarFiringPlaceCells = 30;

    public MapData Map { get; }

    private readonly float _cellSize;
    private readonly AStarGrid2D _grid;

    public PathGrid(MapData map, float cellSize)
    {
        Map = map;
        _cellSize = cellSize;
        _grid = new AStarGrid2D
        {
            Region = new Rect2I(0, 0, map.Width, map.Height),
            // Diagonal steps past a wall would cut its corner.
            DiagonalMode = AStarGrid2D.DiagonalModeEnum.OnlyIfNoObstacles,
            DefaultComputeHeuristic = AStarGrid2D.Heuristic.Octile,
            DefaultEstimateHeuristic = AStarGrid2D.Heuristic.Octile,
        };
        _grid.Update();
        for (int row = 0; row < map.Height; row++)
        {
            for (int column = 0; column < map.Width; column++)
            {
                _grid.SetPointSolid(new Vector2I(column, row), !map.IsDrivable(column, row));
            }
        }
    }

    /// <summary>
    /// Lets tanks drive where a tree has been felled. Routes planned from now on may lead there. Does nothing
    /// when the cell has no tree.
    /// </summary>
    public void Open(int column, int row)
    {
        if (Map.OpenTree(column, row))
        {
            _grid.SetPointSolid(new Vector2I(column, row), false);
        }
    }

    public (int Column, int Row) CellAt(Point position) => Map.CellAt(position.X, position.Y, _cellSize);

    /// <summary>The cell containing a point, or the nearest drivable one when that cell is not.</summary>
    public (int Column, int Row) OpenCellAt(Point position) => SearchRules.NearestOpen(Map, _cellSize, position);

    /// <summary>The open cells whose middle a tank cannot stand on because of the circles.</summary>
    public HashSet<(int Column, int Row)> CellsWithin(IReadOnlyList<Circle> circles)
    {
        var cells = new HashSet<(int Column, int Row)>();
        foreach (Circle circle in circles)
        {
            var reach = new Point(circle.Radius);
            (int left, int top) = CellAt(circle.Center - reach);
            (int right, int bottom) = CellAt(circle.Center + reach);
            for (int row = top; row <= bottom; row++)
            {
                for (int column = left; column <= right; column++)
                {
                    if (Map.IsDrivable(column, row)
                        && Point.DistanceSquared(CenterOf(column, row), circle.Center) < circle.Radius * circle.Radius)
                    {
                        cells.Add((column, row));
                    }
                }
            }
        }

        return cells;
    }

    /// <summary>
    /// The cell to plan from: the tank's own, or the one it leaves to when it is on a cell that is not passable.
    /// Its own as well when there is no way out. See <see cref="WayOut.Choose"/>.
    /// </summary>
    public (int Column, int Row) StartOf(
        Point from, (int Column, int Row)? destination, float radius, IReadOnlyList<Circle> circles, Func<Point, bool> canDrive)
    {
        (int Column, int Row) own = CellAt(from);
        return Map.IsDrivable(own.Column, own.Row)
            ? own
            : WayOut.Choose(Map, _cellSize, from, radius, CellsWithin(circles), destination, canDrive) ?? own;
    }

    /// <summary>
    /// The points to drive through from a position to the middle of a cell, or null when walls or the
    /// circles leave no way there. From a cell that is not passable, the first point is the middle of an open one.
    /// </summary>
    /// <param name="radius">Radius of the tank that will drive.</param>
    /// <param name="canDrive">Whether the tank can drive straight to a point. Only asked on a cell that is not passable.</param>
    /// <param name="isMoving">Goes straight on instead of first lining up on the middle of its cell, where walls allow.</param>
    public List<Point>? FindRoute(
        Point from, (int Column, int Row) destination, float radius, IReadOnlyList<Circle> circles,
        Func<Point, bool> canDrive, bool isMoving = false)
    {
        (int Column, int Row) start = CellAt(from);
        HashSet<(int Column, int Row)> occupied = CellsWithin(circles);
        if (!Map.IsDrivable(start.Column, start.Row))
        {
            // The way to the open cell stays as it is, because a shorter one could lead through what blocks this cell.
            (int Column, int Row) exit = StartOf(from, destination, radius, circles, canDrive);
            List<Point>? route = exit == start ? null : FindRoute(
                CenterOf(exit.Column, exit.Row), exit, destination, occupied, circles, viaStartCenter: true);
            route?.Insert(0, from);
            return route;
        }

        if (!occupied.Remove(start))
        {
            return FindRoute(from, start, destination, occupied, circles, viaStartCenter: true, isMoving ? radius + LeastWallGap : null);
        }

        // Another tank is on the middle of this cell, so leave without going there. Prefer a neighbor
        // that can be reached without touching a wall or getting too close to a tank, which would only stop this one.
        var avoided = new HashSet<(int Column, int Row)>(occupied);
        for (int row = start.Row - 1; row <= start.Row + 1; row++)
        {
            for (int column = start.Column - 1; column <= start.Column + 1; column++)
            {
                if ((column, row) != start && Map.IsDrivable(column, row)
                    && (!Clearance.IsClear(Map, _cellSize, from, CenterOf(column, row), radius)
                        || FiringPlaces.IsBlocked(from, CenterOf(column, row), circles)))
                {
                    avoided.Add((column, row));
                }
            }
        }

        return FindRoute(from, start, destination, avoided, circles, viaStartCenter: false)
            ?? FindRoute(from, start, destination, occupied, circles, viaStartCenter: false);
    }

    private List<Point>? FindRoute(
        Point from,
        (int Column, int Row) start,
        (int Column, int Row) destination,
        HashSet<(int Column, int Row)> avoided,
        IReadOnlyList<Circle> circles,
        bool viaStartCenter,
        float? roomToSkip = null)
    {
        SetSolid(avoided, true);
        Godot.Collections.Array<Vector2I> cells = _grid.GetIdPath(
            new Vector2I(start.Column, start.Row), new Vector2I(destination.Column, destination.Row));
        SetSolid(avoided, false);

        // Every route makes one of these, and the garbage collector would leave many until the game closes.
        using var cellsToFree = (Godot.Collections.Array)cells;
        if (cells.Count == 0)
        {
            return null;
        }

        // Going to the middle of the start cell first keeps the tank off the walls.
        bool skipsCenter = cells.Count > 1 && (!viaStartCenter || (roomToSkip is { } room
            && Clearance.IsClear(Map, _cellSize, from, CenterOf(cells[1].X, cells[1].Y), room)));
        var points = new List<Point> { from };
        for (int i = skipsCenter ? 1 : 0; i < cells.Count; i++)
        {
            points.Add(CenterOf(cells[i].X, cells[i].Y));
        }

        return Clearance.Straighten(Map, _cellSize, points, circles);
    }

    /// <summary>
    /// Where a tank near the start can go to fire at the target, or null. See <see cref="FiringPlaces.Choose"/>.
    /// Where there is no place with room beside the line of fire, such as around a corner, one without has to do,
    /// which may also be farther away.
    /// </summary>
    /// <param name="start">See <see cref="StartOf"/>.</param>
    /// <param name="circles">The room that all other tanks take up for the middle of this one.</param>
    public (int Column, int Row)? FindFiringPlace(
        (int Column, int Row) start, Point target, IReadOnlyList<Circle> circles, int mostSteps, float range, float radius, float room,
        IReadOnlyList<Circle> tanks, IReadOnlyList<Point> shooters, Func<Point, bool>? passesHills)
    {
        HashSet<(int Column, int Row)> occupied = CellsWithin(circles);
        return Choose(room, mostSteps) ?? Choose(LeastLineRoom, FarFiringPlaceCells);

        (int Column, int Row)? Choose(float beside, int steps) => FiringPlaces.Choose(
            Map, _cellSize, start, target, occupied, steps, range, radius, beside, tanks, shooters, passesHills);
    }

    public Point CenterOf(int column, int row)
    {
        (float x, float z) = Map.CenterOf(column, row, _cellSize);
        return new Point(x, z);
    }

    private void SetSolid(HashSet<(int Column, int Row)> cells, bool solid)
    {
        foreach ((int column, int row) in cells)
        {
            _grid.SetPointSolid(new Vector2I(column, row), solid);
        }
    }
}
