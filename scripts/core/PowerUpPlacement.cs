using System;
using System.Collections.Generic;
using System.Linq;

namespace TankGame.Core;

public enum PowerUpKind
{
    Speed,
    Shield,
    Power,
    FireRate,
}

/// <summary>Chooses where power-ups lie on a map.</summary>
public static class PowerUpPlacement
{
    /// <summary>
    /// Different random ground cells that the player can drive to. Never a start, a target or a cell that is
    /// already used. Gives fewer than asked for when the map has too little room.
    /// </summary>
    public static IReadOnlyList<(int Column, int Row)> ChooseCells(
        MapData map, int count, IEnumerable<(int Column, int Row)> used, Random random)
    {
        (int Column, int Row)[] cells = [.. FreeCells(map).Except(used)];
        random.Shuffle(cells);
        return cells[..Math.Min(count, cells.Length)];
    }

    /// <summary>Targets block the way, because they stand there until they are destroyed.</summary>
    private static HashSet<(int Column, int Row)> FreeCells(MapData map)
    {
        var targets = new HashSet<(int Column, int Row)>(map.Targets);
        var reached = new HashSet<(int Column, int Row)>();
        var open = new Stack<(int Column, int Row)>([(map.PlayerColumn, map.PlayerRow)]);
        while (open.TryPop(out (int Column, int Row) cell))
        {
            if (map.IsPassable(cell.Column, cell.Row) && !targets.Contains(cell) && reached.Add(cell))
            {
                open.Push((cell.Column + 1, cell.Row));
                open.Push((cell.Column - 1, cell.Row));
                open.Push((cell.Column, cell.Row + 1));
                open.Push((cell.Column, cell.Row - 1));
            }
        }

        reached.Remove((map.PlayerColumn, map.PlayerRow));
        reached.ExceptWith(map.Enemies);
        return reached;
    }
}
