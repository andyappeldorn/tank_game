using Godot;
using TankGame.Core;

namespace TankGame;

/// <summary>Drives the player's tank relative to its own facing and aims its turret at the mouse.</summary>
public partial class PlayerTank : CharacterBody3D
{
    /// <summary>Emitted when the gun fires, with the turret's pivot and the barrel tip in world space.</summary>
    [Signal] public delegate void FiredEventHandler(Vector3 pivot, Vector3 muzzle);

    [Export] public float Speed { get; set; } = 8f;
    [Export] public float TurnRateDegrees { get; set; } = 150f;
    [Export] public float TurretTurnRateDegrees { get; set; } = 540f;
    [Export] public float ReloadSeconds { get; set; } = 0.5f;

    private readonly ReloadTimer _reload = new();
    private Node3D _turret = null!;
    private Node3D _muzzle = null!;
    private float _turretYaw;

    public override void _Ready()
    {
        _turret = GetNode<Node3D>("Turret");
        _muzzle = GetNode<Node3D>("Turret/Muzzle");
        _turretYaw = _turret.GlobalRotation.Y;
    }

    public override void _PhysicsProcess(double delta)
    {
        Drive((float)delta);
        Aim((float)delta);

        _reload.Advance(delta);
        if (Input.IsActionPressed("fire") && _reload.TryFire(ReloadSeconds))
        {
            EmitSignal(SignalName.Fired, _turret.GlobalPosition, _muzzle.GlobalPosition);
        }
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

    /// <summary>Turns the turret toward the mouse. Its yaw is kept in world space, so the hull does not drag it.</summary>
    private void Aim(float delta)
    {
        if (MousePointAtGunHeight() is { } target)
        {
            Vector3 offset = target - _turret.GlobalPosition;
            if (!offset.IsZeroApprox())
            {
                float step = Mathf.DegToRad(TurretTurnRateDegrees) * delta;
                _turretYaw = Mathf.RotateToward(_turretYaw, YawToward(offset), step);
            }
        }

        _turret.GlobalRotation = new Vector3(0f, _turretYaw, 0f);
    }

    /// <summary>Where the mouse points on the plane shells fly in, so shots pass under the cursor.</summary>
    private Vector3? MousePointAtGunHeight()
    {
        Camera3D? camera = GetViewport().GetCamera3D();
        if (camera is null)
        {
            return null;
        }

        Vector2 mouse = GetViewport().GetMousePosition();
        var plane = new Plane(Vector3.Up, _turret.GlobalPosition.Y);
        return plane.IntersectsRay(camera.ProjectRayOrigin(mouse), camera.ProjectRayNormal(mouse));
    }

    private static float YawToward(Vector3 direction) => Mathf.Atan2(-direction.X, -direction.Z);
}
