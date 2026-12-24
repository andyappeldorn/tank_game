using Godot;
using TankGame.Core;

namespace TankGame;

/// <summary>Loads the map, places the player and targets, spawns shells and keeps the camera on the player.</summary>
public partial class Main : Node3D
{
    [Export(PropertyHint.File, "*.txt")] public string MapPath { get; set; } = "res://maps/basic.txt";
    [Export] public float CameraYawDegrees { get; set; } = 45f;
    [Export] public float CameraPitchDegrees { get; set; } = 35f;
    [Export] public float CameraDistance { get; set; } = 40f;
    [Export] public PackedScene ShellScene { get; set; } = null!;
    [Export] public PackedScene TargetScene { get; set; } = null!;

    private PlayerTank _player = null!;
    private Camera3D _camera = null!;

    public override void _Ready()
    {
        _player = GetNode<PlayerTank>("PlayerTank");
        _camera = GetNode<Camera3D>("Camera3D");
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
        foreach ((int column, int row) in map.Targets)
        {
            var target = TargetScene.Instantiate<Target>();
            target.Position = builder.CellCenter(map, column, row);
            builder.AddChild(target);
        }

        _player.Fired += OnPlayerFired;

        _camera.RotationDegrees = new Vector3(-CameraPitchDegrees, CameraYawDegrees, 0f);
        FollowPlayer();
    }

    public override void _Process(double delta) => FollowPlayer();

    private void OnPlayerFired(Vector3 pivot, Vector3 muzzle)
    {
        var shell = ShellScene.Instantiate<Shell>();
        AddChild(shell);
        shell.Launch(pivot, muzzle, _player);
    }

    private void FollowPlayer() =>
        _camera.GlobalPosition = _player.GlobalPosition + _camera.GlobalBasis.Z * CameraDistance;
}
