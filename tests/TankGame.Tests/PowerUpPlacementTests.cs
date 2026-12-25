using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TankGame.Core;
using Xunit;

namespace TankGame.Tests;

public class PowerUpPlacementTests
{
    [Theory]
    [MemberData(nameof(MapFilesTests.MapNames), MemberType = typeof(MapFilesTests))]
    public void EveryMapHasRoomForOneOfEachKind(string name)
    {
        MapData map = MapParser.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "maps", name)));
        int kinds = Enum.GetValues<PowerUpKind>().Length;

        for (int seed = 0; seed < 1000; seed++)
        {
            IReadOnlyList<(int Column, int Row)> cells = PowerUpPlacement.ChooseCells(map, kinds, [], new Random(seed));

            Assert.Equal(kinds, cells.Distinct().Count());
            Assert.All(cells, cell => Assert.True(map.IsPassable(cell.Column, cell.Row)));
            Assert.DoesNotContain((map.PlayerColumn, map.PlayerRow), cells);
            Assert.Empty(cells.Intersect(map.Enemies));
            Assert.Empty(cells.Intersect(map.Targets));
        }
    }

    [Theory]
    [InlineData("P.E.T")] // starts and targets are taken, but an enemy start does not block the way
    [InlineData("P.E.#..")] // behind a wall
    [InlineData("P.E.T..")] // behind a target
    [InlineData("P.E.#\n#####\n....#")] // in another room
    public void UsesOnlyFreeCellsThatThePlayerCanReach(string text)
    {
        MapData map = MapParser.Parse(text);

        IReadOnlyList<(int Column, int Row)> cells = PowerUpPlacement.ChooseCells(map, 10, [], new Random(1));

        Assert.Equal([(1, 0), (3, 0)], cells.Order());
    }

    [Fact]
    public void DoesNotReachACellPastACorner()
    {
        Assert.Empty(PowerUpPlacement.ChooseCells(MapParser.Parse("P#\n#."), 1, [], new Random(1)));
    }

    [Fact]
    public void DoesNotUseACellThatIsAlreadyUsed()
    {
        MapData map = MapParser.Parse("P...");

        Assert.Equal([(1, 0), (3, 0)], PowerUpPlacement.ChooseCells(map, 10, [(2, 0)], new Random(1)).Order());
    }

    [Fact]
    public void EveryFreeCellCanBeChosen()
    {
        MapData map = MapParser.Parse("P..\n.E.\n..T");

        IEnumerable<(int, int)> chosen = Enumerable.Range(0, 200)
            .SelectMany(seed => PowerUpPlacement.ChooseCells(map, 1, [], new Random(seed)));

        Assert.Equal(6, chosen.Distinct().Count());
    }
}
