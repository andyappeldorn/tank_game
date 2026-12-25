using System.Collections.Generic;
using System.Linq;
using Godot;
using TankGame.Core;

namespace TankGame;

/// <summary>
/// Shows the player's hit points, shells and power-ups, the enemies left and the result. It keeps running while the
/// finished round is frozen, so it also listens for the keys that go on from there.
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

    private HBoxContainer _segments = null!;
    private HBoxContainer _shells = null!;
    private Control _powerUpPanel = null!;
    private VBoxContainer _powerUpRows = null!;
    private Label _enemies = null!;
    private Control _result = null!;
    private Label _resultTitle = null!;
    private Label _nextMapHint = null!;
    private Label _restartHint = null!;
    private bool _isLastMap;

    private readonly List<PowerUpRow> _rows = [];
    private ActivePowerUps? _powerUps;

    public override void _Ready()
    {
        _segments = GetNode<HBoxContainer>("%Segments");
        _shells = GetNode<HBoxContainer>("%Shells");
        _powerUpPanel = GetNode<Control>("%PowerUps");
        _powerUpRows = GetNode<VBoxContainer>("%PowerUpRows");
        _enemies = GetNode<Label>("%Enemies");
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

        if (@event.IsActionPressed("restart"))
        {
            _result.Hide();
            EmitSignal(SignalName.RestartRequested);
        }
        else if (_nextMapHint.Visible && @event.IsActionPressed("next_map"))
        {
            _result.Hide();
            EmitSignal(SignalName.NextMapRequested);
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
    }

    /// <summary>The state of a survival run, in the place of the enemies left.</summary>
    public void ShowSurvival(SurvivalRun run) =>
        _enemies.Text = $"Score: {run.Score}\nLevel: {run.Level}\nKills left: {run.KillsLeft}";

    /// <summary>The end of a map in survival, or of the whole run.</summary>
    /// <param name="place">The place of the run in the top five, counted from zero, or null when it is not on it.</param>
    public void ShowSurvivalResult(SurvivalRun run, HighScores scores, int? place)
    {
    }

    /// <summary>For maps without enemies, such as the practice range.</summary>
    public void HideEnemies() => _enemies.GetParent<Control>().Hide();

    /// <summary>Names the keys that work. The next map is only offered after a win.</summary>
    /// <param name="isLastMap">The next map is the first one again.</param>
    public void ShowResult(RoundState state, bool isLastMap)
    {
        _resultTitle.Text = state == RoundState.Won ? "You won" : "You lost";
        _isLastMap = isLastMap;
        _nextMapHint.Visible = state == RoundState.Won;
        ShowKeys();
        _result.Show();
    }

    /// <summary>Names the player's own keys on the result. Call it again when they change.</summary>
    public void ShowKeys()
    {
        _nextMapHint.Text = Hint("next_map", _isLastMap ? "to start over" : "for the next map");
        _restartHint.Text = Hint("restart", "to play again");
    }

    private static string Hint(string action, string result) =>
        PlayerControls.Describe(action) is { Length: > 0 } keys ? $"Press {keys} {result}" : "Press Esc for the menu";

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
