using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using TankGame.Core;

namespace TankGame;

/// <summary>
/// Switches that change the game's behavior for testing. Only in debug builds. P turns pointer mode on and
/// off: the pointer is free, and hovering the handle at the left edge slides the panel out.
/// A new switch needs a property in <see cref="GameSettings"/>, one call to <see cref="AddToggle"/> or
/// <see cref="AddSlider"/> in <see cref="_Ready"/>, and one line in Main.ApplySettings.
/// </summary>
public partial class AdminPanel : CanvasLayer
{
    private const string MapFolder = "res://maps";

    /// <summary>Emitted when the pointer should be free, with aim and fire held.</summary>
    [Signal] public delegate void PointerModeStartedEventHandler();

    /// <summary>
    /// Emitted when the game should go on where it was. The pointer stays free if hovering the handle
    /// started pointer mode and the panel hid by itself, because it was free before.
    /// </summary>
    [Signal] public delegate void PointerModeEndedEventHandler(bool keepPointerFree);

    /// <summary>Emitted when a setting changes, also one that waits for the next round.</summary>
    [Signal] public delegate void SettingsChangedEventHandler();

    [Signal] public delegate void NewRoundRequestedEventHandler();

    /// <summary>Whether the game stands still in pointer mode.</summary>
    [Export] public bool PausesGame { get; set; } = true;

    [Export] public float SlideSeconds { get; set; } = 0.15f;

    /// <summary>How long the pointer must be off the panel before it hides.</summary>
    [Export] public float HideAfterSeconds { get; set; } = 0.3f;

    [Export] public Color HandleColor { get; set; } = new(0.7f, 0.7f, 0.7f);

    /// <summary>The handle's color while any setting is not normal.</summary>
    [Export] public Color ReminderColor { get; set; } = new(1f, 0.8f, 0.3f);

    [Export] public float LeastSightRange { get; set; } = 4f;
    [Export] public float MostSightRange { get; set; } = 30f;

    /// <summary>The settings in use. Static, because a new round reloads the scene. Never saved.</summary>
    public static GameSettings Settings { get; private set; } = new();

    /// <summary>The map used when none is chosen.</summary>
    public string NormalMap { get; set; } = "";

    /// <summary>Whether the pointer can be on the handle. A captured mouse has a position too, but must not count.</summary>
    public Func<bool> IsPointerFree { get; set; } = () => false;

    /// <summary>The number of enemy starts on each map that can be read.</summary>
    private readonly Dictionary<string, int> _enemyStarts = [];

    /// <summary>Show the current settings in the controls, one for each control.</summary>
    private readonly List<Action> _refreshers = [];

    private Control _drawer = null!;
    private Control _window = null!;
    private Control _handle = null!;
    private Label _handleText = null!;
    private OptionButton _maps = null!;
    private bool _refreshing;

    private bool _isPointerMode;

    /// <summary>Hovering the handle started pointer mode, not the key, so it ends when the panel hides.</summary>
    private bool _startedByHover;

    /// <summary>The panel is being hidden. Godot then releases a held button, which would count as a click.</summary>
    private bool _isHiding;

    private bool _hasFocus = true;

    /// <summary>Whether the panel is out or on its way out.</summary>
    private bool _isOut;

    /// <summary>How far the panel is out, from 0 to 1.</summary>
    private float _slide;

    /// <summary>How long the pointer has been off the panel, in seconds.</summary>
    private float _away;

    /// <summary>The left button is held from a press on the panel.</summary>
    private bool _isPressed;

    /// <summary>The pointer was still on the handle when pointer mode ended, and must leave it first.</summary>
    private bool _mustLeave;

    private int EnemyStarts => _enemyStarts.GetValueOrDefault(Settings.MapPath ?? NormalMap);

    public override void _Ready()
    {
        _drawer = GetNode<Control>("%Drawer");
        _window = GetNode<Control>("%Window");
        _handle = GetNode<Control>("%Handle");
        _handleText = GetNode<Label>("%HandleText");
        _maps = GetNode<OptionButton>("%Maps");
        if (!OS.IsDebugBuild())
        {
            _drawer.Hide();
            SetProcess(false);
            SetProcessInput(false);
            QueueFree();
            return;
        }

        var live = GetNode<Container>("%Live");
        AddSlider(live, "Enemy sight range", LeastSightRange, () => MostSightRange,
            () => Settings.SightRange ?? EnemyTank.NormalSightRange,
            value => Settings.SightRange = value == EnemyTank.NormalSightRange ? null : value,
            value => $"{value} m");
        AddToggle(live, "Enemies hold fire",
            () => Settings.EnemiesHoldFire, on => Settings.EnemiesHoldFire = on);
        AddToggle(live, "Player cannot be destroyed",
            () => Settings.PlayerInvulnerable, on => Settings.PlayerInvulnerable = on);

        var nextRound = GetNode<Container>("%NextRound");
        AddSlider(nextRound, "Number of enemies", 0f, () => EnemyStarts,
            () => Settings.EnemiesToPlace(EnemyStarts),
            value => Settings.Enemies = value == EnemyStarts ? null : (int)value,
            value => $"{value} of {EnemyStarts}");

        // The open list is a window of its own, which keeps the keys to itself.
        _maps.GetPopup().WindowInput += @event => TogglePointerMode(@event);
        _maps.ItemSelected += index => Change(() =>
        {
            // The keyboard can pick a disabled entry. The refresh then shows the old choice again.
            string path = _maps.GetItemMetadata((int)index).AsString();
            if (_enemyStarts.ContainsKey(path))
            {
                Settings.MapPath = path == NormalMap ? null : path;
            }
        });
        _refreshers.Add(ShowChosenMap);
        ConnectButton("%NewRound", StartNewRound);
        ConnectButton("%BackToNormal", () =>
        {
            Settings = new GameSettings();
            StartNewRound();
        });
        ConnectButton("%Close", () => EndPointerMode());
        SetSlide(0f);
        ShowHandle();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationApplicationFocusOut)
        {
            _hasFocus = false;
        }
        else if (what == NotificationApplicationFocusIn)
        {
            _hasFocus = true;
        }
    }

    public override void _Process(double delta)
    {
        Vector2 pointer = _window.GetGlobalMousePosition();
        bool isHovered = _handle.GetGlobalRect().HasPoint(pointer) || IsOnPanel(pointer);
        if (_isOut)
        {
            _isPressed &= Input.IsMouseButtonPressed(MouseButton.Left);
            bool inUse = _isPressed || _maps.GetPopup().Visible;
            _away = inUse || isHovered ? 0f : _away + (float)delta;
            _isOut = _away < HideAfterSeconds;
            if (!_isOut && _startedByHover)
            {
                LeavePointerMode(keepPointerFree: true);
            }
        }
        else if (!isHovered)
        {
            _mustLeave = false;
        }
        else if (!_mustLeave && _hasFocus && IsPointerFree())
        {
            SlideOut();
        }

        float target = _isOut ? 1f : 0f;
        if (_slide != target)
        {
            SetSlide(Mathf.MoveToward(_slide, target, (float)delta / SlideSeconds));
        }
    }

    public override void _Input(InputEvent @event)
    {
        if (TogglePointerMode(@event))
        {
            GetViewport().SetInputAsHandled();
        }
        else if (_isOut && @event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } press
            && IsOnPanel(press.Position))
        {
            _isPressed = true;
        }
    }

    /// <summary>Returns whether the event was the key for it.</summary>
    private bool TogglePointerMode(InputEvent @event)
    {
        if (!@event.IsActionPressed("admin_panel"))
        {
            return false;
        }

        if (_isPointerMode)
        {
            EndPointerMode();
        }
        else
        {
            StartPointerMode();
        }

        return true;
    }

    private void StartPointerMode(bool byHover = false)
    {
        _isPointerMode = true;
        _startedByHover = byHover;
        EmitSignal(SignalName.PointerModeStarted);
    }

    /// <summary>Hides the panel without a slide, so that it cannot catch the first click of the game.</summary>
    private void EndPointerMode()
    {
        HidePanel();
        _mustLeave = true;
        LeavePointerMode(keepPointerFree: false);
    }

    private void LeavePointerMode(bool keepPointerFree)
    {
        _isPointerMode = false;
        _startedByHover = false;
        EmitSignal(SignalName.PointerModeEnded, keepPointerFree);
    }

    private void SlideOut()
    {
        if (!_isPointerMode)
        {
            StartPointerMode(byHover: true);
        }

        if (!_window.Visible)
        {
            ListMaps();
            Refresh();
        }

        _isOut = true;
        _away = 0f;
    }

    private void HidePanel()
    {
        _isHiding = true;
        _maps.GetPopup().Hide();
        _isOut = false;
        _isPressed = false;
        SetSlide(0f);
        _isHiding = false;
    }

    /// <summary>Places the panel. The handle is attached to its right side and stays at the screen edge while it is hidden.</summary>
    private void SetSlide(float slide)
    {
        _slide = slide;
        _window.Visible = slide > 0f;
        float hidden = slide > 0f ? _window.GetCombinedMinimumSize().X * (1f - slide) : 0f;
        _drawer.OffsetLeft = -hidden;
        _drawer.OffsetRight = -hidden;
    }

    private bool IsOnPanel(Vector2 point) => _window.Visible && _window.GetGlobalRect().HasPoint(point);

    private void StartNewRound()
    {
        // The scene is about to be replaced, so take no more input.
        HidePanel();
        SetProcess(false);
        SetProcessInput(false);
        EmitSignal(SignalName.NewRoundRequested);
    }

    private void ConnectButton(string name, Action press) => GetNode<Button>(name).Pressed += () =>
    {
        if (!_isHiding)
        {
            press();
        }
    };

    private void ShowHandle()
    {
        _handleText.Text = Settings.IsNormal ? "P" : "Test\nsettings\non (P)";
        _handleText.Modulate = Settings.IsNormal ? HandleColor : ReminderColor;
    }

    private void AddToggle(Container rows, string text, Func<bool> read, Action<bool> write)
    {
        var box = new CheckBox { CustomMinimumSize = new Vector2(56f, 0f) };
        box.Toggled += on => Change(() => write(on));
        AddRow(rows, text, box);
        _refreshers.Add(() =>
        {
            box.ButtonPressed = read();
            box.Text = read() ? "On" : "Off";
        });
    }

    /// <summary>A slider in whole steps. The highest value is read again on every refresh, because it can change.</summary>
    private void AddSlider(
        Container rows, string text, float least, Func<float> most,
        Func<float> read, Action<float> write, Func<float, string> format)
    {
        var slider = new HSlider
        {
            MinValue = least,
            CustomMinimumSize = new Vector2(100f, 0f),
            SizeFlagsVertical = Control.SizeFlags.Fill,
        };
        var value = new Label
        {
            CustomMinimumSize = new Vector2(56f, 0f),
            HorizontalAlignment = HorizontalAlignment.Right,
        };
        slider.ValueChanged += chosen => Change(() => write((float)chosen));
        AddRow(rows, text, slider, value);
        _refreshers.Add(() =>
        {
            slider.MaxValue = most();
            slider.Editable = slider.MaxValue > slider.MinValue;
            slider.Value = read();
            value.Text = format(read());
        });
    }

    private static void AddRow(Container rows, string text, params Control[] controls)
    {
        var row = new HBoxContainer();
        row.AddChild(new Label { Text = text, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        foreach (Control control in controls)
        {
            row.AddChild(control);
        }

        rows.AddChild(row);
    }

    private void Change(Action write)
    {
        // Showing a setting in its control must not write it back.
        if (_refreshing || _isHiding)
        {
            return;
        }

        write();
        Refresh();
        ShowHandle();
        EmitSignal(SignalName.SettingsChanged);
    }

    private void Refresh()
    {
        _refreshing = true;
        foreach (Action refresh in _refreshers)
        {
            refresh();
        }

        _refreshing = false;
    }

    private void ShowChosenMap()
    {
        for (int index = 0; index < _maps.ItemCount; index++)
        {
            if (_maps.GetItemMetadata(index).AsString() == (Settings.MapPath ?? NormalMap))
            {
                _maps.Select(index);
            }
        }
    }

    /// <summary>
    /// Lists the map files again, so that new ones appear. A map that cannot be read cannot be chosen, and
    /// a chosen one that is gone or broken by now gives way to the normal map.
    /// </summary>
    private void ListMaps()
    {
        _maps.Clear();
        _enemyStarts.Clear();
        IEnumerable<string> paths = DirAccess.GetFilesAt(MapFolder)
            .Where(file => file.EndsWith(".txt"))
            .Select(file => $"{MapFolder}/{file}")
            .Append(NormalMap)
            .Distinct();
        foreach (string path in paths)
        {
            string name = path.GetFile().GetBaseName();
            int index = _maps.ItemCount;
            _maps.AddItem(path == NormalMap ? $"{name} (normal)" : name);
            _maps.SetItemMetadata(index, path);
            try
            {
                _enemyStarts[path] = MapParser.Parse(FileAccess.GetFileAsString(path)).Enemies.Count;
            }
            catch (FormatException)
            {
                _maps.SetItemText(index, $"{name} (not a valid map)");
                _maps.SetItemDisabled(index, true);
            }
        }

        if (Settings.MapPath is { } chosen && !_enemyStarts.ContainsKey(chosen))
        {
            Settings.MapPath = null;
            ShowHandle();
        }
    }
}
