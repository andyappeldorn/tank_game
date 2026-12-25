using System.Collections.Generic;
using System.Linq;
using Godot;
using TankGame.Core;

namespace TankGame;

/// <summary>The saved top five of survival and of siege.</summary>
public static class ScoreStore
{
    /// <summary>Both are in the player's own folder on this computer, outside the game and the repository.</summary>
    private const string SavePath = "user://scores.cfg";
    private const string SiegeSavePath = "user://siege_scores.cfg";

    private const string ScoreKey = "score";
    private const string LevelKey = "level";
    private const string TankKey = "tank";
    private const string DateKey = "date";

    /// <summary>The best survival runs. Loaded at the first use of this class.</summary>
    public static HighScores Scores { get; } = new(Load(SavePath));

    /// <summary>
    /// Adds a run that has ended and saves the list. Returns its place, counted from zero, or null when it is not on
    /// the list or test settings were in use.
    /// </summary>
    public static int? Record(SurvivalRun run, string tank) =>
        run.WasTested ? null : Add(Scores, SavePath, run.Score, run.Level, tank);

    /// <summary>The best sieges. Their level is the section reached, counted from one, and one more than there are for the goal.</summary>
    public static HighScores SiegeScores { get; } = new(Load(SiegeSavePath));

    /// <summary>As the other one, for a siege that is over.</summary>
    /// <param name="sections">How many sections the route has.</param>
    public static int? Record(SiegeRun run, int sections, string tank) =>
        run.WasTested ? null : Add(SiegeScores, SiegeSavePath, run.Score, SiegeText.Reached(run, sections), tank);

    private static int? Add(HighScores scores, string path, int score, int level, string tank)
    {
        int? place = scores.Add(new HighScore(score, level, tank, Time.GetDateStringFromSystem()));
        if (place != null)
        {
            Save(scores, path);
        }

        return place;
    }

    /// <summary>All runs in the file that can be read. The others are left out.</summary>
    private static List<HighScore> Load(string path)
    {
        var scores = new List<HighScore>();
        if (!FileAccess.FileExists(path))
        {
            return scores;
        }

        foreach (string part in ScoreFile.Split(FileAccess.GetFileAsString(path)))
        {
            // A part with an error keeps the values before it, and those are checked below.
            var file = new ConfigFile();
            file.Parse(part);
            if (file.GetSections().FirstOrDefault() is { } section
                && ScoreFile.Read(ReadNumber(file, section, ScoreKey), ReadNumber(file, section, LevelKey),
                    ReadText(file, section, TankKey), ReadText(file, section, DateKey)) is { } score)
            {
                scores.Add(score);
            }
        }

        return scores;
    }

    private static long? ReadNumber(ConfigFile file, string section, string key)
    {
        Variant value = file.GetValue(section, key, 0);
        return value.VariantType == Variant.Type.Int ? value.AsInt64() : null;
    }

    private static string? ReadText(ConfigFile file, string section, string key)
    {
        Variant value = file.GetValue(section, key, "");
        return value.VariantType == Variant.Type.String ? value.AsString() : null;
    }

    /// <summary>One section for each run, named after its place.</summary>
    private static void Save(HighScores scores, string path)
    {
        var file = new ConfigFile();
        for (int i = 0; i < scores.All.Count; i++)
        {
            string section = $"{i + 1}";
            file.SetValue(section, ScoreKey, scores.All[i].Score);
            file.SetValue(section, LevelKey, scores.All[i].Level);
            file.SetValue(section, TankKey, scores.All[i].Tank);
            file.SetValue(section, DateKey, scores.All[i].Date);
        }

        Error error = file.Save(path);
        if (error != Error.Ok)
        {
            GD.PushError($"The scores could not be saved: {error}");
        }
    }
}
