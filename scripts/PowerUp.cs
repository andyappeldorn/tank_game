using Godot;
using TankGame.Core;

namespace TankGame;

/// <summary>An icon floating above the ground that the player takes by driving over it. Other tanks and shells pass through.</summary>
public partial class PowerUp : Area3D
{
    /// <summary>Emitted once, when the player takes it.</summary>
    [Signal] public delegate void CollectedEventHandler(PowerUpKind kind);

    [Export] public PowerUpKind Kind { get; set; }

    private Node3D _model = null!;
    private int _ticks;

    public override void _Ready()
    {
        _model = GetNode<Node3D>("Model");
        BodyEntered += OnBodyEntered;
    }

    /// <summary>
    /// Starts looking for tanks on the second tick. During the first, the physics engine still has the player
    /// where the scene put it, in the middle of the map, and an icon there would be taken from afar.
    /// </summary>
    public override void _PhysicsProcess(double delta)
    {
        if (++_ticks == 2)
        {
            Monitoring = true;
            SetPhysicsProcess(false);
        }
    }

    /// <summary>The icons are flat, so they always face the camera.</summary>
    public override void _Process(double delta)
    {
        if (GetViewport().GetCamera3D() is { } camera)
        {
            _model.GlobalRotation = new Vector3(0f, camera.GlobalRotation.Y, 0f);
        }
    }

    private void OnBodyEntered(Node3D body)
    {
        if (body is PlayerTank)
        {
            EmitSignal(SignalName.Collected, (int)Kind);
            QueueFree();
        }
    }
}
