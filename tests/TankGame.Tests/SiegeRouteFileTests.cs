using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using TankGame.Core;
using Xunit;

namespace TankGame.Tests;

/// <summary>Rules that the real route of the siege must follow. The red strips count as closed wherever a way is checked.</summary>
public class SiegeRouteFileTests
{
    private const float CellSize = 2f;
    private const int SectionRows = 64;
    private const int FirstOpenColumn = 2;
    private const int LastOpenColumn = 15;

    /// <summary>How far a hiding place is from a start at least, in rows. 36 m.</summary>
    private const int CalmRows = 18;

    /// <summary>The longest straight view between the strips, in rows. 60 m.</summary>
    private const int LongestViewRows = 30;

    /// <summary>The largest corner that something in the way may cut off, in places for a block of 2x2 cells.</summary>
    private const int CornerBlocks = 12;

    /// <summary>How high above flat ground the enemies look, in meters.</summary>
    private const float SightHeight = 0.7f;

    /// <summary>Half the width of the widest tank, in meters.</summary>
    private const float TankHalfWidth = 0.95f;

    private static readonly SiegeRoute Route = SiegeRoute.Parse(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "maps", "siege", "route.txt")));

    private static readonly MapData Map = Route.Map;

    private static readonly Terrain Ground = Map.TerrainFor(CellSize);

    [Fact]
    public void HasItsSizeAndIsEnclosed()
    {
        Assert.Equal((18, 5 * SectionRows), (Map.Width, Map.Height));
        for (int column = 0; column < Map.Width; column++)
        {
            Assert.False(Map.IsPassable(column, 0));
            Assert.False(Map.IsPassable(column, Map.Height - 1));
        }

        for (int row = 0; row < Map.Height; row++)
        {
            Assert.False(Map.IsPassable(0, row));
            Assert.False(Map.IsPassable(Map.Width - 1, row));
        }
    }

    [Fact]
    public void StripsRunAlongBothSidesWithoutAGap()
    {
        IEnumerable<(int, int)> expected = Enumerable.Range(1, Map.Height - 2)
            .SelectMany(row => ((int, int)[])[(1, row), (Map.Width - 2, row)]);
        Assert.Equal(expected.Order(), Route.Strips.Order());
    }

    [Fact]
    public void HasFiveSectionsOfTheSameLengthAndTheGoalAtTheTop()
    {
        Assert.Equal([255, 191, 127, 63], Route.Checkpoints.Select(checkpoint => checkpoint.Row));
        Assert.InRange(Map.PlayerRow, Map.Height - 6, Map.Height - 2);
        Assert.InRange(Route.GoalRow, 1, 5);
        for (int column = FirstOpenColumn; column <= LastOpenColumn; column++)
        {
            Assert.True(Map.IsPassable(column, Route.GoalRow));
            Assert.All(Route.Checkpoints, checkpoint => Assert.True(Map.IsPassable(column, checkpoint.Row)));
        }
    }

    [Fact]
    public void EveryOpenCellCanBeReached()
    {
        var reached = new HashSet<(int, int)>();
        var open = new Stack<(int Column, int Row)>([(Map.PlayerColumn, Map.PlayerRow)]);
        while (open.TryPop(out (int Column, int Row) cell))
        {
            if (IsOpen(cell.Column, cell.Row) && reached.Add(cell))
            {
                open.Push((cell.Column + 1, cell.Row));
                open.Push((cell.Column - 1, cell.Row));
                open.Push((cell.Column, cell.Row + 1));
                open.Push((cell.Column, cell.Row - 1));
            }
        }

        AssertNone(OpenCells().Where(cell => !reached.Contains(cell)));
    }

    /// <summary>So there is a way two cells wide from the start to the goal and to every other place.</summary>
    [Fact]
    public void HasNoNarrowPlaces()
    {
        bool[,] blocks = OpenBlocks();
        bool[,] reached = Flood(blocks, (Map.PlayerColumn, Map.PlayerRow));
        AssertNone(OpenCells().Where(cell =>
            !reached[cell.Column, cell.Row] && !reached[cell.Column - 1, cell.Row]
            && !reached[cell.Column, cell.Row - 1] && !reached[cell.Column - 1, cell.Row - 1]));
    }

    /// <summary>
    /// Something two cells wide in the way, such as a tank, never closes the route wherever it is. It cuts off no more
    /// than a corner behind it.
    /// </summary>
    [Fact]
    public void HasTwoWaysPastEveryPlace()
    {
        var cutting = new List<(int, int)>();
        foreach ((int column, int row) in OpenCells())
        {
            bool[,] blocks = OpenBlocks();
            if (!blocks[column, row])
            {
                continue;
            }

            for (int c = column - 1; c <= column + 1; c++)
            {
                for (int r = row - 1; r <= row + 1; r++)
                {
                    blocks[c, r] = false;
                }
            }

            if (Count(blocks) - Count(Flood(blocks, LargestAreaCell(blocks))) > CornerBlocks)
            {
                cutting.Add((column, row));
            }
        }

        AssertNone(cutting);

        static int Count(bool[,] cells) => cells.Cast<bool>().Count(cell => cell);

        // Either end of the route belongs to the large area, unless the obstacle closes the route or is right there.
        static (int, int) LargestAreaCell(bool[,] blocks) => blocks[FirstOpenColumn, 1] ? (FirstOpenColumn, 1) : (LastOpenColumn - 1, 1);
    }

    [Fact]
    public void EverySectionHasEnoughHidingPlacesOnBothSidesAndAlongItsLength()
    {
        for (int section = 0; section < Route.Sections; section++)
        {
            (int Column, int Row)[] places = [.. Route.HidingPlacesIn(section)];
            Assert.InRange(places.Length, 6, 10);
            Assert.True(places.Count(place => place.Column <= 8) >= 2, $"Section {section} has too few on the left");
            Assert.True(places.Count(place => place.Column >= 9) >= 2, $"Section {section} has too few on the right");
            Assert.True(places.Max(place => place.Row) - places.Min(place => place.Row) >= SectionRows / 2);
        }
    }

    /// <summary>The player can drive over a hill, but enemies need the way around it, and a strip must stay flat.</summary>
    [Fact]
    public void HillsStandBetweenTheStripsAndSomeHideAnEnemy()
    {
        Assert.InRange(Map.Hills.Count, 3, 8);
        Assert.All(Route.Strips, strip => Assert.False(Map.IsHill(strip.Column, strip.Row)));
        Assert.InRange(Route.HidingPlaces.Count(place => Map.IsHill(place.Column, place.Row + 1)), 2, 8);
    }

    [Fact]
    public void HidingPlacesKeepAwayFromTheStrips() =>
        AssertNone(Route.HidingPlaces.Where(place => place.Column is <= FirstOpenColumn or >= LastOpenColumn));

    [Fact]
    public void HidingPlacesHaveCoverInFrontAndRoomToLeaveOnBothSides() =>
        AssertNone(Route.HidingPlaces.Where(place => !(
            (Map.StopsShells(place.Column, place.Row + 1) || Map.IsHill(place.Column, place.Row + 1))
            && IsOpen(place.Column - 1, place.Row) && IsOpen(place.Column + 1, place.Row)
            && IsOpen(place.Column, place.Row - 1))));

    /// <summary>From everywhere across the route, also from the strips, 16 to 24 m before the place.</summary>
    [Fact]
    public void HidingPlacesCannotBeSeenByAPlayerWhoComesNear()
    {
        var seen = new List<string>();
        foreach ((int Column, int Row) place in Route.HidingPlaces)
        {
            for (int row = place.Row + 8; row <= Math.Min(place.Row + 12, Map.Height - 2); row++)
            {
                for (int column = 1; column < Map.Width - 1; column++)
                {
                    if (Map.IsPassable(column, row) && !IsHidden((column, row), place))
                    {
                        seen.Add($"{place} from {(column, row)}");
                    }
                }
            }
        }

        AssertNone(seen);
    }

    /// <summary>The start of the first section, and each checkpoint. Enemies of earlier sections are gone by then.</summary>
    [Fact]
    public void NobodyHidesNearAStart()
    {
        for (int section = 0; section < Route.Sections; section++)
        {
            (int Column, int Row) start = Route.StartOf(section);
            AssertNone(Route.HidingPlacesIn(section).Where(place => start.Row - place.Row < CalmRows));
            AssertNone(Route.HidingPlaces.Where(place => Route.SectionAt(place.Row) >= section
                && Vector2.Distance(CenterOf(start), CenterOf(place)) < 2 * CalmRows * CellSize && !IsHidden(start, place)));

            // Room to drive off in every direction.
            for (int row = start.Row - 2; row <= start.Row + 1; row++)
            {
                Assert.True(IsOpen(start.Column - 1, row) && IsOpen(start.Column, row) && IsOpen(start.Column + 1, row));
            }
        }
    }

    /// <summary>The strips themselves are free along the whole route, so a view along them is not counted.</summary>
    [Fact]
    public void NoViewAlongTheRouteIsTooLong()
    {
        var views = new List<string>();
        for (int row = LongestViewRows + 1; row < Map.Height; row++)
        {
            for (int from = FirstOpenColumn; from <= LastOpenColumn; from++)
            {
                for (int to = FirstOpenColumn; to <= LastOpenColumn; to++)
                {
                    if (IsOpen(from, row) && IsOpen(to, row - LongestViewRows)
                        && IsClear(CenterOf((from, row)), CenterOf((to, row - LongestViewRows))))
                    {
                        views.Add($"{(from, row)} to {(to, row - LongestViewRows)}");
                    }
                }
            }
        }

        AssertNone(views);
    }

    /// <summary>Names all that is wrong, where Assert.Empty shows only the first few.</summary>
    private static void AssertNone<T>(IEnumerable<T> wrong)
    {
        T[] all = [.. wrong];
        Assert.True(all.Length == 0, $"{all.Length} wrong: {string.Join(" ", all)}");
    }

    private static bool IsOpen(int column, int row) => Map.IsPassable(column, row) && !Route.IsStrip(column, row);

    private static IEnumerable<(int Column, int Row)> OpenCells() =>
        from row in Enumerable.Range(0, Map.Height)
        from column in Enumerable.Range(0, Map.Width)
        where IsOpen(column, row)
        select (column, row);

    /// <summary>Every open 2x2 block, named by its top left cell.</summary>
    private static bool[,] OpenBlocks()
    {
        var blocks = new bool[Map.Width, Map.Height];
        foreach ((int column, int row) in OpenCells())
        {
            blocks[column, row] = IsOpen(column + 1, row) && IsOpen(column, row + 1) && IsOpen(column + 1, row + 1);
        }

        return blocks;
    }

    private static bool[,] Flood(bool[,] blocks, (int Column, int Row) start)
    {
        var reached = new bool[Map.Width, Map.Height];
        var open = new Stack<(int Column, int Row)>([start]);
        while (open.TryPop(out (int Column, int Row) block))
        {
            if (blocks[block.Column, block.Row] && !reached[block.Column, block.Row])
            {
                reached[block.Column, block.Row] = true;
                open.Push((block.Column + 1, block.Row));
                open.Push((block.Column - 1, block.Row));
                open.Push((block.Column, block.Row + 1));
                open.Push((block.Column, block.Row - 1));
            }
        }

        return reached;
    }

    /// <summary>Whether walls, rocks and hills hide a tank: its middle and both of its sides.</summary>
    private static bool IsHidden((int Column, int Row) viewer, (int Column, int Row) tank)
    {
        Vector2 from = CenterOf(viewer);
        Vector2 to = CenterOf(tank);
        Vector2 along = Vector2.Normalize(to - from);
        Vector2 side = new Vector2(-along.Y, along.X) * TankHalfWidth;
        return !IsClear(from, to) && !IsClear(from, to + side) && !IsClear(from, to - side);
    }

    /// <summary>Hills block the view, but trees and fences hide nothing.</summary>
    private static bool IsClear(Vector2 from, Vector2 to) =>
        Clearance.IsClearForShells(Map, CellSize, from, to, 0.01f)
        && Ground.Strike(new Vector3(from.X, SightHeight, from.Y), new Vector3(to.X, SightHeight, to.Y)) is null;

    private static Vector2 CenterOf((int Column, int Row) cell)
    {
        (float x, float z) = Map.CenterOf(cell.Column, cell.Row, CellSize);
        return new Vector2(x, z);
    }
}
