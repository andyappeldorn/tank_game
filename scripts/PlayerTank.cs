using Godot;
using TankGame.Core;

namespace TankGame;

/// <summary>Drives the player's tank relative to its own facing and turns its turret with the mouse.</summary>
public partial class PlayerTank : CharacterBody3D
{
    /// <summary>Emitted when the gun fires, with the turret's pivot and the barrel tip in world space.</summary>
    [Signal] public delegate void FiredEventHandler(Vector3 pivot, Vector3 muzzle);

    [Export] public float Speed { get; set; } = 8f;
    [Export] public float TurnRateDegrees { get; set; } = 150f;
    [Export] public float MouseDegreesPerPixel { get; set; } = 0.1f;
    [Export] public float ReloadSeconds { get; set; } = 0.5f;

    /// <summary>Whether the mouse aims and fires. Off while the cursor is released.</summary>
    public bool GunEnabled { get; set; }

    /// <summary>Where the gun points, in radians. Kept in world space, so turning the hull does not move the aim.</summary>
    public float AimYaw { get; private set; }

    private readonly ReloadTimer _reload = new();
    private Node3D _turret = null!;
    private Node3D _muzzle = null!;
    private bool _triggerHeld;
    private bool _clicked;

    public override void _Ready()
    {
        _turret = GetNode<Node3D>("Turret");
        _muzzle = GetNode<Node3D>("Turret/Muzzle");
        AimYaw = _turret.GlobalRotation.Y;
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!GunEnabled)
        {
            return;
        }

        if (@event is InputEventMouseMotion motion)
        {
            float turn = Mathf.DegToRad(motion.ScreenRelative.X * MouseDegreesPerPixel);
            AimYaw = Mathf.Wrap(AimYaw - turn, -Mathf.Pi, Mathf.Pi);
        }
        else if (@event.IsActionPressed("fire"))
        {
            // Remembered until the next tick, so a click shorter than a tick still fires.
            _clicked = true;
            _triggerHeld = true;
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        Drive((float)delta);
        _turret.GlobalRotation = new Vector3(0f, AimYaw, 0f);
        Fire(delta);
    }

    /// <summary>Turns the hull left or right and drives it forward or back along its own facing.</summary>
    private void Drive(float delta)
    {
        float turn = Input.GetAxis("turn_right", "turn_left");
        float throttle = Input.GetAxis("drive_reverse", "drive_forward");

        RotateY(turn * Mathf.DegToRad(TurnRateDegrees) * delta);
        Velocity = -GlobalBasis.Z * throttle * Speed;
        MoveAndSlide();
    }

    private void Fire(double delta)
    {
        _triggerHeld &= GunEnabled && Input.IsActionPressed("fire");
        bool wantsToFire = _triggerHeld || _clicked;
        _clicked = false;

        _reload.Advance(delta);
        if (wantsToFire && _reload.TryFire(ReloadSeconds))
        {
            EmitSignal(SignalName.Fired, _turret.GlobalPosition, _muzzle.GlobalPosition);
        }
    }
}
