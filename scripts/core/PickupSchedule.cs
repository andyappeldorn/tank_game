using System;
using System.Collections.Generic;
using System.Linq;

namespace TankGame.Core;

/// <summary>
/// Decides when pickups appear. Each has a number, counted from zero, that its replacements keep.
/// All are due at the start, and again the return time after they are taken.
/// </summary>
/// <param name="returnSeconds">Asked every time a pickup is taken. A later change does not touch a wait that has begun.</param>
public sealed class PickupSchedule(int count, Func<double> returnSeconds)
{
    // Tick lengths do not add up exactly, so a tiny remainder counts as due.
    private const double Tolerance = 1e-6;

    /// <summary>Seconds until each pickup is due, negative once it is late, or null while it is on the map.</summary>
    private readonly double?[] _waits = [.. Enumerable.Repeat<double?>(0d, count)];

    public PickupSchedule(int count, double returnSeconds)
        : this(count, () => returnSeconds)
    {
    }

    /// <summary>
    /// How many pickups a map gets: the normal count up to the normal size, and above it as many more as the map
    /// is larger, up to the most. Sizes are in cells.
    /// </summary>
    public static int CountFor(int mapCells, int normalMapCells, int count, int most) =>
        mapCells <= normalMapCells ? count : Math.Max(count, Math.Min(most, count * mapCells / normalMapCells));

    public void Advance(double seconds)
    {
        for (int number = 0; number < _waits.Length; number++)
        {
            _waits[number] -= seconds;
        }
    }

    /// <summary>The pickups to place now, the most overdue first. They stay due until placed, so a full map only delays them.</summary>
    public IReadOnlyList<int> Due() =>
        [.. Enumerable.Range(0, _waits.Length).Where(number => _waits[number] <= Tolerance).OrderBy(number => _waits[number])];

    public void Placed(int number) => _waits[number] = null;

    public void Taken(int number) => _waits[number] = returnSeconds();

    /// <summary>Makes a pickup due at once, without waiting for the return time.</summary>
    public void Removed(int number) => _waits[number] = 0d;
}
