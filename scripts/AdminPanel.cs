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

    /// <summary>Emitted when all enemies should go back to how they started this round.</summary>
    [Signal] public delegate void EnemiesResetRequestedEventHandler();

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

    /// <summary>With more pull than this, a waiting enemy could stand farther away than its level shots reach.</summary>
    [Export] public int MostShellGravityPercent { get; set; } = 200;

    /// <summary>The settings in use. Static, because a new round reloads the scene. Never saved.</summary>
    public static GameSettings Settings { get; private set; } = new();

    /// <summary>The map used when none is chosen. Set it before the settings are used, because this reads the maps.</summary>
    public string NormalMap
    {
        get;
        set
        {
            field = value;
            if (OS.IsDebugBuild())
            {
                ListMaps();
                ShowHandle();
            }
        }
    } = "";

    /// <summary>The player's shells, which have the normal amounts.</summary>
    public IReadOnlyList<ShellType> ShellTypes { get; set; } = [];

    /// <summary>How long an ammunition pickup normally takes to come back.</summary>
    public float NormalPickupSeconds { get; set; }

    /// <summary>Whether the pointer can be on the handle. A captured mouse has a position too, but must not count.</summary>
    public Func<bool> IsPointerFree { get; set; } = () => false;

    /// <summary>Whether the round is still open and has enemies.</summary>
    public Func<bool> CanResetEnemies { get; set; } = () => false;

    /// <summary>The normal number of enemies and the number of enemy starts on each map that can be read.</summary>
    private readonly Dictionary<string, (int Normal, int Starts)> _enemyCounts = [];

    /// <summary>The normal number of power-ups on each map that can be read.</summary>
    private readonly Dictionary<string, int> _powerUpCounts = [];

    /// <summary>Show the current settings in the controls, one for each control.</summary>
    private readonly List<Action> _refreshers = [];

    private Control _drawer = null!;
    private Control _window = null!;
    private Control _handle = null!;
    private Label _handleText = null!;
    private OptionButton _maps = null!;
    private ScrollContainer _scroll = null!;
    private Control _settings = null!;
    private Button _resetEnemies = null!;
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

    private (int Normal, int Starts) EnemyCounts => _enemyCounts.GetValueOrDefault(Settings.MapPath ?? NormalMap);
    private int EnemiesToPlace => Settings.EnemiesToPlace(EnemyCounts.Normal, EnemyCounts.Starts);

    private int NormalPowerUps => _powerUpCounts.GetValueOrDefault(Settings.MapPath ?? NormalMap);
    private int PowerUpsToPlace => Settings.PowerUps.OnMap ?? NormalPowerUps;

    public override void _Ready()
    {
        _drawer = GetNode<Control>("%Drawer");
        _window = GetNode<Control>("%Window");
        _handle = GetNode<Control>("%Handle");
        _handleText = GetNode<Label>("%HandleText");
        _maps = GetNode<OptionButton>("%Maps");
        _scroll = GetNode<ScrollContainer>("%Scroll");
        _settings = GetNode<Control>("%Settings");
        _resetEnemies = GetNode<Button>("%ResetEnemies");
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
        AddSlider(live, "Chase without sight", 1f, () => 20f,
            () => Settings.ChaseBlindSeconds ?? EnemyTank.NormalChaseBlindSeconds,
            value => Settings.ChaseBlindSeconds = value == EnemyTank.NormalChaseBlindSeconds ? null : value,
            value => $"{value} s");
        AddSlider(live, "Sight shrinks in", 0f, () => 10f,
            () => Settings.SightShrinkSeconds ?? EnemyTank.NormalSightShrinkSeconds,
            value => Settings.SightShrinkSeconds = value == EnemyTank.NormalSightShrinkSeconds ? null : value,
            value => $"{value} s", step: 0.5f);
        AddToggle(live, "Enemies hold fire",
            () => Settings.EnemiesHoldFire, on => Settings.EnemiesHoldFire = on);
        AddToggle(live, "Player cannot be destroyed",
            () => Settings.PlayerInvulnerable, on => Settings.PlayerInvulnerable = on);
        AddShotSpread(live);

        var nextRound = GetNode<Container>("%NextRound");
        AddSlider(nextRound, "Enemies (elimination)", 0f, () => EnemyCounts.Starts,
            () => EnemiesToPlace,
            value => Settings.Enemies = value == EnemyCounts.Normal ? null : (int)value,
            value => $"{value} of {EnemyCounts.Starts}");

        AddShells();
        AddPowerUps();
        AddMines();
        AddSurvival();
        AddSiege();

        // The open list is a window of its own, which keeps the keys to itself.
        _maps.GetPopup().WindowInput += @event => TogglePointerMode(@event);
        _maps.ItemSelected += index => Change(() =>
        {
            // The keyboard can pick a disabled entry. The refresh then shows the old choice again.
            string path = _maps.GetItemMetadata((int)index).AsString();
            if (_enemyCounts.ContainsKey(path))
            {
                Settings.MapPath = path == NormalMap ? null : path;
            }
        });
        _refreshers.Add(ShowChosenMap);
        ConnectButton("%ResetEnemies", () => EmitSignal(SignalName.EnemiesResetRequested));
        ConnectButton("%NewRound", StartNewRound);
        ConnectButton("%BackToNormal", () =>
        {
            Settings = new GameSettings();
            StartNewRound();
        });
        ConnectButton("%Close", () => EndPointerMode());
        SetSlide(0f);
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
            if (!_isOut)
            {
                ReleaseKeyboard();
            }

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

        if (_window.Visible)
        {
            _resetEnemies.Disabled = !CanResetEnemies();
            FitHeight();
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
        ReleaseKeyboard();
        _maps.GetPopup().Hide();
        _isOut = false;
        _isPressed = false;
        SetSlide(0f);
        _isHiding = false;
    }

    /// <summary>Otherwise the arrows and Space would still change the setting used last.</summary>
    private void ReleaseKeyboard()
    {
        Control? focused = _window.GetViewport().GuiGetFocusOwner();
        if (focused is not null && _window.IsAncestorOf(focused))
        {
            focused.ReleaseFocus();
        }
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

    /// <summary>Makes the settings as high as their rows, up to the height of the drawer. Beyond that they scroll.</summary>
    private void FitHeight()
    {
        // Not the size of the drawer, because a panel that is too high stretches it.
        float room = _drawer.GetViewportRect().Size.Y + _drawer.OffsetBottom - _drawer.OffsetTop;
        float others = _window.GetCombinedMinimumSize().Y - _scroll.GetCombinedMinimumSize().Y;
        float height = Mathf.Min(_settings.GetCombinedMinimumSize().Y, room - others);
        _scroll.CustomMinimumSize = new Vector2(0f, height);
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
        // A number chosen on another map can be the normal one here.
        int? enemies = EnemiesToPlace == EnemyCounts.Normal ? null : Settings.Enemies;
        int? powerUps = PowerUpsToPlace == NormalPowerUps ? null : Settings.PowerUps.OnMap;
        bool isNormal = (Settings with
        {
            Enemies = enemies,
            PowerUps = Settings.PowerUps with { OnMap = powerUps },
        }).IsNormal;
        _handleText.Text = isNormal ? "P" : "Test\nsettings\non (P)";
        _handleText.Modulate = isNormal ? HandleColor : ReminderColor;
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

    /// <summary>A slider that counts in steps from its least value. The highest value is read again on every refresh, because it can change.</summary>
    private void AddSlider(
        Container rows, string text, float least, Func<float> most,
        Func<float> read, Action<float> write, Func<float, string> format, float step = 1f)
    {
        var slider = new HSlider
        {
            MinValue = least,
            Step = step,
            CustomMinimumSize = new Vector2(100f, 0f),
            Scrollable = false, // the wheel scrolls the panel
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

    /// <summary>Adds the random error of the shots, the same for the player and the enemies.</summary>
    private void AddShotSpread(Container rows)
    {
        AddToggle(rows, "Shots spread",
            () => Settings.ShotSpread.IsOn, on => Settings.ShotSpread.IsOn = on);
        AddSlider(rows, "Spread standing still", 0f, () => 5f,
            () => Settings.ShotSpread.StillDegrees, value => Settings.ShotSpread.StillDegrees = value,
            value => $"{value}\u00b0", step: 0.25f);
        AddSlider(rows, "Spread at full speed", 0f, () => 15f,
            () => Settings.ShotSpread.MovingDegrees, value => Settings.ShotSpread.MovingDegrees = value,
            value => $"{value}\u00b0", step: 0.5f);
        AddSlider(rows, "Spread narrows in", 0f, () => 3f,
            () => Settings.ShotSpread.SettleSeconds, value => Settings.ShotSpread.SettleSeconds = value,
            value => $"{value} s", step: 0.25f);
    }

    /// <summary>Adds the player's shells and the values that count for the next shot or pickup.</summary>
    private void AddShells()
    {
        AddStartShells("Heavy at the start", 0, value => Settings.StartShells.Heavy = value);
        AddStartShells("Standard at the start", 1, value => Settings.StartShells.Standard = value);
        AddStartShells("Light at the start", 2, value => Settings.StartShells.Light = value);

        var next = GetNode<Container>("%ShellsNext");
        AddSlider(next, "Gravity (all shells)", 0f, () => MostShellGravityPercent,
            () => Settings.ShellGravityPercent ?? 100,
            value => Settings.ShellGravityPercent = value == 100f ? null : (int)value,
            value => $"{value} %", step: 10f);
        AddSlider(next, "New pickup after", 1f, () => 60f,
            () => Settings.PickupReturnSeconds ?? NormalPickupSeconds,
            value => Settings.PickupReturnSeconds = value == NormalPickupSeconds ? null : value,
            value => $"{value} s");
    }

    private void AddStartShells(string text, int type, Action<int?> write)
    {
        int Normal() => ShellTypes[type].StartAmount;
        AddSlider(GetNode<Container>("%ShellsNextRound"), text, 0f, () => 3 * Normal(),
            () => Settings.StartShells.AmountOf(type, Normal()),
            value => write(value == Normal() ? null : (int)value),
            value => $"{value}");
    }

    /// <summary>Adds the power-ups, which are read when a round starts, and their values, which are read when a tank takes one.</summary>
    private void AddPowerUps()
    {
        var nextRound = GetNode<Container>("%PowerUpsNextRound");
        AddToggle(nextRound, "Power-ups on the map",
            () => Settings.PowerUpsOn, on => Settings.PowerUpsOn = on);
        AddSlider(nextRound, "Number on the map", 0f, () => PowerUpValues.MostOnMap,
            () => PowerUpsToPlace,
            value => Settings.PowerUps.OnMap = value == NormalPowerUps ? null : (int)value,
            value => $"{value}");

        var nextTaken = GetNode<Container>("%PowerUpsNextTaken");
        AddSlider(nextTaken, "Time they last", 1f, () => 60f,
            () => Settings.PowerUps.DurationSeconds, value => Settings.PowerUps.DurationSeconds = (int)value,
            value => $"{value} s");
        AddSlider(nextTaken, "Speed", 100f, () => 300f,
            () => Settings.PowerUps.SpeedPercent, value => Settings.PowerUps.SpeedPercent = (int)value,
            value => $"{value} %", step: 10f);
        AddSlider(nextTaken, "Power (damage)", 100f, () => 400f,
            () => Settings.PowerUps.PowerPercent, value => Settings.PowerUps.PowerPercent = (int)value,
            value => $"{value} %", step: 10f);
        AddSlider(nextTaken, "Fire rate", 100f, () => 400f,
            () => Settings.PowerUps.FireRatePercent, value => Settings.PowerUps.FireRatePercent = (int)value,
            value => $"{value} %", step: 10f);
        AddSlider(nextTaken, "Shield", 1f, () => 10f,
            () => Settings.PowerUps.ShieldHits, value => Settings.PowerUps.ShieldHits = (int)value,
            value => value == 1f ? "1 hit" : $"{value} hits");
        AddSlider(nextTaken, "Repair (hit points)", 1f, () => 8f,
            () => Settings.PowerUps.RepairHitPoints, value => Settings.PowerUps.RepairHitPoints = (int)value,
            value => $"{value}");
        AddSlider(nextTaken, "New one after", 1f, () => 60f,
            () => Settings.PowerUps.ReturnSeconds, value => Settings.PowerUps.ReturnSeconds = (int)value,
            value => $"{value} s");
    }

    /// <summary>Adds the values of the mines, which are the same in both modes.</summary>
    private void AddMines()
    {
        var rows = GetNode<Container>("%MineSettings");
        AddSlider(rows, "Kills for a mine", 1f, () => 5f,
            () => Settings.Mines.KillsPerMine, value => Settings.Mines.KillsPerMine = (int)value,
            value => $"{value}");
        AddSlider(rows, "Most mines held", 1f, () => 9f,
            () => Settings.Mines.MostHeld, value => Settings.Mines.MostHeld = (int)value,
            value => $"{value}");
        AddSlider(rows, "Damage", 0f, () => 10f,
            () => Settings.Mines.Damage, value => Settings.Mines.Damage = (int)value,
            value => $"{value}");
        AddSlider(rows, "Freeze time", 0f, () => 15f,
            () => Settings.Mines.FreezeSeconds, value => Settings.Mines.FreezeSeconds = (int)value,
            value => $"{value} s");
    }

    /// <summary>Adds the values of survival. A run keeps the ones it started with.</summary>
    private void AddSurvival()
    {
        var rows = GetNode<Container>("%SurvivalSettings");
        AddSlider(rows, "First level", 1f, () => 9f,
            () => Settings.Survival.FirstLevel, value => Settings.Survival.FirstLevel = (int)value,
            value => $"{value}");
        AddSlider(rows, "Enemies at level 1", 1f, () => SurvivalRun.MostEnemies,
            () => Settings.Survival.Enemies, value => Settings.Survival.Enemies = (int)value,
            value => $"{value}");
        AddSlider(rows, "Kills per map", 1f, () => 30f,
            () => Settings.Survival.Kills, value => Settings.Survival.Kills = (int)value,
            value => $"{value}");
        AddSlider(rows, "More kills per level", 0f, () => 20f,
            () => Settings.Survival.MoreKills, value => Settings.Survival.MoreKills = (int)value,
            value => $"{value}");
        AddToggle(rows, "Keep damage and shells between maps",
            () => Settings.Survival.KeepsCondition, on => Settings.Survival.KeepsCondition = on);
    }

    /// <summary>Adds the values of a siege. A run keeps the ones it started with.</summary>
    private void AddSiege()
    {
        var rows = GetNode<Container>("%SiegeSettings");
        AddSlider(rows, "Lives", 1f, () => 9f,
            () => Settings.Siege.Lives, value => Settings.Siege.Lives = (int)value,
            value => $"{value}");
        AddSlider(rows, "Enemies per section", 0f, () => 8f,
            () => Settings.Siege.EnemiesPerSection, value => Settings.Siege.EnemiesPerSection = (int)value,
            value => $"{value}");
        AddSlider(rows, "Enemies wake within", 0f, () => 40f,
            () => Settings.Siege.WakeMeters, value => Settings.Siege.WakeMeters = (int)value,
            value => $"{value} m");
        AddSlider(rows, "Most go up to", 2f, () => 60f,
            () => Settings.Siege.StayMeters, value => Settings.Siege.StayMeters = (int)value,
            value => $"{value} m");
        AddSlider(rows, "Followers go up to", 2f, () => 60f,
            () => Settings.Siege.FollowMeters, value => Settings.Siege.FollowMeters = (int)value,
            value => $"{value} m");
        AddSlider(rows, "Share of followers", 0f, () => 100f,
            () => Settings.Siege.FollowPercent, value => Settings.Siege.FollowPercent = (int)value,
            value => $"{value} %");
        AddSlider(rows, "Points for kills", 0f, () => 5f,
            () => Settings.Siege.KillFactor, value => Settings.Siege.KillFactor = (int)value,
            value => $"x{value}");
        AddSlider(rows, "Red strip: warning", 0f, () => 10f,
            () => Settings.Siege.WarningSeconds, value => Settings.Siege.WarningSeconds = (int)value,
            value => $"{value} s");
        AddSlider(rows, "Red strip: hit every", 1f, () => 10f,
            () => Settings.Siege.HarmSeconds, value => Settings.Siege.HarmSeconds = (int)value,
            value => $"{value} s");
        AddSlider(rows, "Power-ups ahead", 0f, () => 5f,
            () => Settings.Siege.PowerUpsAhead, value => Settings.Siege.PowerUpsAhead = (int)value,
            value => $"{value}");
        AddSlider(rows, "Items lie within", 20f, () => 200f,
            () => Settings.Siege.AheadMeters, value => Settings.Siege.AheadMeters = (int)value,
            value => $"{value} m", step: 10f);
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
        _enemyCounts.Clear();
        _powerUpCounts.Clear();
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
                MapData map = MapParser.Parse(FileAccess.GetFileAsString(path));
                _enemyCounts[path] = (map.NormalEnemies, map.Enemies.Count);
                _powerUpCounts[path] = PowerUpValues.NormalOnMap(map.Width * map.Height);
            }
            catch (FormatException)
            {
                _maps.SetItemText(index, $"{name} (not a valid map)");
                _maps.SetItemDisabled(index, true);
            }
        }

        if (Settings.MapPath is { } chosen && !_enemyCounts.ContainsKey(chosen))
        {
            Settings.MapPath = null;
            ShowHandle();
        }
    }
}
