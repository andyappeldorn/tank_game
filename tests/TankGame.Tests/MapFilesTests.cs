using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TankGame.Core;
using Xunit;

namespace TankGame.Tests;

/// <summary>Rules that every file in maps/ must follow.</summary>
public class MapFilesTests
{
    private const float TankRadius = 0.4f; // cells: 0.8 m on a 2 m cell

    private static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "maps");

    public static TheoryData<string> MapNames =>
        new(Directory.GetFiles(Folder, "*.txt").Select(path => Path.GetFileName(path)));

    [Theory]
    [MemberData(nameof(MapNames))]
    public void IsEnclosed(string name)
    {
        MapData map = Load(name);

        for (int column = 0; column < map.Width; column++)
        {
            Assert.Equal(Cell.Wall, map.Cells[column, 0]);
            Assert.Equal(Cell.Wall, map.Cells[column, map.Height - 1]);
        }

        for (int row = 0; row < map.Height; row++)
        {
            Assert.Equal(Cell.Wall, map.Cells[0, row]);
            Assert.Equal(Cell.Wall, map.Cells[map.Width - 1, row]);
        }
    }

    [Theory]
    [MemberData(nameof(MapNames))]
    public void EverythingIsReachableFromTheStart(string name)
    {
        MapData map = Load(name);
        HashSet<(int, int)> reached = Flood(map);

        for (int row = 0; row < map.Height; row++)
        {
            for (int column = 0; column < map.Width; column++)
            {
                if (map.IsPassable(column, row))
                {
                    Assert.Contains((column, row), reached);
                }
            }
        }

        Assert.All(map.Enemies, cell => Assert.Contains(cell, reached));
        Assert.All(map.Targets, cell => Assert.Contains(cell, reached));
    }

    [Theory]
    [MemberData(nameof(MapNames))]
    public void NothingIsInTheLineOfFireAtTheStart(string name)
    {
        MapData map = Load(name);

        Assert.All(map.Enemies.Concat(map.Targets), cell => Assert.False(
            HasClearLine(map, (map.PlayerColumn, map.PlayerRow), cell)));
    }

    [Fact]
    public void ClearLineCheckSeesTheEdgeOfATank()
    {
        // The wall hides the enemy's center but not its side.
        Assert.True(HasClearLine(MapParser.Parse("P....\n...#.\n....E"), (0, 0), (4, 2)));
        Assert.False(HasClearLine(MapParser.Parse("P.#.E"), (0, 0), (4, 0)));
    }

    [Fact]
    public void BasicHasEnemiesAndRangeHasOnlyTargets()
    {
        MapData basic = Load("basic.txt");
        MapData range = Load("range.txt");

        Assert.Equal((3, 0), (basic.Enemies.Count, basic.Targets.Count));
        Assert.Equal((0, 3), (range.Enemies.Count, range.Targets.Count));
    }

    private static MapData Load(string name) => MapParser.Parse(File.ReadAllText(Path.Combine(Folder, name)));

    private static HashSet<(int, int)> Flood(MapData map)
    {
        var reached = new HashSet<(int, int)>();
        var open = new Stack<(int Column, int Row)>([(map.PlayerColumn, map.PlayerRow)]);
        while (open.TryPop(out var cell))
        {
            if (map.IsPassable(cell.Column, cell.Row) && reached.Add(cell))
            {
                open.Push((cell.Column + 1, cell.Row));
                open.Push((cell.Column - 1, cell.Row));
                open.Push((cell.Column, cell.Row + 1));
                open.Push((cell.Column, cell.Row - 1));
            }
        }

        return reached;
    }

    /// <summary>Whether any straight line joins some part of a tank on one cell to some part of a tank on the other.</summary>
    private static bool HasClearLine(MapData map, (int Column, int Row) from, (int Column, int Row) to)
    {
        const int steps = 8;
        float dx = to.Column - from.Column;
        float dz = to.Row - from.Row;
        float length = MathF.Sqrt(dx * dx + dz * dz);
        float sideX = -dz / length * TankRadius;
        float sideZ = dx / length * TankRadius;

        for (int i = -steps; i <= steps; i++)
        {
            for (int j = -steps; j <= steps; j++)
            {
                float a = (float)i / steps;
                float b = (float)j / steps;
                if (IsClear(
                    map,
                    from.Column + 0.5f + sideX * a,
                    from.Row + 0.5f + sideZ * a,
                    to.Column + 0.5f + sideX * b,
                    to.Row + 0.5f + sideZ * b))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool IsClear(MapData map, float x0, float z0, float x1, float z1)
    {
        const int samples = 2000;
        for (int i = 0; i <= samples; i++)
        {
            float t = (float)i / samples;
            if (!map.IsPassable((int)MathF.Floor(x0 + (x1 - x0) * t), (int)MathF.Floor(z0 + (z1 - z0) * t)))
            {
                return false;
            }
        }

        return true;
    }
}
