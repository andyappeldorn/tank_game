using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using TankGame.Core;

namespace TankGame;

/// <summary>Loads the map, places the player, enemies and targets, spawns shells, runs the player's view and ends the round.</summary>
public partial class Main : Node3D
{
    /// <summary>The shells in the air that enemies fired.</summary>
    private const string EnemyShells = "enemy_shells";

    [Export(PropertyHint.File, "*.txt")] public string MapPath { get; set; } = MapOrder.First;

    /// <summary>The shell that enemies fire. The player chooses one of its own.</summary>
    [Export] public PackedScene ShellScene { get; set; } = null!;
    [Export] public PackedScene TargetScene { get; set; } = null!;
    [Export] public PackedScene MineScene { get; set; } = null!;

    [Export(PropertyHint.File, "*.tscn")] public string MainMenuPath { get; set; } = "res://scenes/MainMenu.tscn";

    /// <summary>The enemy types. Each round shuffles them and deals them out to the enemy starts.</summary>
    [Export] public Godot.Collections.Array<PackedScene> EnemyScenes { get; set; } = [];

    /// <summary>Repeats the same choice of enemies and of the places they patrol. Zero chooses at random.</summary>
    [Export] public int EnemySeed { get; set; }

    /// <summary>How long the game runs on after the last tank is destroyed, so that the explosion can be seen.</summary>
    [Export] public float EndPauseSeconds { get; set; } = 1f;

    /// <summary>The map of this round.</summary>
    private string _playedMap = "";

    private PlayerTank _player = null!;
    private ChaseCamera _camera = null!;
    private AimLine _aimLine = null!;
    private SoundEffects _sounds = null!;
    private Hud _hud = null!;
    private Round _round = null!;

    /// <summary>The survival run's part of this round. Null in elimination.</summary>
    private SurvivalRound? _survival;

    /// <summary>The siege's part of this round. Null in the other modes.</summary>
    private SiegeRound? _siege;
    private bool _ending;

    /// <summary>The enemies of this round, with the values that the test settings replace.</summary>
    private readonly List<(EnemyTank Tank, float SightRange, float ShrinkSeconds, float BlindSeconds, bool HoldFire)> _enemies = [];

    /// <summary>What each enemy of this round was made from, so that a reset can make it again.</summary>
    private readonly List<EnemyStart> _starts = [];

    /// <summary>The player, then the enemies. The enemies share this list.</summary>
    private readonly List<Tank> _tanks = [];

    private MapBuilder _builder = null!;
    private PathGrid _paths = null!;
    private ShellValues _enemyShell;
    private Terrain _ground = Terrain.Flat;

    /// <summary>The result is shown and the game stays paused until the next round.</summary>
    private bool _isFrozen;

    /// <summary>The admin panel has the pointer, so clicks must not take the mouse back.</summary>
    private bool _isPointerMode;

    public override void _Ready()
    {
        // The pause belongs to the tree, so it outlasts the reload that starts a new round.
        GetTree().Paused = false;

        UseChosenTank();
        _player = GetNode<PlayerTank>("PlayerTank");
        _camera = GetNode<ChaseCamera>("ChaseCamera");
        _aimLine = GetNode<AimLine>("AimLine");
        _sounds = GetNode<SoundEffects>("SoundEffects");
        _hud = GetNode<Hud>("Hud");
        _builder = GetNode<MapBuilder>("Map");
        PlayerControls.ApplyTo(_player);
        JoinSurvivalRun();
        JoinSiege();

        ConnectAdminPanel();
        ConnectPauseMenu();

        _playedMap = _siege?.RoutePath ?? _survival?.Run.MapPath ?? AdminPanel.Settings.MapPath ?? BattleChoice.MapPath ?? MapPath;
        if (!Godot.FileAccess.FileExists(_playedMap))
        {
            GD.PushError($"Map not found: {_playedMap}");
            return;
        }

        string text = Godot.FileAccess.GetFileAsString(_playedMap);
        MapData map = _siege?.ReadRoute(text) ?? MapParser.Parse(text);
        _builder.Build(map);
        _ground = map.TerrainFor(_builder.CellSize);
        _player.Ground = _ground;
        _camera.Ground = _ground;

        // Physics moves the tank on the next tick, and until then sees it where the scene has it: far below the
        // map, so that it cannot take a pickup there.
        _player.GlobalPosition = _builder.ToGlobal(
            _builder.CellCenter(map, map.PlayerColumn, map.PlayerRow));
        _player.ResetPhysicsInterpolation();
        foreach ((int column, int row) in map.Targets)
        {
            var target = TargetScene.Instantiate<Target>();
            target.Position = _builder.CellCenter(map, column, row);
            _builder.AddChild(target);
        }

        StartRound(SpawnEnemies(map));
        ApplySettings();
        var pickups = GetNode<PickupSpawner>("Pickups");
        var powerUps = GetNode<PowerUpSpawner>("PowerUpSpawner");
        _siege?.KeepAhead(pickups, powerUps);
        pickups.Begin(_builder, map, _player);
        if (AdminPanel.Settings.PowerUpsOn || _survival is not null || _siege is not null)
        {
            powerUps.AlwaysHasRepair = _survival is not null || _siege is not null;
            powerUps.Begin(_builder, map, _player, pickups);
        }

        _player.Fired += (pivot, muzzle) => SpawnShell(_player.LoadedShell.Scene, _player, pivot, muzzle);
        _player.MineDropped += SpawnMine;
        _player.Destroyed += () => _sounds.PlayExplosion(_player.GlobalPosition);
        _aimLine.Follow(_player, _ground);
        _player.ShotRandom = EnemySeed == 0 ? new Random() : ShotSpread.RandomFor(EnemySeed);
        SetMouseCaptured(true);
    }

    public override void _Input(InputEvent @event)
    {
        if (_isPointerMode)
        {
            return;
        }

        if (!_player.GunEnabled && @event is InputEventMouseButton { Pressed: true })
        {
            // This click only takes the mouse back. It must not fire.
            SetMouseCaptured(true);
            GetViewport().SetInputAsHandled();
        }
    }

    public override void _Notification(int what)
    {
        // Clicking back into the window then only takes the mouse back.
        if (what == NotificationApplicationFocusOut && IsNodeReady())
        {
            SetMouseCaptured(false);
        }
        else if (what == NotificationApplicationFocusIn && IsNodeReady()
            && !_player.GunEnabled && !_isPointerMode && !GetTree().Paused)
        {
            // The keys work at once. The mouse waits for its click.
            SetMouseCaptured(false, keysOnly: true);
        }
        else if (what == NotificationWMCloseRequest)
        {
            // Closing the game ends a run too, and its score counts.
            EndRun();
        }
    }

    public override void _Process(double delta)
    {
        _camera.Follow(_player.GetGlobalTransformInterpolated().Origin, _player.AimYaw, (float)delta);
        _aimLine.SpreadDegrees = _player.SpreadDegrees;
    }

    private void SetMouseCaptured(bool captured, bool keysOnly = false)
    {
        Input.MouseMode = captured ? Input.MouseModeEnum.Captured : Input.MouseModeEnum.Visible;
        _player.GunEnabled = captured;
        _player.KeysOnly = keysOnly;
    }

    private void JoinSurvivalRun()
    {
        if (BattleChoice.Mode != PlayMode.Survival)
        {
            return;
        }

        _survival = GetNode<SurvivalRound>("SurvivalRound");
        _survival.PlaceEnemy = (scene, position, rotation, seed) =>
        {
            EnemyTank enemy = PlaceEnemy(new EnemyStart(scene, position, rotation, seed));
            ApplySettings();
            return enemy;
        };
        _survival.RemoveEnemy = RemoveEnemy;
        _survival.JoinRun();
        _player.Mines = _survival.Run.Mines;
        if (_survival.Run.Condition is { } condition)
        {
            _player.StartWith(condition);
        }
    }

    private void JoinSiege()
    {
        if (BattleChoice.Mode != PlayMode.Siege)
        {
            return;
        }

        _siege = GetNode<SiegeRound>("SiegeRound");
        _siege.PlaceEnemy = (scene, position, rotation, seed, prepare) =>
        {
            EnemyTank enemy = PlaceEnemy(new EnemyStart(scene, position, rotation, seed), prepare);
            ApplySettings();
            return enemy;
        };
        _siege.RemoveEnemy = RemoveEnemy;
        _siege.GoalReached += EndRoundIfDecided;
        _siege.JoinRun();
        _player.Mines = _siege.Run.Mines;
    }

    /// <summary>The panel removes itself from release builds, so it is not kept.</summary>
    private void ConnectAdminPanel()
    {
        var panel = GetNode<AdminPanel>("AdminPanel");
        panel.NormalMap = _survival is null ? BattleChoice.MapPath ?? MapPath : MapOrder.First;
        panel.ShellTypes = _player.ShellTypes;
        panel.NormalPickupSeconds = GetNode<PickupSpawner>("Pickups").ReturnSeconds;
        panel.IsPointerFree = () => !_player.GunEnabled;
        panel.PointerModeStarted += () =>
        {
            _isPointerMode = true;
            SetMouseCaptured(false);
            GetTree().Paused = _isFrozen || panel.PausesGame;
        };
        panel.PointerModeEnded += keepPointerFree =>
        {
            _isPointerMode = false;
            GetTree().Paused = _isFrozen;
            SetMouseCaptured(!_isFrozen && !keepPointerFree, keysOnly: !_isFrozen && keepPointerFree);
        };
        panel.SettingsChanged += ApplySettings;
        panel.NewRoundRequested += Restart;
        panel.CanResetEnemies = CanResetEnemies;
        panel.EnemiesResetRequested += ResetEnemies;
    }

    /// <summary>Puts the tank from the main menu in the place of the normal one.</summary>
    private void UseChosenTank()
    {
        if (BattleChoice.TankPath is not { } path)
        {
            return;
        }

        Node normal = GetNode("PlayerTank");
        int place = normal.GetIndex();
        StringName name = normal.Name;
        Vector3 position = ((Node3D)normal).Position;
        RemoveChild(normal);
        normal.Free();

        var chosen = GD.Load<PackedScene>(path).Instantiate<PlayerTank>();
        chosen.Name = name;
        chosen.Position = position;
        AddChild(chosen);
        MoveChild(chosen, place);
    }

    /// <summary>The menu stands above the admin panel, which must not react or go on with the game meanwhile.</summary>
    private void ConnectPauseMenu()
    {
        var menu = GetNode<PauseMenu>("PauseMenu");
        var panel = GetNode<AdminPanel>("AdminPanel");
        menu.CanOpen = () => !_isPointerMode;
        if (_survival is not null || _siege is not null)
        {
            menu.RestartText = "Restart run";
        }

        menu.Opened += () =>
        {
            if (_siege is not null)
            {
                menu.RestartText = _siege.Run.CanGoOn ? "Go on" : "Restart run";
            }

            SetPanelMode(panel, ProcessModeEnum.Disabled);
            SetMouseCaptured(false);
            GetTree().Paused = true;
        };
        menu.Resumed += () =>
        {
            SetPanelMode(panel, ProcessModeEnum.Always);
            GetTree().Paused = _isFrozen;
            SetMouseCaptured(!_isFrozen);
        };
        menu.ControlsChanged += () =>
        {
            PlayerControls.ApplyTo(_player);
            ShowShells();
            _hud.ShowKeys();
        };
        menu.RestartRequested += PlayAgain;
        menu.MainMenuRequested += () =>
        {
            EndRun();
            GetTree().ChangeSceneToFile(MainMenuPath);
        };
    }

    /// <summary>The panel is gone in release builds.</summary>
    private static void SetPanelMode(AdminPanel panel, ProcessModeEnum mode)
    {
        if (IsInstanceValid(panel))
        {
            panel.ProcessMode = mode;
        }
    }

    /// <summary>Applies the settings that work on a running round. The map and the number of enemies are read when it starts.</summary>
    private void ApplySettings()
    {
        GameSettings settings = AdminPanel.Settings;
        if (_survival is not null && !(settings with { Enemies = null }).IsNormal) // that one is for elimination
        {
            _survival.Run.WasTested = true;
        }

        _siege?.NoteSettings(settings);
        _player.IsInvulnerable = settings.PlayerInvulnerable;
        ShowMines();
        foreach ((EnemyTank enemy, float sightRange, float shrinkSeconds, float blindSeconds, bool holdFire) in _enemies)
        {
            enemy.SightRange = settings.SightRange ?? sightRange;
            enemy.SightShrinkSeconds = settings.SightShrinkSeconds ?? shrinkSeconds;
            enemy.ChaseBlindSeconds = settings.ChaseBlindSeconds ?? blindSeconds;
            enemy.HoldFire = settings.EnemiesHoldFire || holdFire;
        }
    }

    private void StartRound(int enemies)
    {
        _round = new Round(enemies);
        _player.Damaged += ShowHitPoints;
        _player.Repaired += ShowHitPoints;
        _player.Destroyed += () =>
        {
            _round.PlayerDestroyed();
            _survival?.Run.PlayerDestroyed();
            _siege?.Run.PlayerDestroyed();
            EndRoundIfDecided();
        };
        _hud.RestartRequested += PlayAgain;
        _hud.NextMapRequested += StartNextMap;

        _player.ShellSelected += ShowShells;
        _player.ShellAmountsChanged += ShowShells;
        _player.MinesChanged += ShowMines;
        ShowShells();

        ShowHitPoints();
        _hud.FollowPowerUps(_player.PowerUps);
        if (_survival is not null)
        {
            _hud.ShowSurvival(_survival.Run);
        }
        else if (_siege is not null)
        {
            _siege.ShowRun();
        }
        else if (enemies > 0)
        {
            _hud.ShowEnemiesLeft(enemies);
        }
        else
        {
            _hud.HideEnemies();
        }
    }

    private void ShowHitPoints() => _hud.ShowHitPoints(_player.CurrentHitPoints, _player.HitPoints);

    private void ShowShells() => _hud.ShowShells(
        _player.ShellTypes.Select((type, index) =>
            (PlayerControls.NameOf(PlayerTank.ShellActions[index]), type.DisplayName, _player.ShellsLeft(index))),
        _player.LoadedShellIndex);

    private void ShowMines() => _hud.ShowMines(_player.Mines, AdminPanel.Settings.Mines);

    private void OnEnemyDestroyed()
    {
        _player.CountKill();
        _round.EnemyDestroyed();
        if (_siege is not null)
        {
            _siege.ShowRun();
        }
        else if (_survival is null)
        {
            _hud.ShowEnemiesLeft(_round.EnemiesLeft);
        }
        else
        {
            _hud.ShowSurvival(_survival.Run);
        }

        EndRoundIfDecided();
    }

    /// <summary>The result is final from here on, but the game runs on for a moment before it freezes.</summary>
    private void EndRoundIfDecided()
    {
        if ((_siege?.Run.State ?? _survival?.Run.State ?? _round.State) == RoundState.Playing || _ending)
        {
            return;
        }

        _ending = true;
        var timer = new Timer { OneShot = true, ProcessCallback = Timer.TimerProcessCallback.Physics };
        timer.Timeout += EndRound;
        AddChild(timer);
        timer.Start(EndPauseSeconds);
    }

    /// <summary>Freezes the game and shows the result. The HUD keeps running and waits for a key to go on.</summary>
    private void EndRound()
    {
        _isFrozen = true;
        if (_siege is not null)
        {
            _siege.ShowResult(_player.DisplayName);
        }
        else if (_survival is null)
        {
            _hud.ShowResult(_round.State, MapOrder.IsLast(_playedMap));
        }
        else
        {
            // A finished map is not the end of the run, so its score is not recorded yet.
            int? place = _survival.Run.State == RoundState.Lost ? _survival.EndRun(_player.DisplayName) : null;
            _hud.ShowSurvivalResult(_survival.Run, ScoreStore.Scores, place);
        }

        SetMouseCaptured(false);
        GetTree().Paused = true;
    }

    /// <summary>Goes on at the checkpoint of a siege when the player has another life, and starts over otherwise.</summary>
    private void PlayAgain()
    {
        if (_siege?.TryGoOn() == true)
        {
            GetTree().ReloadCurrentScene();
        }
        else
        {
            Restart();
        }
    }

    /// <summary>Ends a run of survival or siege, if one is being played, and records its score.</summary>
    private void EndRun()
    {
        _survival?.EndRun(_player.DisplayName);
        _siege?.EndRun(_player.DisplayName);
    }

    /// <summary>Starts over. In survival and in a siege this ends the run, and its score counts.</summary>
    private void Restart()
    {
        EndRun();
        GetTree().ReloadCurrentScene();
    }

    private void StartNextMap()
    {
        if (_siege is not null)
        {
            return;
        }

        if (_survival is not null)
        {
            _survival.Run.StartNextMap(_player.Condition);
            GetTree().ReloadCurrentScene();
            return;
        }

        BattleChoice.MapPath = MapOrder.Next(_playedMap);
        // A map chosen in the admin panel would win over the next one.
        AdminPanel.Settings.MapPath = null;
        Restart();
    }

    /// <summary>Returns how many enemies it placed.</summary>
    private int SpawnEnemies(MapData map)
    {
        PackedScene[] types = [.. EnemyScenes];
        if (types.Length == 0)
        {
            return 0;
        }

        var random = EnemySeed == 0 ? new Random() : new Random(EnemySeed);
        random.Shuffle(types);
        _paths = new PathGrid(map, _builder.CellSize);
        _enemyShell = ShellValues.Read(ShellScene);
        _builder.TreeFelled += _paths.Open;
        Vector3 start = _builder.CellCenter(map, map.PlayerColumn, map.PlayerRow);
        int count = _siege is not null ? 0 : _survival?.EnemiesAtOnce ?? AdminPanel.Settings.EnemiesToPlace(map.NormalEnemies, map.Enemies.Count);
        foreach ((int index, (int column, int row)) in SpawnRules.ChooseStarts(map.Enemies, count, random).Index())
        {
            Vector3 position = _builder.CellCenter(map, column, row);
            Vector3 toPlayer = start - position;
            var rotation = new Vector3(0f, Mathf.Atan2(-toPlayer.X, -toPlayer.Z), 0f);
            _starts.Add(new EnemyStart(types[index % types.Length], position, rotation, random.Next()));
        }

        PlaceEnemies();
        _survival?.Begin(_builder, map, _tanks, types, random);
        _siege?.Begin(_builder, _hud, _tanks, types, random);
        return count;
    }

    /// <summary>Makes new enemies from the starts of this round.</summary>
    private void PlaceEnemies()
    {
        _enemies.Clear();
        _tanks.Clear();
        _tanks.Add(_player);
        foreach (EnemyStart start in _starts)
        {
            PlaceEnemy(start);
        }
    }

    /// <param name="prepare">Called before the enemy is added to the scene.</param>
    private EnemyTank PlaceEnemy(EnemyStart start, Action<EnemyTank>? prepare = null)
    {
        var enemy = start.Scene.Instantiate<EnemyTank>();
        enemy.Position = start.Position;
        enemy.Rotation = start.Rotation;
        enemy.Fired += (pivot, muzzle) => SpawnShell(ShellScene, enemy, pivot, muzzle);
        enemy.Destroyed += () => _sounds.PlayExplosion(enemy.GlobalPosition);
        enemy.Destroyed += () => _survival?.Run.EnemyDestroyed(enemy.DisplayName, enemy.Points);
        enemy.Destroyed += () => _siege?.Run.EnemyDestroyed(enemy.DisplayName, enemy.Points);
        enemy.Destroyed += OnEnemyDestroyed;
        enemy.Prepare(_paths, _tanks, _enemyShell, start.Seed);
        enemy.Ground = _ground;
        prepare?.Invoke(enemy);
        _enemies.Add((enemy, enemy.SightRange, enemy.SightShrinkSeconds, enemy.ChaseBlindSeconds, enemy.HoldFire));
        _builder.AddChild(enemy);
        MoveToFreeCell(enemy);
        _tanks.Add(enemy);
        return enemy;
    }

    /// <summary>Frees an enemy. Call it between hits, not from one, so that no other enemy is going through the list.</summary>
    private void RemoveEnemy(EnemyTank enemy)
    {
        _enemies.RemoveAll(other => other.Tank == enemy);
        _tanks.Remove(enemy);
        enemy.QueueFree();
    }

    /// <summary>Moves a new enemy to the nearest free cell if another tank is in the way at its start.</summary>
    private void MoveToFreeCell(EnemyTank enemy)
    {
        MapData map = _paths.Map;
        (int Column, int Row) own = _builder.CellAt(map, enemy.Position);
        HashSet<(int Column, int Row)> taken = _paths.CellsWithin([.. _tanks.Select(tank => new Circle(
            new System.Numerics.Vector2(tank.GlobalPosition.X, tank.GlobalPosition.Z), enemy.Radius + tank.Radius))]);
        if (!taken.Contains(own))
        {
            return;
        }

        taken.UnionWith(_starts.Select(start => _builder.CellAt(map, start.Position)));
        (int column, int row) = SearchRules.NearestFree(map, own, taken);
        enemy.Position = _builder.CellCenter(map, column, row);
        enemy.ResetPhysicsInterpolation();
    }

    /// <summary>Not once the round is decided, because the result is final, and not in the other modes, where enemies come during it.</summary>
    private bool CanResetEnemies() => _survival is null && _siege is null && !_ending && _starts.Count > 0;

    /// <summary>Puts all enemies of this round back as they started and counts them again. The player is left as it is.</summary>
    private void ResetEnemies()
    {
        if (!CanResetEnemies())
        {
            return;
        }

        foreach (Node old in GetTree().GetNodesInGroup(EnemyShells).Concat(_enemies.Select(enemy => enemy.Tank)))
        {
            old.GetParent().RemoveChild(old);
            old.QueueFree();
        }

        PlaceEnemies();
        ApplySettings();
        _round = new Round(_starts.Count);
        _hud.ShowEnemiesLeft(_round.EnemiesLeft);
        foreach (EnemyTank enemy in _enemies.Select(enemy => enemy.Tank))
        {
            // The bar follows its tank in _Process, which does not run while the panel pauses the game.
            enemy.GetNode<HealthBar>("HealthBar")._Process(0d);
        }
    }

    private void SpawnShell(PackedScene scene, Tank shooter, Vector3 pivot, Vector3 muzzle)
    {
        var shell = scene.Instantiate<Shell>();
        shell.Struck += _sounds.PlayImpact;
        if (shooter.Team == Team.Enemy)
        {
            shell.AddToGroup(EnemyShells);
        }

        shell.Ground = _ground;
        AddChild(shell);
        shell.Launch(pivot, muzzle, shooter);
        _sounds.PlayShot(muzzle);
    }

    /// <summary>The mine is part of the map, so it stays when the enemies are reset and goes with the round.</summary>
    private void SpawnMine(Vector3 position)
    {
        var mine = MineScene.Instantiate<Mine>();
        mine.Position = _builder.ToLocal(position);
        if (!_ground.IsFlat)
        {
            mine.Basis = GroundGeometry.StandOn(_ground.FacingAt(position), Vector3.Forward);
        }

        mine.Exploded += _sounds.PlayExplosion;
        _builder.AddChild(mine);
    }

    private sealed record EnemyStart(PackedScene Scene, Vector3 Position, Vector3 Rotation, int Seed);
}
