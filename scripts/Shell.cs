using Godot;

namespace TankGame;

/// <summary>Flies straight until it hits a wall or tank, or its lifetime runs out.</summary>
public partial class Shell : Node3D
{
    /// <summary>Emitted when the shell strikes something, but not when it runs out of range. Metal is a tank or target.</summary>
    [Signal] public delegate void StruckEventHandler(Vector3 position, bool metal);

    [Export] public float Speed { get; set; } = 22f;
    [Export] public int Damage { get; set; } = 1;
    [Export] public float LifetimeSeconds { get; set; } = 3f;
    [Export(PropertyHint.Layers3DPhysics)] public uint HitMask { get; set; } = 0b101; // walls, tanks

    private Vector3 _direction;
    private Vector3 _sweepStart;
    private Hit _hit;
    private Godot.Collections.Array<Rid> _ignored = [];

    /// <summary>
    /// Starts the shell at the muzzle. The first sweep begins at the gun's pivot, so a barrel
    /// poking into a wall cannot fire through it. Call after adding the shell to the tree.
    /// </summary>
    public void Launch(Vector3 pivot, Vector3 muzzle, Tank shooter)
    {
        GlobalPosition = muzzle;
        ResetPhysicsInterpolation();
        _sweepStart = pivot;
        _direction = pivot.DirectionTo(muzzle);
        _ignored = [shooter.GetRid()];
        _hit = new Hit(Damage, shooter.Team, pivot);
    }

    public override void _PhysicsProcess(double delta)
    {
        Vector3 next = GlobalPosition + _direction * Speed * (float)delta;
        using var query = PhysicsRayQueryParameters3D.Create(_sweepStart, next, HitMask, _ignored);
        query.HitFromInside = true; // a tank may have driven over the shell since the last tick
        using Godot.Collections.Dictionary hit = GetWorld3D().DirectSpaceState.IntersectRay(query);

        LifetimeSeconds -= (float)delta;
        if (hit.Count > 0)
        {
            var target = hit["collider"].AsGodotObject() as IDamageable;
            EmitSignal(SignalName.Struck, hit["position"], target is not null);
            target?.TakeHit(_hit);
        }

        if (hit.Count > 0 || LifetimeSeconds <= 0f)
        {
            QueueFree();
            return;
        }

        GlobalPosition = next;
        _sweepStart = next;
    }
}
