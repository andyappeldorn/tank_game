using System;
using System.Collections.Generic;

namespace TankGame.Core;

/// <summary>The maps that are played one after the other. This list is the only place that sets their order.</summary>
public static class MapOrder
{
    private static readonly string[] Maps =
    [
        "res://maps/basic.txt",
        "res://maps/town.txt",
        "res://maps/lanes.txt",
    ];

    public static IReadOnlyList<string> All => Maps;

    public static string First => Maps[0];

    /// <summary>Whether the order starts over after this map. Not for a map that is not in the order.</summary>
    public static bool IsLast(string current) => current == Maps[^1];

    /// <summary>The map after this one. The first follows the last, and also any map that is not in the order.</summary>
    public static string Next(string current) => Maps[(Array.IndexOf(Maps, current) + 1) % Maps.Length];
}
