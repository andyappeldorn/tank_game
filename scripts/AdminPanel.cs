using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using TankGame.Core;

namespace TankGame;

/// <summary>
/// Switches that change the game's behavior for testing. Only in debug builds. A page of the menu that Escape
/// opens: Main opens it when that menu asks for it.
/// A new switch needs a property in <see cref="GameSettings"/>, one call to <see cref="AddToggle"/> or
/// <see cref="AddSlider"/> in <see cref="_Ready"/>, and one line in Main.ApplySettings.
/// </summary>
public partial class AdminPanel : CanvasLayer
{
    private const string MapFolder = "res://maps";

    /// <summary>Emitted when the player leaves the page, to go back to the menu.</summary>
    [Signal] public delegate void ClosedEventHandler();

    /// <summary>Emitted when a setting changes, also one that waits for the next round.</summary>
    [Signal] public delegate void SettingsChangedEventHandler();

    [Signal] public delegate void NewRoundRequestedEventHandler();

    /// <summary>Emitted when all enemies should go back to how they started this round.</summary>
    [Signal] public delegate void EnemiesResetRequestedEventHandler();

    /// <summary>Room left above and below the page, in pixels.</summary>
    [Export] public float Margin { get; set; } = 16f;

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
                ShowReminder();
            }
        }
    } = "";

    /// <summary>The normal map is the route of a siege, which is not a map for the other modes. Set it before the map.</summary>
    public bool IsNormalSiege { get; set; }

    /// <summary>The player's shells, which have the normal amounts.</summary>
    public IReadOnlyList<ShellType> ShellTypes { get; set; } = [];

    /// <summary>How long an ammunition pickup normally takes to come back.</summary>
    public float NormalPickupSeconds { get; set; }

    /// <summary>Whether the round is still open and has enemies.</summary>
    public Func<bool> CanResetEnemies { get; set; } = () => false;

    /// <summary>The normal number of enemies and the number of enemy starts on each map that can be read.</summary>
    private readonly Dictionary<string, (int Normal, int Starts)> _enemyCounts = [];

    /// <summary>The normal number of power-ups on each map that can be read.</summary>
    private readonly Dictionary<string, int> _powerUpCounts = [];

    /// <summary>Show the current settings in the controls, one for each control.</summary>
    private readonly List<Action> _refreshers = [];

    private Control _window = null!;
    private Control _reminder = null!;
    private Button _close = null!;
    private OptionButton _maps = null!;
    private ScrollContainer _scroll = null!;
    private Control _settings = null!;
    private Button _resetEnemies = null!;
    private bool _refreshing;

    /// <summary>The page is being hidden. Godot then releases a held button, which would count as a click.</summary>
    private bool _isHiding;

    private (int Normal, int Starts) EnemyCounts => _enemyCounts.GetValueOrDefault(Settings.MapPath ?? NormalMap);
    private int EnemiesToPlace => Settings.EnemiesToPlace(EnemyCounts.Normal, EnemyCounts.Starts);

    private int NormalPowerUps => _powerUpCounts.GetValueOrDefault(Settings.MapPath ?? NormalMap);
    private int PowerUpsToPlace => Settings.PowerUps.OnMap ?? NormalPowerUps;

    public override void _Ready()
    {
        _window = GetNode<Control>("%Window");
        _reminder = GetNode<Control>("%Reminder");
        _close = GetNode<Button>("%Close");
        _maps = GetNode<OptionButton>("%Maps");
        _scroll = GetNode<ScrollContainer>("%Scroll");
        _settings = GetNode<Control>("%Settings");
        _resetEnemies = GetNode<Button>("%ResetEnemies");
        if (!OS.IsDebugBuild())
        {
            Hide();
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
        ConnectButton("%Close", Close);
    }

    /// <summary>Shows the page. The game must be paused, with the pointer free.</summary>
    public void Open()
    {
        ListMaps();
        Refresh();
        _window.Show();
        _close.GrabFocus();
    }

    public override void _Process(double delta)
    {
        if (_window.Visible)
        {
            _resetEnemies.Disabled = !CanResetEnemies();
            FitHeight();
        }
    }

    public override void _Input(InputEvent @event)
    {
        if (_window.Visible && @event.IsActionPressed("ui_cancel"))
        {
            GetViewport().SetInputAsHandled();
            Close();
        }
    }

    private void Close()
    {
        HidePage();
        EmitSignal(SignalName.Closed);
    }

    private void HidePage()
    {
        _isHiding = true;
        _maps.GetPopup().Hide();
        _window.Hide();
        _isHiding = false;
    }

    /// <summary>Makes the settings as high as their rows, up to the height of the screen. Beyond that they scroll.</summary>
    private void FitHeight()
    {
        float room = _window.GetViewportRect().Size.Y - 2f * Margin;
        float others = _window.GetCombinedMinimumSize().Y - _scroll.GetCombinedMinimumSize().Y;
        float height = Mathf.Min(_settings.GetCombinedMinimumSize().Y, room - others);
        _scroll.CustomMinimumSize = new Vector2(0f, height);
    }

    private void StartNewRound()
    {
        // The scene is about to be replaced, so take no more input.
        HidePage();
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

    /// <summary>Tells during the game that a setting is not normal.</summary>
    private void ShowReminder()
    {
        // A number chosen on another map can be the normal one here.
        int? enemies = EnemiesToPlace == EnemyCounts.Normal ? null : Settings.Enemies;
        int? powerUps = PowerUpsToPlace == NormalPowerUps ? null : Settings.PowerUps.OnMap;
        bool isNormal = (Settings with
        {
            Enemies = enemies,
            PowerUps = Settings.PowerUps with { OnMap = powerUps },
        }).IsNormal;
        _reminder.Visible = !isNormal;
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
        ShowReminder();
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
            if (IsNormalSiege && path == NormalMap)
            {
                _maps.SetItemText(index, "siege (normal)");
                _enemyCounts[path] = (0, 0);
                _powerUpCounts[path] = PowerUpValues.NormalOnMap(0);
                continue;
            }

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
            ShowReminder();
        }
    }
}
