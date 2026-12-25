using System;
using System.Collections.Generic;
using System.Linq;

namespace TankGame.Core;

/// <summary>Decides which kind of power-up appears next.</summary>
public static class PowerUpChoice
{
    /// <summary>A random kind, counted from zero, that is not on the map, or any kind when all of them are.</summary>
    public static int Choose(int kinds, IReadOnlyCollection<int> onMap, Random random)
    {
        int[] missing = [.. Enumerable.Range(0, kinds).Except(onMap)];
        return missing.Length > 0 ? missing[random.Next(missing.Length)] : random.Next(kinds);
    }
}
