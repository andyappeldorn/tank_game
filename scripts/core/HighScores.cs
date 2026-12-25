using System.Collections.Generic;
using System.Linq;

namespace TankGame.Core;

/// <summary>A finished survival run.</summary>
/// <param name="Tank">The name of the player's tank.</param>
/// <param name="Date">The day it was played, as year-month-day.</param>
public sealed record HighScore(int Score, int Level, string Tank, string Date);

/// <summary>The best survival runs, best first.</summary>
public sealed class HighScores
{
    public const int Most = 5;

    private readonly List<HighScore> _all = [];

    public HighScores(IEnumerable<HighScore> scores)
    {
        foreach (HighScore score in scores)
        {
            Add(score);
        }
    }

    public IReadOnlyList<HighScore> All => _all;

    /// <summary>
    /// Adds a run if it is good enough, after older ones with the same score. Returns its place, counted from zero,
    /// or null when it is not on the list. A run without points never is.
    /// </summary>
    public int? Add(HighScore score)
    {
        int place = _all.Count(other => other.Score >= score.Score);
        if (score.Score <= 0 || place >= Most)
        {
            return null;
        }

        _all.Insert(place, score);
        if (_all.Count > Most)
        {
            _all.RemoveAt(Most);
        }

        return place;
    }
}
