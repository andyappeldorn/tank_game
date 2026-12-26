using System;
using System.Collections.Generic;
using System.Linq;

namespace TankGame.Core;

/// <summary>Decides which kind of power-up appears next.</summary>
public static class PowerUpChoice
{
    /// <summary>
    /// A random one of the kinds, counted from zero, that are on the map least often. So kinds repeat only when all
    /// are on the map, and then as evenly as possible.
    /// </summary>
    public static int Choose(int kinds, IReadOnlyCollection<int> onMap, Random random)
    {
        int[] counts = [.. Enumerable.Range(0, kinds).Select(kind => onMap.Count(other => other == kind))];
        int least = counts.Min();
        int[] rarest = [.. Enumerable.Range(0, kinds).Where(kind => counts[kind] == least)];
        return rarest[random.Next(rarest.Length)];
    }
}
