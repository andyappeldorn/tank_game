using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace TankGame.Core;

/// <summary>Reads what is usable in a saved list of scores, which can be damaged or changed by hand.</summary>
public static class ScoreFile
{
    private const string DateFormat = "yyyy-MM-dd";

    /// <summary>The parts of the text that start with a [section] line, so that a damaged one does not affect the others.</summary>
    public static IReadOnlyList<string> Split(string text)
    {
        var parts = new List<string>();
        foreach (string line in text.Split('\n').Select(line => line.Trim()))
        {
            if (line.StartsWith('['))
            {
                parts.Add(line);
            }
            else if (parts.Count > 0)
            {
                parts[^1] += "\n" + line;
            }
        }

        return parts;
    }

    /// <summary>A saved run, or null when a value is missing or impossible.</summary>
    public static HighScore? Read(long? score, long? level, string? tank, string? date) =>
        score is > 0 and <= int.MaxValue
        && level is > 0 and <= int.MaxValue
        && !string.IsNullOrWhiteSpace(tank) && !tank.Any(char.IsControl)
        && DateTime.TryParseExact(date, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out _)
            ? new HighScore((int)score, (int)level, tank, date!)
            : null;
}
