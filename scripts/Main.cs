using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using TankGame.Core;

namespace TankGame;

/// <summary>Loads the map, places the player, enemies and targets, spawns shells, runs the player's view and ends the round.</summary>
public partial class Main : Node3D
{
    [Export(PropertyHint.File, "*.txt")] public string MapPath { get; set; } = "res://maps/basic.txt";
    [Export] public PackedScene ShellScene { get; set; } = null!;
    [Export] public PackedScene TargetScene { get; set; } = null!;

    /// <summary>The enemy types. Each round shuffles them and deals them out to the enemy starts.</summary>
    [Export] public Godot.Collections.Array<PackedScene> EnemyScenes { get; set; } = [];

    /// <summary>Repeats the same choice of enemies and of the places they patrol. Zero chooses at random.</summary>
    [Export] public int EnemySeed { get; set; }

    /// <summary>How long the game runs on after the last tank is destroyed, so that the explosion can be seen.</summary>
    [Export] public float EndPauseSeconds { get; set; } = 1f;

    private PlayerTank _player = null!;
    private ChaseCamera _camera = null!;
    private SoundEffects _sounds = null!;
    private Hud _hud = null!;
    private Round _round = null!;
    private bool _ending;

    public override void _Ready()
    {
        _player = GetNode<PlayerTank>("PlayerTank");
        _camera = GetNode<ChaseCamera>("ChaseCamera");
        _sounds = GetNode<SoundEffects>("SoundEffects");
        _hud = GetNode<Hud>("Hud");
        var builder = GetNode<MapBuilder>("Map");

        if (!Godot.FileAccess.FileExists(MapPath))
        {
            GD.PushError($"Map not found: {MapPath}");
            return;
        }

        MapData map = MapParser.Parse(Godot.FileAccess.GetFileAsString(MapPath));
        builder.Build(map);

        _player.GlobalPosition = builder.ToGlobal(
            builder.CellCenter(map, map.PlayerColumn, map.PlayerRow));
        _player.ResetPhysicsInterpolation();
        foreach ((int column, int row) in map.Targets)
        {
            var target = TargetScene.Instantiate<Target>();
            target.Position = builder.CellCenter(map, column, row);
            builder.AddChild(target);
        }

        StartRound(SpawnEnemies(builder, map));
        _player.Fired += (pivot, muzzle) => SpawnShell(_player, pivot, muzzle);
        _player.Destroyed += () => _sounds.PlayExplosion(_player.GlobalPosition);
        SetMouseCaptured(true);
    }

    public override void _Input(InputEvent @event)
    {
        if (@event.IsActionPressed("ui_cancel"))
        {
            SetMouseCaptured(false);
        }
        else if (!_player.GunEnabled && @event is InputEventMouseButton { Pressed: true })
        {
            // This click only takes the mouse back. It must not fire.
            SetMouseCaptured(true);
            GetViewport().SetInputAsHandled();
        }
    }

    public override void _Notification(int what)
    {
        // Clicking back into the window then only takes the mouse back, as after Escape.
        if (what == NotificationApplicationFocusOut && IsNodeReady())
        {
            SetMouseCaptured(false);
        }
    }

    public override void _Process(double delta)
    {
        _camera.Follow(_player.GetGlobalTransformInterpolated().Origin, _player.AimYaw, (float)delta);
    }

    private void SetMouseCaptured(bool captured)
    {
        Input.MouseMode = captured ? Input.MouseModeEnum.Captured : Input.MouseModeEnum.Visible;
        _player.GunEnabled = captured;
    }

    private void StartRound(int enemies)
    {
        _round = new Round(enemies);
        _player.Damaged += () => _hud.ShowHitPoints(_player.CurrentHitPoints, _player.HitPoints);
        _player.Destroyed += () =>
        {
            _round.PlayerDestroyed();
            EndRoundIfDecided();
        };
        _hud.RestartRequested += Restart;

        _hud.ShowHitPoints(_player.CurrentHitPoints, _player.HitPoints);
        if (enemies > 0)
        {
            _hud.ShowEnemiesLeft(enemies);
        }
        else
        {
            _hud.HideEnemies();
        }
    }

    private void OnEnemyDestroyed()
    {
        _round.EnemyDestroyed();
        _hud.ShowEnemiesLeft(_round.EnemiesLeft);
        EndRoundIfDecided();
    }

    /// <summary>The result is final from here on, but the game runs on for a moment before it freezes.</summary>
    private void EndRoundIfDecided()
    {
        if (_round.State == RoundState.Playing || _ending)
        {
            return;
        }

        _ending = true;
        var timer = new Timer { OneShot = true, ProcessCallback = Timer.TimerProcessCallback.Physics };
        timer.Timeout += EndRound;
        AddChild(timer);
        timer.Start(EndPauseSeconds);
    }

    /// <summary>Freezes the game and shows the result. The HUD keeps running and waits for the restart key.</summary>
    private void EndRound()
    {
        _hud.ShowResult(_round.State);
        SetMouseCaptured(false);
        GetTree().Paused = true;
    }

    private void Restart()
    {
        // The pause belongs to the tree, so it would outlast the reload.
        GetTree().Paused = false;
        GetTree().ReloadCurrentScene();
    }

    /// <summary>Returns how many enemies it placed.</summary>
    private int SpawnEnemies(MapBuilder builder, MapData map)
    {
        PackedScene[] types = [.. EnemyScenes];
        if (types.Length == 0)
        {
            return 0;
        }

        var random = EnemySeed == 0 ? new Random() : new Random(EnemySeed);
        random.Shuffle(types);
        var paths = new PathGrid(map, builder.CellSize);
        var tanks = new List<Tank> { _player };
        Vector3 start = builder.CellCenter(map, map.PlayerColumn, map.PlayerRow);
        foreach ((int index, (int column, int row)) in map.Enemies.Index())
        {
            var enemy = types[index % types.Length].Instantiate<EnemyTank>();
            Vector3 toPlayer = start - builder.CellCenter(map, column, row);
            enemy.Position = builder.CellCenter(map, column, row);
            enemy.Rotation = new Vector3(0f, Mathf.Atan2(-toPlayer.X, -toPlayer.Z), 0f);
            enemy.Fired += (pivot, muzzle) => SpawnShell(enemy, pivot, muzzle);
            enemy.Destroyed += () => _sounds.PlayExplosion(enemy.GlobalPosition);
            enemy.Destroyed += OnEnemyDestroyed;
            enemy.Prepare(paths, tanks, random.Next());
            tanks.Add(enemy);
            builder.AddChild(enemy);
        }

        return map.Enemies.Count;
    }

    private void SpawnShell(Tank shooter, Vector3 pivot, Vector3 muzzle)
    {
        var shell = ShellScene.Instantiate<Shell>();
        shell.Struck += _sounds.PlayImpact;
        AddChild(shell);
        shell.Launch(pivot, muzzle, shooter);
        _sounds.PlayShot(muzzle);
    }
}
