using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using TankGame.Core;

namespace TankGame;

/// <summary>
/// Shows the player's hit points, shells, mines and power-ups, the enemies left or the run, and the result.
/// It keeps running while the finished round is frozen, so it also listens for the keys that go on from there.
/// </summary>
public partial class Hud : CanvasLayer
{
    /// <summary>Emitted once, when the player asks for a new round after the result is shown.</summary>
    [Signal] public delegate void RestartRequestedEventHandler();

    /// <summary>Emitted once, when the player asks for the next map after a win is shown.</summary>
    [Signal] public delegate void NextMapRequestedEventHandler();

    [Export] public Vector2 SegmentSize { get; set; } = new(34f, 16f);
    [Export] public Color FullColor { get; set; } = new(0.35f, 0.95f, 0.3f);
    [Export] public Color LowColor { get; set; } = new(0.95f, 0.25f, 0.15f);
    [Export] public Color LostColor { get; set; } = new(1f, 1f, 1f, 0.15f);

    /// <summary>The loaded shell is dark text on a light plate, the others are light text without one.</summary>
    [Export] public StyleBox LoadedShellPlate { get; set; } = null!;
    [Export] public StyleBox OtherShellPlate { get; set; } = null!;
    [Export] public Color LoadedShellText { get; set; } = new(0.05f, 0.06f, 0.07f);
    [Export] public Color OtherShellText { get; set; } = new(1f, 1f, 1f, 0.6f);

    /// <summary>The bars have the colors of the icons in scenes/powerups.</summary>
    [Export] public Color SpeedColor { get; set; } = new(1f, 0.85f, 0.1f);
    [Export] public Color ShieldColor { get; set; } = new(0.15f, 0.5f, 1f);
    [Export] public Color PowerColor { get; set; } = new(1f, 0.15f, 0.1f);
    [Export] public Color FireRateColor { get; set; } = new(1f, 1f, 1f);
    [Export] public Vector2 PowerUpBarSize { get; set; } = new(160f, 12f);

    /// <summary>Wide enough for every name, so that the bars stay in line and in place.</summary>
    [Export] public float PowerUpNameWidth { get; set; } = 84f;

    /// <summary>One segment for each kill that the next mine needs.</summary>
    [Export] public Vector2 MineKillSize { get; set; } = new(22f, 10f);
    [Export] public Color MineKillColor { get; set; } = new(1f, 0.55f, 0.1f);

    /// <summary>The edges of the screen on a red strip: at first, and once hit points are being lost.</summary>
    [Export] public Color WarningTint { get; set; } = new(1f, 0.1f, 0.05f, 0.5f);
    [Export] public Color HarmTint { get; set; } = new(1f, 0.05f, 0f, 0.9f);

    /// <summary>How long a checkpoint is shown, with the time in which the text fades.</summary>
    [Export] public float CheckpointSeconds { get; set; } = 2f;
    [Export] public float CheckpointFadeSeconds { get; set; } = 0.4f;

    /// <summary>Room for "Section 3" in the top five of a siege.</summary>
    [Export] public float SectionWidth { get; set; } = 78f;

    private HBoxContainer _segments = null!;
    private HBoxContainer _shells = null!;
    private Control _powerUpPanel = null!;
    private VBoxContainer _powerUpRows = null!;
    private Control _minePanel = null!;
    private Label _mineCount = null!;
    private Control _nextMine = null!;
    private HBoxContainer _mineKills = null!;
    private Label _enemies = null!;
    private Control _survival = null!;
    private Control _siege = null!;
    private Control _warning = null!;
    private Control _warningTint = null!;
    private Control _checkpoint = null!;
    private Control _result = null!;
    private Label _resultTitle = null!;
    private Label _nextMapHint = null!;
    private Label _restartHint = null!;
    private string _nextMapText = "";
    private string _restartText = "to play again";
    private string _restartWithoutKey = "Press Esc for the menu";

    private readonly List<PowerUpRow> _rows = [];
    private ActivePowerUps? _powerUps;
    private (MineSupply Supply, MineValues Values)? _mines;

    /// <summary>What the siege shows now, so that its texts are only made anew when they change.</summary>
    private (int Score, int Lives, string Time, string Distance)? _shownSiege;
    private float _metersToGoal;
    private (int Seconds, bool IsHarming)? _shownWarning;
    private Tween? _checkpointFade;

    public override void _Ready()
    {
        _segments = GetNode<HBoxContainer>("%Segments");
        _shells = GetNode<HBoxContainer>("%Shells");
        _powerUpPanel = GetNode<Control>("%PowerUps");
        _powerUpRows = GetNode<VBoxContainer>("%PowerUpRows");
        _minePanel = GetNode<Control>("%Mines");
        _mineCount = GetNode<Label>("%MineCount");
        _nextMine = GetNode<Control>("%NextMine");
        _mineKills = GetNode<HBoxContainer>("%MineKills");
        _enemies = GetNode<Label>("%Enemies");
        _survival = GetNode<Control>("%Survival");
        _siege = GetNode<Control>("%Siege");
        _warning = GetNode<Control>("%Warning");
        _warningTint = GetNode<Control>("%WarningTint");
        _checkpoint = GetNode<Control>("%Checkpoint");
        _result = GetNode<Control>("%Result");
        _resultTitle = GetNode<Label>("%ResultTitle");
        _nextMapHint = GetNode<Label>("%NextMapHint");
        _restartHint = GetNode<Label>("%RestartHint");
        _result.Hide();

        AddPowerUpRow(PowerUpKind.Speed, "Speed", SpeedColor);
        AddPowerUpRow(PowerUpKind.Shield, "Shield", ShieldColor);
        AddPowerUpRow(PowerUpKind.Power, "Power", PowerColor);
        AddPowerUpRow(PowerUpKind.FireRate, "Fire rate", FireRateColor);
        _powerUpPanel.Hide();
    }

    /// <summary>Only reads the player's values, so the bars stand still while the game is paused.</summary>
    public override void _Process(double delta)
    {
        if (_powerUps is null)
        {
            return;
        }

        bool anyActive = false;
        foreach (PowerUpRow row in _rows)
        {
            bool isActive = _powerUps.IsActive(row.Kind);
            row.Line.Visible = isActive;
            anyActive |= isActive;

            // Scaling is not rounded to whole pixels as the size is, so the bar shrinks smoothly.
            row.Bar.Scale = new Vector2(_powerUps.ShareLeft(row.Kind), 1f);
            if (isActive && row.Kind == PowerUpKind.Shield)
            {
                row.Label.Text = $"{row.Name} {_powerUps.ShieldHitsLeft}";
            }
        }

        _powerUpPanel.Visible = anyActive;
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        // Hiding the result ends this, so that only the first key counts.
        if (!_result.Visible)
        {
            return;
        }

        // A key that is set for both goes on to the next map, because the pause menu can replay as well.
        if (_nextMapHint.Visible && @event.IsActionPressed("next_map"))
        {
            _result.Hide();
            EmitSignal(SignalName.NextMapRequested);
        }
        else if (_restartHint.Visible && @event.IsActionPressed("restart"))
        {
            _result.Hide();
            EmitSignal(SignalName.RestartRequested);
        }
    }

    /// <summary>One segment per hit point, turning from green to red as they are lost.</summary>
    public void ShowHitPoints(int current, int full)
    {
        while (_segments.GetChildCount() < full)
        {
            _segments.AddChild(new ColorRect
            {
                CustomMinimumSize = SegmentSize,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            });
        }

        Color color = LowColor.Lerp(FullColor, full > 1 ? (current - 1f) / (full - 1f) : 1f);
        for (int i = 0; i < full; i++)
        {
            _segments.GetChild<ColorRect>(i).Color = i < current ? color : LostColor;
        }
    }

    /// <summary>All shells with their keys and the amounts left. The loaded one is marked.</summary>
    public void ShowShells(IEnumerable<(string Key, string Name, int Left)> shells, int loaded)
    {
        foreach ((int index, (string key, string name, int left)) in shells.Index())
        {
            if (index == _shells.GetChildCount())
            {
                _shells.AddChild(new Label());
            }

            bool isLoaded = index == loaded;
            var label = _shells.GetChild<Label>(index);
            label.Text = $"{key} {name}: {(left > 0 ? left : "empty")}".TrimStart();
            label.AddThemeStyleboxOverride("normal", isLoaded ? LoadedShellPlate : OtherShellPlate);
            label.AddThemeColorOverride("font_color", isLoaded ? LoadedShellText : OtherShellText);
        }
    }

    /// <summary>From now on shows the time left of each of these that is active.</summary>
    public void FollowPowerUps(ActivePowerUps powerUps) => _powerUps = powerUps;

    public void ShowEnemiesLeft(int count) => _enemies.Text = $"Enemies left: {count}";

    /// <summary>The mines held and the kills toward the next one.</summary>
    public void ShowMines(MineSupply mines, MineValues values)
    {
        _mines = (mines, values);
        bool isFull = mines.Held >= values.MostHeld;
        string count = $"{mines.Held} of {Math.Max(mines.Held, values.MostHeld)}";
        _mineCount.Text = $"{PlayerControls.NameOf("drop_mine")} Mines: {count}{(isFull ? ", full" : "")}".TrimStart();
        _mineCount.Modulate = mines.Held > 0 ? Colors.White : OtherShellText;
        _nextMine.Visible = !isFull;
        while (_mineKills.GetChildCount() < values.KillsPerMine)
        {
            _mineKills.AddChild(new ColorRect
            {
                CustomMinimumSize = MineKillSize,
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            });
        }

        for (int i = 0; i < _mineKills.GetChildCount(); i++)
        {
            var segment = _mineKills.GetChild<ColorRect>(i);
            segment.Visible = i < values.KillsPerMine;
            segment.Color = i < mines.Kills ? MineKillColor : LostColor;
        }

        _minePanel.Show();
    }

    /// <summary>The state of a survival run, in the place of the enemies left.</summary>
    public void ShowSurvival(SurvivalRun run)
    {
        GetNode<Label>("%SurvivalScore").Text = $"{run.Score}";
        GetNode<Label>("%SurvivalLevel").Text = $"{run.Level}";
        GetNode<Label>("%SurvivalKillsLeft").Text = $"{run.KillsLeft}";
        _enemies.Hide();
        _survival.Show();
    }

    /// <summary>The end of a map in survival, or of the whole run. Call it once. A finished map can only be left for the next
    /// one, because playing again would end the run.</summary>
    /// <param name="place">The place of the run in the top five, counted from zero, or null when it is not on it.</param>
    public void ShowSurvivalResult(SurvivalRun run, HighScores scores, int? place)
    {
        bool isLost = run.State == RoundState.Lost;
        _resultTitle.Text = isLost ? "You lost" : "Map cleared";
        var score = GetNode<Label>("%RunScore");
        score.Text = isLost ? $"Score {run.Score}, level {run.Level}" : $"Score {run.Score}";
        score.Show();

        string next = MapOrder.Next(run.MapPath).GetFile().GetBaseName().Capitalize();
        _nextMapText = MapOrder.IsLast(run.MapPath) ? $"for level {run.Level + 1}: {next}" : $"for the next map: {next}";
        _nextMapHint.Visible = !isLost;
        _restartHint.Visible = isLost;
        if (isLost)
        {
            ShowRunDetails(run.KillsByType, scores, place, level => $"{level}", run.WasTested);
        }

        ShowKeys();
        _result.Show();
    }

    /// <summary>The state of a siege, in the place of the enemies left. May be called every tick.</summary>
    public void ShowSiege(SiegeRun run, float metersToGoal)
    {
        (int Score, int Lives, string Time, string Distance) state = (
            run.Score, run.Lives, SiegeText.Time(run.Seconds), SiegeText.Distance(metersToGoal));
        if (_shownSiege == state)
        {
            return;
        }

        _shownSiege = state;
        _metersToGoal = metersToGoal;
        GetNode<Label>("%SiegeScore").Text = $"{state.Score}";
        GetNode<Label>("%SiegeLives").Text = $"{state.Lives}";
        GetNode<Label>("%SiegeTime").Text = state.Time;
        GetNode<Label>("%SiegeDistance").Text = state.Distance;
        _enemies.Hide();
        _siege.Show();
    }

    /// <summary>The warning on a red strip. May be called every tick.</summary>
    /// <param name="secondsLeft">Until the next hit point is lost. Null hides the warning.</param>
    /// <param name="isHarming">Whether a hit point has been lost already.</param>
    public void ShowBorderWarning(double? secondsLeft, bool isHarming)
    {
        bool isShown = secondsLeft is not null && !_result.Visible;
        _warning.Visible = isShown;
        _warningTint.Visible = isShown;
        if (!isShown)
        {
            return;
        }

        (int Seconds, bool IsHarming) warning = ((int)Math.Ceiling(secondsLeft!.Value), isHarming);
        if (_shownWarning != warning)
        {
            _shownWarning = warning;
            GetNode<Label>("%WarningText").Text = isHarming
                ? "Losing hit points! Leave the red strip!"
                : $"Leave the red strip! {warning.Seconds}";
            _warningTint.Modulate = isHarming ? HarmTint : WarningTint;
        }
    }

    /// <summary>Tells for a moment that a checkpoint is reached.</summary>
    public void ShowCheckpoint()
    {
        _checkpointFade?.Kill();
        _checkpoint.Modulate = Colors.White;
        _checkpoint.Show();

        // The HUD itself runs on while the game is paused, but this must not.
        _checkpointFade = CreateTween().SetPauseMode(Tween.TweenPauseMode.Stop);
        _checkpointFade.TweenProperty(_checkpoint, "modulate:a", 0f, CheckpointFadeSeconds)
            .SetDelay(CheckpointSeconds - CheckpointFadeSeconds);
        _checkpointFade.TweenCallback(Callable.From(_checkpoint.Hide));
    }

    /// <summary>The end of an attempt: destroyed with lives left, out of lives, or at the goal. Call it once. The key for a
    /// new round emits <see cref="RestartRequested"/>, which goes on at the checkpoint or starts a new run.</summary>
    /// <param name="sections">How many sections the route has.</param>
    /// <param name="place">The place of the run in the top five, counted from zero, or null when it is not on it or not over.</param>
    public void ShowSiegeResult(SiegeRun run, int sections, HighScores scores, int? place)
    {
        var line = GetNode<Label>("%RunScore");
        if (run.CanGoOn)
        {
            _resultTitle.Text = "Tank destroyed";
            line.Text = $"Lives left: {run.Lives}";
            _restartText = run.Section == 0 ? "to go on from the start" : "to go on from the checkpoint";
            _restartWithoutKey = "Press Esc and choose Go on";
        }
        else
        {
            bool isWon = run.State == RoundState.Won;
            _resultTitle.Text = isWon ? "You made it" : "You lost";
            line.Text = isWon
                ? $"Score {run.Score}, time {SiegeText.Time(run.Seconds)}"
                : $"Score {run.Score}, section {run.Section + 1} of {sections}";
            _restartText = "to start a new run";

            var bonus = GetNode<Label>("%SiegeBonus");
            bonus.Text = $"With {run.Bonus.Goal} for the goal, {run.Bonus.Lives} for lives left and {run.Bonus.Time} for time";
            bonus.Visible = isWon;

            var title = GetNode<Label>("%LevelTitle");
            title.Text = "Reached";
            title.CustomMinimumSize = new Vector2(SectionWidth, 0f);
            ShowRunDetails(run.KillsByType, scores, place, level => SiegeText.Describe(level, sections), run.WasTested);
        }

        line.Show();
        _nextMapHint.Hide();
        _restartHint.Show();
        _checkpoint.Hide();
        ShowKeys();
        _result.Show();
        ShowBorderWarning(null, false);
        ShowSiege(run, run.State == RoundState.Won ? 0f : _metersToGoal);
    }

    /// <summary>For maps without enemies, such as the practice range.</summary>
    public void HideEnemies() => _enemies.GetParent<Control>().Hide();

    /// <summary>Names the keys that work. The next map is only offered after a win.</summary>
    /// <param name="isLastMap">The next map is the first one again.</param>
    public void ShowResult(RoundState state, bool isLastMap)
    {
        _resultTitle.Text = state == RoundState.Won ? "You won" : "You lost";
        _nextMapText = isLastMap ? "to start over" : "for the next map";
        _nextMapHint.Visible = state == RoundState.Won;
        ShowKeys();
        _result.Show();
    }

    /// <summary>Names the player's own keys on the result and for the mines. Call it again when they change.</summary>
    public void ShowKeys()
    {
        _nextMapHint.Text = Hint("next_map", _nextMapText);
        string replayKeys = PlayerControls.Describe("restart", except: _nextMapHint.Visible ? "next_map" : null);
        _restartHint.Text = replayKeys == "" ? _restartWithoutKey : $"Press {replayKeys} {_restartText}";
        if (_mines is { } mines)
        {
            ShowMines(mines.Supply, mines.Values);
        }
    }

    private static string Hint(string action, string result) =>
        PlayerControls.Describe(action) is { Length: > 0 } keys ? $"Press {keys} {result}" : "Press Esc for the menu";

    /// <summary>What a run that is over destroyed, and the best runs of its mode.</summary>
    private void ShowRunDetails(
        IReadOnlyDictionary<string, int> killsByType, HighScores scores, int? place, Func<int, string> describeLevel, bool wasTested)
    {
        ListKills(killsByType);
        ListScores(scores, place, describeLevel);
        GetNode<Control>("%RunDetails").Show();
        GetNode<Control>("%NotSaved").Visible = wasTested;
    }

    /// <summary>The most destroyed type first.</summary>
    private void ListKills(IReadOnlyDictionary<string, int> killsByType)
    {
        var list = GetNode<GridContainer>("%KillsByType");
        foreach ((string type, int kills) in killsByType.OrderByDescending(entry => entry.Value).ThenBy(entry => entry.Key))
        {
            list.AddChild(new Label { Text = type, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
            list.AddChild(new Label { Text = $"{kills}", HorizontalAlignment = HorizontalAlignment.Right });
        }

        if (killsByType.Count == 0)
        {
            list.AddChild(new Label { Text = "None" });
        }
    }

    /// <summary>The run at this place is marked like the loaded shell.</summary>
    private void ListScores(HighScores scores, int? place, Func<int, string> describeLevel)
    {
        var list = GetNode<Container>("%TopScores");
        foreach ((int index, HighScore score) in scores.All.Index())
        {
            AddScoreRow(list, index == place,
                $"{index + 1}", $"{score.Score}", describeLevel(score.Level), score.Tank, score.Date);
        }

        if (scores.All.Count == 0)
        {
            AddScoreRow(list, false, "", "None yet", "", "", "");
        }
    }

    private void AddScoreRow(Container list, bool isMarked, params string[] cells)
    {
        var row = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        row.AddThemeStyleboxOverride("panel", isMarked ? LoadedShellPlate : OtherShellPlate);
        var line = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        line.AddThemeConstantOverride("separation", 14);
        row.AddChild(line);

        // The titles above the columns set the widths.
        foreach ((Label title, string text) in GetNode("%ScoreTitles").GetChildren().Cast<Label>().Zip(cells))
        {
            var label = new Label
            {
                Text = text,
                CustomMinimumSize = title.CustomMinimumSize,
                HorizontalAlignment = title.HorizontalAlignment,
            };
            label.AddThemeColorOverride("font_color", isMarked ? LoadedShellText : Colors.White);
            line.AddChild(label);
        }

        list.AddChild(row);
    }

    private void AddPowerUpRow(PowerUpKind kind, string name, Color color)
    {
        var line = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
        var label = new Label { Text = name, CustomMinimumSize = new Vector2(PowerUpNameWidth, 0f) };
        var track = new ColorRect
        {
            Color = LostColor,
            CustomMinimumSize = PowerUpBarSize,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        var bar = new ColorRect { Color = color, Size = PowerUpBarSize, MouseFilter = Control.MouseFilterEnum.Ignore };
        track.AddChild(bar);
        line.AddChild(label);
        line.AddChild(track);
        _powerUpRows.AddChild(line);
        _rows.Add(new PowerUpRow(kind, name, line, label, bar));
    }

    private sealed record PowerUpRow(PowerUpKind Kind, string Name, Control Line, Label Label, ColorRect Bar);
}
