using Godot;

namespace TankGame;

/// <summary>Lies on the ground until the player drives over it, then hands over its gift and disappears. Enemies and shells pass through.</summary>
public partial class Pickup : Area3D
{
    /// <summary>Emitted once, after the player got the gift.</summary>
    [Signal] public delegate void TakenEventHandler();

    [Export] public PickupGift Gift { get; set; } = null!;
    [Export] public float SpinDegreesPerSecond { get; set; } = 60f;

    private Node3D _visual = null!;

    public override void _Ready()
    {
        _visual = GetNode<Node3D>("Visual");
        BodyEntered += OnBodyEntered;
    }

    public override void _Process(double delta) =>
        _visual.RotateY(Mathf.DegToRad(SpinDegreesPerSecond) * (float)delta);

    private void OnBodyEntered(Node3D body)
    {
        if (body is not PlayerTank player || IsQueuedForDeletion())
        {
            return;
        }

        QueueFree();
        Gift.GiveTo(player);
        EmitSignal(SignalName.Taken);
    }
}
