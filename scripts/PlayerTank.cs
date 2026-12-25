using Godot;

namespace TankGame;

/// <summary>The player's tank: driven with the keyboard, aimed and fired with the mouse.</summary>
public partial class PlayerTank : Tank
{
    /// <summary>The name in the main menu.</summary>
    [Export] public string DisplayName { get; set; } = "Standard";

    [Export] public float MouseDegreesPerPixel { get; set; } = 0.1f;

    /// <summary>How fast the aim keys turn the turret, in degrees per second.</summary>
    [Export] public float AimKeyDegreesPerSecond { get; set; } = 90f;

    /// <summary>Whether the mouse aims and fires. Off while the cursor is released.</summary>
    public bool GunEnabled
    {
        get;
        set
        {
            field = value;
            if (!value)
            {
                // A trigger from before must not fire when the gun comes back.
                _triggerHeld = false;
                _clicked = false;
            }
        }
    }

    public override Team Team => Team.Player;

    private bool _triggerHeld;
    private bool _clicked;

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

    protected override void Act(float delta)
    {
        float throttle = Input.GetAxis("drive_reverse", "drive_forward");
        float turn = Input.GetAxis("turn_right", "turn_left");
        Drive(throttle, turn, delta);

        if (GunEnabled)
        {
            float aim = Input.GetAxis("aim_right", "aim_left") * Mathf.DegToRad(AimKeyDegreesPerSecond) * delta;
            AimYaw = Mathf.Wrap(AimYaw + aim, -Mathf.Pi, Mathf.Pi);
        }

        _triggerHeld &= GunEnabled && Input.IsActionPressed("fire");
        if (_triggerHeld || _clicked)
        {
            TryFire();
        }

        _clicked = false;
    }
}
