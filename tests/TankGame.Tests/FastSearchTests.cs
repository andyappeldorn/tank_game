using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TankGame.Core;
using Xunit;

namespace TankGame.Tests;

/// <summary>Compares the searches of the game with <see cref="PlainSearch"/> on every map.</summary>
public class FastSearchTests
{
    /// <summary>The searches that use the shared one are covered through it: they only pick from its list.</summary>
    [Theory]
    [MemberData(nameof(MapFilesTests.MapNames), MemberType = typeof(MapFilesTests))]
    public void GivesTheSameResultsAsThePlainSearch(string name)
    {
        MapData map = MapParser.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "maps", name)));
        (int Column, int Row)[] trees = [.. AllCells(map).Where(cell => map.Cells[cell.Column, cell.Row] == Cell.Tree)];
        int rounds = map.Width * map.Height > 2000 ? 150 : 600;
        for (int seed = 1; seed <= rounds; seed++)
        {
            var random = new Random(seed);
            if (trees.Length > 0 && seed % 3 == 0)
            {
                (int column, int row) = trees[random.Next(trees.Length)];
                map.OpenTree(column, row);
            }

            // Also walls and cells outside the map, which must not matter.
            (int Column, int Row) start = seed % 10 == 0 ? AnyCell(map, random) : OpenCell(map, random);
            (int Column, int Row) target = AnyCell(map, random);
            HashSet<(int Column, int Row)> occupied = Occupied(map, start, random, isStartOccupied: seed % 4 == 0);
            int mostSteps = random.Next(-1, 15);
            float leastCells = random.Next(4) == 0 ? 1000f : random.Next(12);

            Assert.Equal(
                PlainSearch.ReachableFrom(map, start, occupied, mostSteps),
                SearchRules.ReachableFrom(map, start, occupied, mostSteps));
            Assert.Equal(
                PlainSearch.ReachableFrom(map, start, occupied, int.MaxValue),
                SearchRules.ReachableFrom(map, start, occupied, int.MaxValue));
            Assert.Equal(
                PlainSearch.NearestReachable(map, start, target, occupied),
                SearchRules.NearestReachable(map, start, target, occupied));

            var plainRandom = new Random(seed);
            var fastRandom = new Random(seed);
            Assert.Equal(
                PlainSearch.ChooseDestination(map, start, occupied, leastCells, plainRandom),
                PatrolRules.ChooseDestination(map, start, occupied, leastCells, fastRandom));
            Assert.Equal(plainRandom.Next(), fastRandom.Next()); // as many random numbers used
        }
    }

    private static HashSet<(int Column, int Row)> Occupied(
        MapData map, (int Column, int Row) start, Random random, bool isStartOccupied)
    {
        // Close to the start, where they get in the way, and anywhere.
        HashSet<(int Column, int Row)> occupied = [.. Enumerable.Range(0, random.Next(12)).Select(i => i % 2 == 0
            ? (start.Column + random.Next(-3, 4), start.Row + random.Next(-3, 4))
            : AnyCell(map, random))];
        if (isStartOccupied)
        {
            occupied.Add(start);
        }
        else
        {
            occupied.Remove(start);
        }

        return occupied;
    }

    private static (int Column, int Row) AnyCell(MapData map, Random random) =>
        (random.Next(-2, map.Width + 2), random.Next(-2, map.Height + 2));

    private static (int Column, int Row) OpenCell(MapData map, Random random)
    {
        while (true)
        {
            (int column, int row) = AnyCell(map, random);
            if (map.IsPassable(column, row))
            {
                return (column, row);
            }
        }
    }

    private static IEnumerable<(int Column, int Row)> AllCells(MapData map) =>
        from row in Enumerable.Range(0, map.Height)
        from column in Enumerable.Range(0, map.Width)
        select (column, row);
}
