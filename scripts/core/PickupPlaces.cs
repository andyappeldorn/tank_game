using System;
using System.Collections.Generic;
using System.Numerics;

namespace TankGame.Core;

/// <summary>
/// Decides where pickups appear. In positions, X and Y stand for the world's X and Z, with the map
/// centered on the origin. Large maps have thousands of cells, so the search uses one flat array and
/// measures distances only near the places that matter.
/// </summary>
public sealed class PickupPlaces
{
    /// <summary>A wall, a practice target or an enemy, or a cell that the search has already found.</summary>
    private const byte Closed = 1;

    /// <summary>Never chosen: the player's start, another pickup or too near a tank.</summary>
    private const byte Taken = 2;

    /// <summary>Within the least distance of a place to keep away from.</summary>
    private const byte Near = 4;

    private readonly MapData _map;
    private readonly float _cellSize;
    private readonly float _tankRoom;
    private readonly float _leastDistance;

    /// <summary>The length of a row in the arrays, which have one more cell than the map on every side.</summary>
    private readonly int _stride;

    /// <summary>Marks the cells that are closed in every search. The extra cells are closed, so a search never leaves the map.</summary>
    private readonly byte[] _emptyMap;

    /// <summary>The cells that can be reached from the player's start on the empty map.</summary>
    private readonly int[] _reachableFromStart;

    /// <param name="tankRoom">Distance that the middle of a pickup keeps from the middle of every tank, in meters.</param>
    /// <param name="leastDistance">Distance to keep, where the map allows, from the places to avoid and the player, in meters.</param>
    public PickupPlaces(MapData map, float cellSize, float tankRoom, float leastDistance)
    {
        _map = map;
        _cellSize = cellSize;
        _tankRoom = tankRoom;
        _leastDistance = leastDistance;
        _stride = map.Width + 2;
        _emptyMap = new byte[_stride * (map.Height + 2)];
        for (int row = -1; row <= map.Height; row++)
        {
            for (int column = -1; column <= map.Width; column++)
            {
                _emptyMap[IndexOf(column, row)] = map.IsPassable(column, row) ? (byte)0 : Closed;
            }
        }

        // They count as walls even after they are destroyed.
        foreach ((int column, int row) in map.Targets)
        {
            _emptyMap[IndexOf(column, row)] = Closed;
        }

        int[] cells = FindReachable(
            (byte[])_emptyMap.Clone(), IndexOf(map.PlayerColumn, map.PlayerRow), out int reached);
        _reachableFromStart = cells[..reached];
    }

    /// <summary>
    /// A random cell that the player can drive to and that is far enough from the player, the other pickups and
    /// the places to avoid, or the one farthest from them when all are nearer. Null when no cell is free or the
    /// player is outside the map. While the player is on a hill or on the cell of a fence or tree, from which it can
    /// leave in any direction, every cell counts that can be reached from its start.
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
        (int Column, int Row) start = _map.CellAt(player.X, player.Y, _cellSize);
        if (!IsInMap(start))
        {
            return null;
        }

        var marks = (byte[])_emptyMap.Clone();
        var keepAway = new List<Vector2> { player };
        marks[IndexOf(_map.PlayerColumn, _map.PlayerRow)] |= Taken;
        MarkAround(marks, player, _tankRoom, Taken);
        foreach ((int Column, int Row) pickup in pickups)
        {
            keepAway.Add(CenterOf(pickup));
            if (IsInMap(pickup))
            {
                marks[IndexOf(pickup.Column, pickup.Row)] |= Taken;
            }
        }

        foreach ((int Column, int Row) cell in avoided)
        {
            keepAway.Add(CenterOf(cell));
        }

        foreach (Vector2 place in keepAway)
        {
            MarkAround(marks, place, _leastDistance, Near);
        }

        foreach (Vector2 enemy in enemies)
        {
            MarkAround(marks, enemy, _tankRoom, Closed);
            if (Vector2.Distance(CenterOf(start), enemy) < _tankRoom)
            {
                // The player can leave its own cell even with an enemy close by, but nothing is placed there.
                marks[IndexOf(start.Column, start.Row)] |= Taken;
            }
        }

        int reached;
        int[] cells;
        if (_map.IsPassable(start.Column, start.Row))
        {
            cells = FindReachable(marks, IndexOf(start.Column, start.Row), out reached);
        }
        else
        {
            cells = Array.FindAll(_reachableFromStart, cell => (marks[cell] & Closed) == 0);
            reached = cells.Length;
        }

        int farEnough = 0;
        for (int i = 0; i < reached; i++)
        {
            if ((marks[cells[i]] & (Taken | Near)) == 0)
            {
                // Moves the cells to choose from to the front. Without any, all stay for the search below.
                cells[farEnough++] = cells[i];
            }
        }

        return farEnough > 0
            ? CellAt(cells[random.Next(farEnough)])
            : FindFarthest(marks, cells.AsSpan(0, reached), keepAway);
    }

    /// <summary>
    /// The cells that the player can reach from middle to middle, which leaves room for a tank everywhere,
    /// in order of driving distance. The array can be longer than their number.
    /// </summary>
    private int[] FindReachable(byte[] marks, int start, out int reached)
    {
        var cells = new int[marks.Length];
        ReadOnlySpan<int> steps = [1, -1, _stride, -_stride];
        cells[0] = start;
        reached = 1;
        marks[start] |= Closed;
        for (int i = 0; i < reached; i++)
        {
            foreach (int step in steps)
            {
                int next = cells[i] + step;
                if ((marks[next] & Closed) == 0)
                {
                    marks[next] |= Closed;
                    cells[reached++] = next;
                }
            }
        }

        return cells;
    }

    private (int Column, int Row)? FindFarthest(byte[] marks, ReadOnlySpan<int> cells, List<Vector2> keepAway)
    {
        (int Column, int Row)? farthest = null;
        float farthestDistance = 0f;
        foreach (int index in cells)
        {
            if ((marks[index] & Taken) != 0)
            {
                continue;
            }

            Vector2 center = CenterOf(CellAt(index));
            float distance = float.PositiveInfinity;
            foreach (Vector2 place in keepAway)
            {
                distance = MathF.Min(distance, Vector2.Distance(place, center));
            }

            if (farthest is null || distance > farthestDistance)
            {
                farthest = CellAt(index);
                farthestDistance = distance;
            }
        }

        return farthest;
    }

    /// <summary>Marks the cells whose middle is nearer to a place than the given distance.</summary>
    private void MarkAround(byte[] marks, Vector2 place, float distance, byte mark)
    {
        // One cell more on every side, so that rounding cannot leave one out.
        float reach = distance + _cellSize;
        (int left, int top) = NearestInMap(place - new Vector2(reach));
        (int right, int bottom) = NearestInMap(place + new Vector2(reach));
        for (int row = top; row <= bottom; row++)
        {
            for (int column = left; column <= right; column++)
            {
                if (Vector2.Distance(CenterOf((column, row)), place) < distance)
                {
                    marks[IndexOf(column, row)] |= mark;
                }
            }
        }
    }

    private (int Column, int Row) NearestInMap(Vector2 position) => (
        (int)Math.Clamp(position.X / _cellSize + _map.Width / 2f, 0f, _map.Width - 1),
        (int)Math.Clamp(position.Y / _cellSize + _map.Height / 2f, 0f, _map.Height - 1));

    private bool IsInMap((int Column, int Row) cell) =>
        cell.Column >= 0 && cell.Column < _map.Width && cell.Row >= 0 && cell.Row < _map.Height;

    private int IndexOf(int column, int row) => (row + 1) * _stride + column + 1;

    private (int Column, int Row) CellAt(int index) => (index % _stride - 1, index / _stride - 1);

    private Vector2 CenterOf((int Column, int Row) cell)
    {
        (float x, float z) = _map.CenterOf(cell.Column, cell.Row, _cellSize);
        return new Vector2(x, z);
    }
}
