using System.Linq;
using Godot;
using TankGame.Core;

namespace TankGame;

/// <summary>An icon floating above the ground that any tank takes by driving over it. Shells pass through.</summary>
public partial class PowerUp : Area3D
{
    /// <summary>Emitted once, after a tank took it.</summary>
    [Signal] public delegate void CollectedEventHandler(PowerUpKind kind);

    [Export] public PowerUpKind Kind { get; set; }

    private Node3D _model = null!;

    public override void _Ready() => _model = GetNode<Node3D>("Model");

    /// <summary>
    /// Offers itself to the tanks on it every tick, not only when they arrive, because a tank that had no use
    /// for a repair may be damaged while it stands there.
    /// </summary>
    public override void _PhysicsProcess(double delta)
    {
        // Asked first, because the list of bodies would be a new one on every tick.
        if (HasOverlappingBodies()
            && GetOverlappingBodies().OfType<Tank>().Any(tank => tank.TakePowerUp(Kind, AdminPanel.Settings.PowerUps)))
        {
            SetPhysicsProcess(false);
            QueueFree();
            EmitSignal(SignalName.Collected, (int)Kind);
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
}
