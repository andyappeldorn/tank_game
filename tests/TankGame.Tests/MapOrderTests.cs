using System;
using System.IO;
using System.Linq;
using TankGame.Core;
using Xunit;

namespace TankGame.Tests;

public class MapOrderTests
{
    private const string Folder = "res://maps/";

    public static TheoryData<string> Maps => new(MapOrder.All);

    [Theory]
    [MemberData(nameof(Maps))]
    public void EveryMapExistsAndCanBeWon(string path)
    {
        Assert.StartsWith(Folder, path);
        string file = Path.Combine(AppContext.BaseDirectory, "maps", path[Folder.Length..]);

        Assert.True(File.Exists(file), $"{path} does not exist");
        Assert.NotEmpty(MapParser.Parse(File.ReadAllText(file)).Enemies);
    }

    [Fact]
    public void NoMapIsListedTwice() => Assert.Equal(MapOrder.All.Distinct(), MapOrder.All);

    [Fact]
    public void NextGoesThroughAllMapsAndStartsOver()
    {
        string map = MapOrder.First;
        foreach (string expected in MapOrder.All)
        {
            Assert.Equal(expected, map);
            map = MapOrder.Next(map);
        }

        Assert.Equal(MapOrder.First, map);
    }

    [Fact]
    public void OnlyTheMapBeforeTheFirstIsLast() =>
        Assert.Equal([MapOrder.All[^1]], MapOrder.All.Append("res://maps/range.txt").Append("").Where(MapOrder.IsLast));

    [Theory]
    [InlineData("res://maps/range.txt")]
    [InlineData("res://maps/not_a_map.txt")]
    [InlineData("")]
    public void AMapOutsideTheOrderIsFollowedByTheFirst(string path) =>
        Assert.Equal(MapOrder.First, MapOrder.Next(path));
}
