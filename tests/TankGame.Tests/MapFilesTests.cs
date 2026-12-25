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
    private const int MaxSize = 32; // cells

    /// <summary>The large open map for trying out new objects. It has rules of its own.</summary>
    private const string Proving = "proving.txt";

    private static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "maps");

    public static TheoryData<string> MapNames =>
        new(Directory.GetFiles(Folder, "*.txt").Select(path => Path.GetFileName(path)));

    /// <summary>Every map except the proving map.</summary>
    public static TheoryData<string> NormalMapNames =>
        new(Directory.GetFiles(Folder, "*.txt").Select(path => Path.GetFileName(path)).Where(name => name != Proving));

    /// <summary>Every normal map except the practice range.</summary>
    public static TheoryData<string> CombatMapNames =>
        new(Directory.GetFiles(Folder, "*.txt").Select(path => Path.GetFileName(path))
            .Where(name => name is not ("range.txt" or Proving)));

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
    [MemberData(nameof(NormalMapNames))]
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

    [Theory]
    [MemberData(nameof(CombatMapNames))]
    public void CombatMapHasFiveEnemyStartsAndNoTargets(string name)
    {
        MapData map = Load(name);

        Assert.Equal(5, map.Enemies.Count);
        Assert.Empty(map.Targets);
        Assert.InRange(map.Width, 1, MaxSize);
        Assert.InRange(map.Height, 1, MaxSize);
    }

    [Theory]
    [MemberData(nameof(CombatMapNames))]
    public void CombatMapHasNoNarrowPassages(string name) => Assert.Empty(NarrowCells(Load(name)));

    [Theory]
    [MemberData(nameof(CombatMapNames))]
    public void CombatMapHasTwoWaysIntoEveryArea(string name) => Assert.Empty(Chokepoints(Load(name)));

    [Fact]
    public void NarrowPassageCheckFindsOneCellGapsAndDiagonalSqueezes()
    {
        Assert.Empty(NarrowCells(MapParser.Parse("P....\n.....")));
        Assert.NotEmpty(NarrowCells(MapParser.Parse("P.#..\n.....")));
        // Every open cell is in a 2x2 block here, but the two halves meet only between two wall corners.
        Assert.NotEmpty(NarrowCells(MapParser.Parse("P.##\n...#\n#...\n##..")));
    }

    [Fact]
    public void TwoWaysInCheckFindsAnAreaWithOneEntrance()
    {
        Assert.Empty(Chokepoints(MapParser.Parse("P.....\n......\n..##..\n..##..\n......\n......")));
        Assert.NotEmpty(Chokepoints(MapParser.Parse("P..##...\n........\n........\n...##...")));
    }

    [Theory]
    [InlineData("basic.txt", 3)]
    [InlineData("town.txt", 4)]
    [InlineData("lanes.txt", 5)]
    [InlineData("range.txt", 0)]
    public void HasItsNormalNumberOfEnemies(string name, int expected) => Assert.Equal(expected, Load(name).NormalEnemies);

    /// <summary>In meters. The shortest distances to the player are those the maps were playtested with.</summary>
    [Theory]
    [InlineData("basic.txt", 23f)]
    [InlineData("town.txt", 30f)]
    [InlineData("lanes.txt", 33f)]
    public void EnemiesStartFarFromThePlayerAndEachOther(string name, float leastToPlayer)
    {
        const float leastBetween = 7f;
        MapData map = Load(name);

        foreach ((int index, (int Column, int Row) enemy) in map.Enemies.Index())
        {
            Assert.True(Meters(enemy, (map.PlayerColumn, map.PlayerRow)) >= leastToPlayer, $"{enemy} is near the player");
            Assert.All(map.Enemies.Skip(index + 1), other => Assert.True(
                Meters(enemy, other) >= leastBetween, $"{enemy} is near {other}"));
        }

        static float Meters((int Column, int Row) a, (int Column, int Row) b) =>
            2f * MathF.Sqrt((a.Column - b.Column) * (a.Column - b.Column) + (a.Row - b.Row) * (a.Row - b.Row));
    }

    [Fact]
    public void RangeHasOnlyTargets()
    {
        MapData range = Load("range.txt");
        Assert.Equal((0, 3), (range.Enemies.Count, range.Targets.Count));
    }

    [Fact]
    public void ProvingHasFiveEnemyStartsOutOfSight()
    {
        const float farthestSight = 16f / 2f; // cells: 16 m on a 2 m cell
        MapData map = Load(Proving);

        Assert.Equal((128, 96), (map.Width, map.Height));
        Assert.Equal(5, map.Enemies.Count);
        Assert.Empty(map.Targets);
        Assert.All(map.Enemies, enemy => Assert.True(
            float.Hypot(enemy.Column - map.PlayerColumn, enemy.Row - map.PlayerRow) > farthestSight, $"{enemy} is in sight"));
    }

    /// <summary>Tanks need room to drive past every rock, tree and fence.</summary>
    [Fact]
    public void ProvingHasNoNarrowPassages() => Assert.Empty(NarrowCells(Load(Proving)));

    [Fact]
    public void ProvingHasRocksTreesFencesAndHills()
    {
        MapData map = Load(Proving);
        Cell[] cells = [.. map.Cells.Cast<Cell>()];

        Assert.All([Cell.Rock, Cell.Tree, Cell.Fence, Cell.Hill], cell => Assert.Contains(cell, cells));
    }

    /// <summary>The player and the enemies can drive between the hills, which differ in size.</summary>
    [Fact]
    public void ProvingHasTwoHillsWithFlatGroundBetweenThem()
    {
        MapData map = Load(Proving);

        Assert.Equal([3f, 1.5f], map.Hills.Select(hill => hill.Height));
        Assert.InRange(LastColumn(map.Hills[0]) + 1, 0, FirstColumn(map.Hills[1]) - 6);

        static int FirstColumn(Hill hill) => (int)MathF.Floor(hill.Column + 0.5f - hill.Radius);
        static int LastColumn(Hill hill) => (int)MathF.Ceiling(hill.Column + 0.5f + hill.Radius) - 1;
    }

    /// <summary>The fence has no corner piece, so a corner would look rough.</summary>
    [Fact]
    public void ProvingHasOnlyStraightFences()
    {
        MapData map = Load(Proving);
        var fences = AllCells(map).Where(cell => map.Cells[cell.Column, cell.Row] == Cell.Fence);

        Assert.All(fences, cell => Assert.False(
            map.FenceRunsAlongRow(cell.Column, cell.Row) && map.FenceRunsAlongColumn(cell.Column, cell.Row), $"{cell} is a corner"));
    }

    /// <summary>It is for testing, so only the admin panel offers it. The menu leaves out maps without normal enemies.</summary>
    [Fact]
    public void ProvingIsNotPartOfTheNormalGame()
    {
        Assert.Equal(0, Load(Proving).NormalEnemies);
        Assert.DoesNotContain("res://maps/" + Proving, MapOrder.All);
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

    /// <summary>
    /// Open cells that a route two cells wide from the start does not cover. Such a route moves an open
    /// 2x2 block one cell at a time, so it cannot pass a one-cell gap or squeeze between two wall corners.
    /// </summary>
    private static List<(int Column, int Row)> NarrowCells(MapData map)
    {
        HashSet<(int Column, int Row)> blocks = OpenBlocks(map);
        var covered = new HashSet<(int, int)>();
        foreach ((int column, int row) in FloodBlocks(blocks, BlockAtStart(map, blocks)))
        {
            covered.UnionWith([(column, row), (column + 1, row), (column, row + 1), (column + 1, row + 1)]);
        }

        return [.. AllCells(map).Where(cell => map.IsPassable(cell.Column, cell.Row) && !covered.Contains(cell))];
    }

    /// <summary>Open 2x2 blocks that, when obstructed, cut some other block off from the rest of the map.</summary>
    private static List<(int Column, int Row)> Chokepoints(MapData map)
    {
        HashSet<(int Column, int Row)> blocks = OpenBlocks(map);
        return [.. blocks.Where(obstacle =>
        {
            HashSet<(int Column, int Row)> rest = [.. blocks.Where(block =>
                Math.Abs(block.Column - obstacle.Column) > 1 || Math.Abs(block.Row - obstacle.Row) > 1)];
            return rest.Count > 0 && FloodBlocks(rest, rest.First()).Count < rest.Count;
        })];
    }

    /// <summary>Every open 2x2 block, named by its top left cell.</summary>
    private static HashSet<(int Column, int Row)> OpenBlocks(MapData map) =>
        [.. AllCells(map).Where(cell =>
            map.IsPassable(cell.Column, cell.Row) && map.IsPassable(cell.Column + 1, cell.Row)
            && map.IsPassable(cell.Column, cell.Row + 1) && map.IsPassable(cell.Column + 1, cell.Row + 1))];

    private static (int Column, int Row) BlockAtStart(MapData map, HashSet<(int Column, int Row)> blocks) =>
        blocks.First(block => map.PlayerColumn - block.Column is 0 or 1 && map.PlayerRow - block.Row is 0 or 1);

    private static HashSet<(int Column, int Row)> FloodBlocks(
        HashSet<(int Column, int Row)> blocks, (int Column, int Row) start)
    {
        var reached = new HashSet<(int Column, int Row)>();
        var open = new Stack<(int Column, int Row)>([start]);
        while (open.TryPop(out var block))
        {
            if (blocks.Contains(block) && reached.Add(block))
            {
                open.Push((block.Column + 1, block.Row));
                open.Push((block.Column - 1, block.Row));
                open.Push((block.Column, block.Row + 1));
                open.Push((block.Column, block.Row - 1));
            }
        }

        return reached;
    }

    private static IEnumerable<(int Column, int Row)> AllCells(MapData map) =>
        from row in Enumerable.Range(0, map.Height)
        from column in Enumerable.Range(0, map.Width)
        select (column, row);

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
