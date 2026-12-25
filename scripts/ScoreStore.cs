using Godot;
using TankGame.Core;

namespace TankGame;

/// <summary>The saved top five of survival.</summary>
public static class ScoreStore
{
    /// <summary>In the player's own folder on this computer, outside the game and the repository.</summary>
    private const string SavePath = "user://scores.cfg";

    public static HighScores Scores { get; } = new([]);

    /// <summary>
    /// Adds a run that has ended and saves the list. Returns its place, counted from zero, or null when it is not on
    /// the list or test settings were in use.
    /// </summary>
    public static int? Record(SurvivalRun run, string tank) => run.WasTested
        ? null
        : Scores.Add(new HighScore(run.Score, run.Level, tank, Time.GetDateStringFromSystem()));
}
