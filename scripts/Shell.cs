using Godot;
using TankGame.Core;

namespace TankGame;

/// <summary>
/// Flies along the barrel's direction, falling with gravity, until it hits a wall, a tree, a tank or the ground,
/// or its lifetime runs out. Speed, gravity and damage belong to each shell and are read at launch.
/// </summary>
public partial class Shell : Node3D
{
    /// <summary>Emitted when the shell strikes something, but not when it runs out of range. Metal is a tank or target.</summary>
    [Signal] public delegate void StruckEventHandler(Vector3 position, bool metal);

    [Export] public float Speed { get; set; } = 22f;

    /// <summary>Downward pull in m/s². Zero flies straight.</summary>
    [Export(PropertyHint.Range, "0,30,0.1,or_greater")] public float Gravity { get; set; }

    [Export] public int Damage { get; set; } = 1;
    [Export] public float LifetimeSeconds { get; set; } = 3f;
    [Export(PropertyHint.Layers3DPhysics)] public uint HitMask { get; set; } = 0b10101; // walls, tanks, trees

    /// <summary>
    /// World height of the ground on a map without hills. The ground has no collision body and counts as level and endless.
    /// </summary>
    [Export] public float GroundHeight { get; set; }

    /// <summary>The ground of a map with hills, which then replaces <see cref="GroundHeight"/>.</summary>
    public Terrain Ground { get; set; } = Terrain.Flat;

    private Vector3 _velocity;
    private float _gravity;
    private Vector3 _sweepStart;
    private Hit _hit;
    private readonly Godot.Collections.Array<Rid> _ignored = [];

    /// <summary>
    /// Starts the shell at the muzzle. The first sweep begins at the gun's pivot, so a barrel
    /// poking into a wall cannot fire through it. Call after adding the shell to the tree.
    /// </summary>
    public void Launch(Vector3 pivot, Vector3 muzzle, Tank shooter)
    {
        GlobalPosition = muzzle;
        ResetPhysicsInterpolation();
        _sweepStart = pivot;
        _velocity = pivot.DirectionTo(muzzle) * Speed;
        _gravity = Gravity * AdminPanel.Settings.ShellGravityFactor;
        _ignored.Add(shooter.GetRid());
        _hit = new Hit(shooter.PowerUps.Strengthen(Damage), shooter.Team, pivot);
    }

    /// <summary>A shell is never put back into the tree, so its list can go with it.</summary>
    public override void _ExitTree() => ((Godot.Collections.Array)_ignored).Dispose();

    public override void _PhysicsProcess(double delta)
    {
        Vector3 next = PositionAfter((float)delta);
        bool lands = TryFindLanding(delta, out Vector3 landing);
        if (lands)
        {
            next = landing;
        }

        using var query = PhysicsRayQueryParameters3D.Create(_sweepStart, next, HitMask, _ignored);
        query.HitFromInside = true; // a tank may have driven over the shell since the last tick
        using Godot.Collections.Dictionary hit = GetWorld3D().DirectSpaceState.IntersectRay(query);

        LifetimeSeconds -= (float)delta;
        if (hit.Count > 0)
        {
            GodotObject collider = hit["collider"].AsGodotObject();
            EmitSignal(SignalName.Struck, hit["position"], collider is Tank or Target);
            (collider as IDamageable)?.TakeHit(_hit);
        }
        else if (lands)
        {
            EmitSignal(SignalName.Struck, landing, false);
        }

        if (hit.Count > 0 || lands || LifetimeSeconds <= 0f)
        {
            QueueFree();
            return;
        }

        GlobalPosition = next;
        _sweepStart = next;
        _velocity.Y -= _gravity * (float)delta;
    }

    private Vector3 PositionAfter(float seconds)
    {
        Vector3 position = GlobalPosition + _velocity * seconds;
        position.Y -= (float)ShellFlight.Drop(_gravity, seconds);
        return position;
    }

    /// <summary>Finds where the shell meets the ground, if it does so within the given time.</summary>
    private bool TryFindLanding(double seconds, out Vector3 landing)
    {
        landing = default;
        if (!Ground.IsFlat)
        {
            return TryFindSlope(seconds, out landing);
        }

        float height = GlobalPosition.Y - GroundHeight;
        double landingTime = ShellFlight.SecondsToGround(height, _velocity.Y, _gravity);
        if (landingTime > seconds)
        {
            return false;
        }

        // A barrel dipped into the ground starts the shell below it, so the ground is met inside the barrel.
        float pivotHeight = _sweepStart.Y - GroundHeight;
        landing = height < 0f && pivotHeight > 0f
            ? _sweepStart.Lerp(GlobalPosition, pivotHeight / (pivotHeight - height))
            : PositionAfter((float)landingTime);
        landing.Y = GroundHeight;
        return true;
    }

    /// <summary>As <see cref="AimLine"/> does, looks along the barrel first, which can dip into a slope.</summary>
    private bool TryFindSlope(double seconds, out Vector3 landing)
    {
        if (Ground.StrikePoint(_sweepStart, GlobalPosition) is { } inBarrel)
        {
            landing = inBarrel;
            return true;
        }

        double? time = Ground.SecondsToGround(GlobalPosition, _velocity, _gravity, seconds);
        landing = PositionAfter((float)(time ?? 0d));
        return time is not null;
    }
}
