using System.Collections.Generic;
using System.Linq;
using Godot;
using TankGame.Core;

namespace TankGame;

/// <summary>The saved top five of survival.</summary>
public static class ScoreStore
{
    /// <summary>In the player's own folder on this computer, outside the game and the repository.</summary>
    private const string SavePath = "user://scores.cfg";
    private const string ScoreKey = "score";
    private const string LevelKey = "level";
    private const string TankKey = "tank";
    private const string DateKey = "date";

    /// <summary>Loaded at the first use of this class.</summary>
    public static HighScores Scores { get; } = new(Load());

    /// <summary>
    /// Adds a run that has ended and saves the list. Returns its place, counted from zero, or null when it is not on
    /// the list or test settings were in use.
    /// </summary>
    public static int? Record(SurvivalRun run, string tank)
    {
        if (run.WasTested)
        {
            return null;
        }

        int? place = Scores.Add(new HighScore(run.Score, run.Level, tank, Time.GetDateStringFromSystem()));
        if (place != null)
        {
            Save();
        }

        return place;
    }

    /// <summary>All runs in the file that can be read. The others are left out.</summary>
    private static List<HighScore> Load()
    {
        var scores = new List<HighScore>();
        if (!FileAccess.FileExists(SavePath))
        {
            return scores;
        }

        foreach (string part in ScoreFile.Split(FileAccess.GetFileAsString(SavePath)))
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
    private static void Save()
    {
        var file = new ConfigFile();
        for (int i = 0; i < Scores.All.Count; i++)
        {
            string section = $"{i + 1}";
            file.SetValue(section, ScoreKey, Scores.All[i].Score);
            file.SetValue(section, LevelKey, Scores.All[i].Level);
            file.SetValue(section, TankKey, Scores.All[i].Tank);
            file.SetValue(section, DateKey, Scores.All[i].Date);
        }

        Error error = file.Save(SavePath);
        if (error != Error.Ok)
        {
            GD.PushError($"The scores could not be saved: {error}");
        }
    }
}
