using System;
using System.Linq;
using Godot;
using TankGame.Core;

namespace TankGame;

/// <summary>Loads the map, places the player, enemies and targets, spawns shells and runs the player's view.</summary>
public partial class Main : Node3D
{
    [Export(PropertyHint.File, "*.txt")] public string MapPath { get; set; } = "res://maps/basic.txt";
    [Export] public PackedScene ShellScene { get; set; } = null!;
    [Export] public PackedScene TargetScene { get; set; } = null!;

    /// <summary>The enemy types. Each round shuffles them and deals them out to the enemy starts.</summary>
    [Export] public Godot.Collections.Array<PackedScene> EnemyScenes { get; set; } = [];

    /// <summary>Repeats the same choice of enemies every time. Zero chooses at random.</summary>
    [Export] public int EnemySeed { get; set; }

    private PlayerTank _player = null!;
    private ChaseCamera _camera = null!;
    private SoundEffects _sounds = null!;

    public override void _Ready()
    {
        _player = GetNode<PlayerTank>("PlayerTank");
        _camera = GetNode<ChaseCamera>("ChaseCamera");
        _sounds = GetNode<SoundEffects>("SoundEffects");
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

        SpawnEnemies(builder, map);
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

    private void SpawnEnemies(MapBuilder builder, MapData map)
    {
        PackedScene[] types = [.. EnemyScenes];
        if (types.Length == 0)
        {
            return;
        }

        (EnemySeed == 0 ? new Random() : new Random(EnemySeed)).Shuffle(types);
        Vector3 start = builder.CellCenter(map, map.PlayerColumn, map.PlayerRow);
        foreach ((int index, (int column, int row)) in map.Enemies.Index())
        {
            var enemy = types[index % types.Length].Instantiate<EnemyTank>();
            Vector3 toPlayer = start - builder.CellCenter(map, column, row);
            enemy.Position = builder.CellCenter(map, column, row);
            enemy.Rotation = new Vector3(0f, Mathf.Atan2(-toPlayer.X, -toPlayer.Z), 0f);
            enemy.Fired += (pivot, muzzle) => SpawnShell(enemy, pivot, muzzle);
            enemy.Destroyed += () => _sounds.PlayExplosion(enemy.GlobalPosition);
            builder.AddChild(enemy);
        }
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
