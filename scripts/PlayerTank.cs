using Godot;

namespace TankGame;

/// <summary>Drives the player's tank with screen-relative input.</summary>
public partial class PlayerTank : CharacterBody3D
{
    [Export] public float Speed { get; set; } = 8f;
    [Export] public float TurnRateDegrees { get; set; } = 360f;

    /// <summary>Camera yaw in radians, so that "up" drives toward the top of the screen.</summary>
    public float ViewYaw { get; set; }

    public override void _PhysicsProcess(double delta)
    {
        Vector2 input = Input.GetVector("move_left", "move_right", "move_up", "move_down");
        Vector3 direction = new Vector3(input.X, 0f, input.Y).Rotated(Vector3.Up, ViewYaw);

        if (!direction.IsZeroApprox())
        {
            float targetYaw = Mathf.Atan2(-direction.X, -direction.Z);
            float step = Mathf.DegToRad(TurnRateDegrees) * (float)delta;
            Rotation = new Vector3(0f, Mathf.RotateToward(Rotation.Y, targetYaw, step), 0f);
        }

        Velocity = direction * Speed;
        MoveAndSlide();
    }
}
