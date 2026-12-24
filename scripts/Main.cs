using Godot;
using TankGame.Core;

namespace TankGame;

/// <summary>Loads the map, places the player and targets, spawns shells and runs the player's view.</summary>
public partial class Main : Node3D
{
    [Export(PropertyHint.File, "*.txt")] public string MapPath { get; set; } = "res://maps/basic.txt";
    [Export] public PackedScene ShellScene { get; set; } = null!;
    [Export] public PackedScene TargetScene { get; set; } = null!;

    private PlayerTank _player = null!;
    private ChaseCamera _camera = null!;

    public override void _Ready()
    {
        _player = GetNode<PlayerTank>("PlayerTank");
        _camera = GetNode<ChaseCamera>("ChaseCamera");
        var builder = GetNode<MapBuilder>("Map");

        if (!FileAccess.FileExists(MapPath))
        {
            GD.PushError($"Map not found: {MapPath}");
            return;
        }

        MapData map = MapParser.Parse(FileAccess.GetFileAsString(MapPath));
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

        _player.Fired += OnPlayerFired;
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

    private void OnPlayerFired(Vector3 pivot, Vector3 muzzle)
    {
        var shell = ShellScene.Instantiate<Shell>();
        AddChild(shell);
        shell.Launch(pivot, muzzle, _player);
    }
}
