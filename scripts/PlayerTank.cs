using System.Linq;
using Godot;
using TankGame.Core;

namespace TankGame;

/// <summary>The player's tank: driven with the keyboard, aimed and fired with the mouse or the keyboard.</summary>
public partial class PlayerTank : Tank
{
    /// <summary>The keys for <see cref="ShellTypes"/>, in the same order.</summary>
    public static readonly string[] ShellActions = ["shell_1", "shell_2", "shell_3"];

    /// <summary>Emitted when the player loads another type of shell. See <see cref="LoadedShell"/>.</summary>
    [Signal] public delegate void ShellSelectedEventHandler();

    /// <summary>Emitted when shells were fired or added. See <see cref="ShellsLeft"/>.</summary>
    [Signal] public delegate void ShellAmountsChangedEventHandler();

    /// <summary>Emitted when mines or the kills toward the next one change. See <see cref="Mines"/>.</summary>
    [Signal] public delegate void MinesChangedEventHandler();

    /// <summary>Emitted when the player drops a mine, with its place on the ground in world space.</summary>
    [Signal] public delegate void MineDroppedEventHandler(Vector3 position);

    /// <summary>The name in the main menu.</summary>
    [Export] public string DisplayName { get; set; } = "Standard";

    [Export] public float MouseDegreesPerPixel { get; set; } = 0.1f;

    /// <summary>How fast the aim keys turn the turret, in degrees per second.</summary>
    [Export] public float AimKeyDegreesPerSecond { get; set; } = 90f;

    /// <summary>How fast the aim keys raise and lower the gun, in degrees per second. Slow, because the whole way is short.</summary>
    [Export] public float AimKeyVerticalDegreesPerSecond { get; set; } = 20f;

    /// <summary>Slower than sideways, so that a sideways sweep hardly changes the range.</summary>
    [Export] public float MouseVerticalDegreesPerPixel { get; set; } = 0.05f;

    /// <summary>Limits of the gun. Zero is level.</summary>
    [Export] public float LowestGunDegrees { get; set; } = -10f;
    [Export] public float HighestGunDegrees { get; set; } = 12f;

    /// <summary>The shells to choose from, strongest first. Their reload times replace <see cref="Tank.ReloadSeconds"/>.</summary>
    [Export] public Godot.Collections.Array<ShellType> ShellTypes { get; set; } = [];

    /// <summary>The type loaded at the start of a round, counted from zero.</summary>
    [Export] public int StartShellIndex { get; set; } = 1;

    /// <summary>The gap between the tank and a mine dropped behind it, in meters. Less when a wall is in the way.</summary>
    [Export] public float MineGap { get; set; } = 0.3f;

    /// <summary>The mines the player holds. A survival run puts its own here before the round starts.</summary>
    public MineSupply Mines { get; set; } = new();

    public int LoadedShellIndex => _shell.Index;
    public ShellType LoadedShell => ShellTypes[_shell.Index];

    /// <summary>How many shells of a type are left. The index is the one in <see cref="ShellTypes"/>.</summary>
    public int ShellsLeft(int typeIndex) => _ammunition.Left(typeIndex);

    /// <summary>Whether the mouse and the keys aim and fire. Off while the cursor is released.</summary>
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
                _dropsMine = false;
            }
        }
    }

    /// <summary>Whether the keys aim and fire although the cursor is released, as after switching windows.</summary>
    public bool KeysOnly { get; set; }

    private bool KeysEnabled => GunEnabled || KeysOnly;

    /// <summary>A mine must not end up in or beyond a wall or water.</summary>
    private const uint MineObstacles = 0b11;

    public override Team Team => Team.Player;

    private bool _triggerHeld;
    private bool _clicked;
    private bool _dropsMine;
    private Selection _shell = null!;
    private Ammunition _ammunition = null!;

    public override void _Ready()
    {
        base._Ready();
        _shell = new Selection(ShellTypes.Count, StartShellIndex);
        _ammunition = new Ammunition(ShellTypes.Select((type, index) =>
            AdminPanel.Settings.StartShells.AmountOf(index, type.StartAmount)));
        ReloadSeconds = LoadedShell.ReloadSeconds;
    }

    /// <summary>What the tank has left now.</summary>
    public TankCondition Condition => new(
        CurrentHitPoints, [.. ShellTypes.Select((_, index) => ShellsLeft(index))], LoadedShellIndex);

    /// <summary>Starts as the tank was at the end of another map. Call before the round begins. A destroyed tank gets one hit point.</summary>
    public void StartWith(TankCondition condition)
    {
        StartWith(condition.HitPoints);
        _shell = new Selection(ShellTypes.Count, condition.LoadedShell);
        _ammunition = new Ammunition(condition.Shells);
        ReloadSeconds = LoadedShell.ReloadSeconds;
    }

    /// <summary>Gives the player more shells of a type. The index is the one in <see cref="ShellTypes"/>.</summary>
    public void AddShells(int typeIndex, int amount)
    {
        _ammunition.Add(typeIndex, amount);
        EmitSignal(SignalName.ShellAmountsChanged);
    }

    /// <summary>Counts a destroyed enemy toward the next mine.</summary>
    public void CountKill()
    {
        Mines.CountKill(AdminPanel.Settings.Mines);
        EmitSignal(SignalName.MinesChanged);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventMouse ? !GunEnabled : !KeysEnabled)
        {
            return;
        }

        // Apart from the others, so that a key the player also uses for something else does both.
        if (@event.IsActionPressed("drop_mine"))
        {
            // Dropped on the next tick, where the tank then is. A held key does not repeat this.
            _dropsMine = true;
        }

        if (@event is InputEventMouseMotion motion)
        {
            float turn = Mathf.DegToRad(motion.ScreenRelative.X * MouseDegreesPerPixel);
            AimYaw = Mathf.Wrap(AimYaw - turn, -Mathf.Pi, Mathf.Pi);

            RaiseGun(-motion.ScreenRelative.Y * MouseVerticalDegreesPerPixel);
        }
        else if (@event.IsActionPressed("fire"))
        {
            // Remembered until the next tick, so a click shorter than a tick still fires. A click on an
            // empty type is not, because the player may load another type before the tick.
            _clicked = ShellsLeft(LoadedShellIndex) > 0;
            _triggerHeld = true;
        }
        else
        {
            SelectShell(@event);
        }
    }

    protected override void Act(float delta)
    {
        float throttle = Input.GetAxis("drive_reverse", "drive_forward");
        float turn = Input.GetAxis("turn_right", "turn_left");
        Drive(throttle, turn, delta);

        if (KeysEnabled)
        {
            float aim = Input.GetAxis("aim_right", "aim_left") * Mathf.DegToRad(AimKeyDegreesPerSecond) * delta;
            AimYaw = Mathf.Wrap(AimYaw + aim, -Mathf.Pi, Mathf.Pi);
            RaiseGun(Input.GetAxis("aim_down", "aim_up") * AimKeyVerticalDegreesPerSecond * delta);
        }

        _triggerHeld &= KeysEnabled && Input.IsActionPressed("fire");
        if (_triggerHeld || _clicked)
        {
            FireLoadedShell();
        }

        _clicked = false;

        if (_dropsMine)
        {
            _dropsMine = false;
            DropMine();
        }
    }

    private void RaiseGun(float degrees) => AimPitch = Mathf.Clamp(
        AimPitch + Mathf.DegToRad(degrees), Mathf.DegToRad(LowestGunDegrees), Mathf.DegToRad(HighestGunDegrees));

    private void DropMine()
    {
        if (Mines.TryUse())
        {
            EmitSignal(SignalName.MineDropped, PlaceForMine());
            EmitSignal(SignalName.MinesChanged);
        }
    }

    /// <summary>The place on the ground behind the hull, or as far toward it as a mine can go from the middle of the tank.</summary>
    private Vector3 PlaceForMine()
    {
        Vector3 way = GlobalBasis.Z * (Radius + MineGap + Mine.Radius);
        using var shape = new SphereShape3D { Radius = Mine.Radius };
        using var query = new PhysicsShapeQueryParameters3D
        {
            Shape = shape,
            Transform = new Transform3D(Basis.Identity, GlobalPosition + Vector3.Up * Mine.Radius),
            Motion = way,
            CollisionMask = MineObstacles,
        };
        float share = GetWorld3D().DirectSpaceState.CastMotion(query)[0];
        Vector3 place = GlobalPosition + way * share;
        return Ground.IsFlat ? place : place with { Y = Ground.HeightBelow(place) };
    }

    private void FireLoadedShell()
    {
        // Asked first, because an empty gun must not start a reload.
        if (ShellsLeft(LoadedShellIndex) > 0 && TryFire())
        {
            _ammunition.TryUse(LoadedShellIndex);
            EmitSignal(SignalName.ShellAmountsChanged);
        }
    }

    /// <summary>Changes the next shot. A reload already under way keeps its length.</summary>
    private void SelectShell(InputEvent @event)
    {
        int index = System.Array.FindIndex(ShellActions, action => @event.IsActionPressed(action));
        if (_shell.Select(index))
        {
            ReloadSeconds = LoadedShell.ReloadSeconds;
            EmitSignal(SignalName.ShellSelected);
        }
    }
}
