using System;
using Godot;
using TankGame.Core;

namespace TankGame;

/// <summary>
/// Shared driving, turret and gun. Derived tanks decide what to do each tick in <see cref="Act"/>.
/// </summary>
public abstract partial class Tank : CharacterBody3D, IDamageable
{
    /// <summary>The paint built into the tank model, which <see cref="Paint"/> replaces.</summary>
    private const string ModelPaintPath = "res://art/tank_paint.tres";

    /// <summary>Emitted when the gun fires, with the start of the barrel's line inside the turret and the barrel tip in world space.</summary>
    [Signal] public delegate void FiredEventHandler(Vector3 pivot, Vector3 muzzle);

    /// <summary>Emitted when a hit does damage, including the last one.</summary>
    [Signal] public delegate void DamagedEventHandler();

    /// <summary>Emitted once, when no hit points are left.</summary>
    [Signal] public delegate void DestroyedEventHandler();

    /// <summary>Emitted when hit points were given back.</summary>
    [Signal] public delegate void RepairedEventHandler();

    /// <summary>Emitted when a power-up starts, starts anew or ends, and when the shield blocks a hit. See <see cref="PowerUps"/>.</summary>
    [Signal] public delegate void PowerUpsChangedEventHandler();

    /// <summary>Emitted when the tank freezes and when it can drive again. See <see cref="IsFrozen"/>.</summary>
    [Signal] public delegate void FrozenChangedEventHandler();

    [Export] public int HitPoints { get; set; } = 5;
    [Export] public float Speed { get; set; } = 8f;
    [Export] public float TurnRateDegrees { get; set; } = 150f;
    [Export] public float ReloadSeconds { get; set; } = 0.5f;

    /// <summary>Limits of the gun, also on a slope. Zero is level.</summary>
    [Export] public float LowestGunDegrees { get; set; } = -10f;
    [Export] public float HighestGunDegrees { get; set; } = 12f;

    /// <summary>Repaints the model. Leave empty to keep the model's own paint. Read once, in _Ready.</summary>
    [Export] public Material? Paint { get; set; }

    /// <summary>Where the gun points, in radians. Kept in world space, so turning the hull does not move the aim.</summary>
    public float AimYaw { get; protected set; }

    /// <summary>How far the gun is raised, in radians. Zero is level and negative is lowered. Without a Gun node, the whole turret tilts.</summary>
    public float AimPitch { get; protected set; }

    public abstract Team Team { get; }

    /// <summary>
    /// What the tank stands and drives on. On a slope the drawn parts tilt with it. The tank itself stays upright.
    /// </summary>
    public Terrain Ground { get; set; } = Terrain.Flat;

    /// <summary>Radius and height of the round collision shape, in meters.</summary>
    public float Radius { get; private set; }
    public float Height { get; private set; }
    public int CurrentHitPoints => _health.Current;
    protected Vector3 MuzzlePosition => _muzzle.GlobalPosition;
    public bool IsDestroyed => _health.IsDestroyed;

    /// <summary>Hits do no damage. Shells still stop at the tank.</summary>
    public bool IsInvulnerable { get; set; }

    /// <summary>What works on this tank now. The exported values stay as they are.</summary>
    public ActivePowerUps PowerUps { get; } = new();

    /// <summary>A frozen tank cannot drive or turn its hull. It can still aim and fire.</summary>
    public bool IsFrozen => _frozenSeconds > 0d;

    /// <summary>The largest error of a shot fired now to the left or right, in degrees. Zero while the spread is off.</summary>
    public float SpreadDegrees => _spread.Degrees(AdminPanel.Settings.ShotSpread);

    /// <summary>Decides the errors of the shots and nothing else, so that they do not change the rest of a round.</summary>
    public Random ShotRandom { get; set; } = new();

    private readonly ShotSpread _spread = new();
    private float _turnShare;
    private readonly ReloadTimer _reload = new();
    private double _frozenSeconds;
    private Health _health = null!;
    private Node3D _hull = null!;
    private Node3D _turret = null!;
    private Node3D _muzzle = null!;

    /// <summary>The part of the turret that tilts, placed at the point it tilts about. Null when the whole turret does.</summary>
    private Node3D? _gun;

    /// <summary>The hull and the place of the turret on level ground.</summary>
    private Transform3D _levelHull;
    private Vector3 _levelTurret;

    /// <summary>The direction that the ground under the tank faces.</summary>
    private Vector3 _up = Vector3.Up;

    public override void _Ready()
    {
        _health = new Health(HitPoints);
        _hull = GetNode<Node3D>("Hull");
        _levelHull = _hull.Transform;
        _turret = GetNode<Node3D>("Turret");
        _levelTurret = _turret.Position;
        _gun = _turret.GetNodeOrNull<Node3D>("Gun");
        _muzzle = (_gun ?? _turret).GetNode<Node3D>("Muzzle");
        AimYaw = _turret.GlobalRotation.Y;
        var shape = (CylinderShape3D)GetNode<CollisionShape3D>("CollisionShape3D").Shape;
        Radius = shape.Radius;
        Height = shape.Height;
        ApplyPaint();
    }

    public sealed override void _PhysicsProcess(double delta)
    {
        _reload.Advance(delta);
        if (PowerUps.Advance(delta))
        {
            EmitSignal(SignalName.PowerUpsChanged);
        }

        Thaw(delta);
        Act((float)delta);
        PointTurret();

        // Last, so that the next shot has the spread that is shown until then.
        float speedShare = Speed > 0f ? (GetRealVelocity() with { Y = 0f }).Length() / Speed : 0f;
        _spread.Update(speedShare, _turnShare, AdminPanel.Settings.ShotSpread, (float)delta);
    }

    /// <summary>
    /// Takes damage from the other team, and freezes if the hit does that. A shield blocks both.
    /// Shells from its own side stop but do no harm.
    /// </summary>
    public void TakeHit(Hit hit)
    {
        if (IsDestroyed || IsInvulnerable || hit.Team == Team)
        {
            return;
        }

        if (PowerUps.TryBlock())
        {
            EmitSignal(SignalName.PowerUpsChanged);
            OnHit(hit);
            return;
        }

        Harm(hit.Damage);
        if (!IsDestroyed)
        {
            Freeze(hit.FreezeSeconds);
            OnHit(hit);
        }
    }

    /// <summary>Takes hit points that no shield can save, such as on the edge of a route.</summary>
    public void LoseHitPoints(int count)
    {
        if (!IsDestroyed && !IsInvulnerable)
        {
            Harm(count);
        }
    }

    private void Harm(int damage)
    {
        _health.Damage(damage);
        EmitSignal(SignalName.Damaged);
        if (IsDestroyed)
        {
            Disable();
            PowerUps.Clear();
            _frozenSeconds = 0d;
            EmitSignal(SignalName.PowerUpsChanged);
            EmitSignal(SignalName.FrozenChanged);
            EmitSignal(SignalName.Destroyed);
        }
    }

    /// <summary>Gives the tank a power-up. Returns false, changing nothing, when the tank has no use for it.</summary>
    public bool TakePowerUp(PowerUpKind kind, PowerUpValues values)
    {
        if (IsDestroyed)
        {
            return false;
        }

        if (kind == PowerUpKind.Repair)
        {
            if (!_health.Repair(values.RepairHitPoints))
            {
                return false;
            }

            EmitSignal(SignalName.Repaired);
            return true;
        }

        PowerUps.Take(kind, values);
        EmitSignal(SignalName.PowerUpsChanged);
        return true;
    }

    /// <summary>Starts with these hit points instead of all of them. Call before the round begins.</summary>
    protected void StartWith(int hitPoints) => _health = new Health(HitPoints, hitPoints);

    /// <summary>Freezes the tank for this long from now on, also when it is already frozen.</summary>
    public void Freeze(double seconds)
    {
        if (IsDestroyed || seconds <= 0d)
        {
            return;
        }

        _frozenSeconds = seconds;
        EmitSignal(SignalName.FrozenChanged);
    }

    private void Thaw(double delta)
    {
        if (!IsFrozen)
        {
            return;
        }

        _frozenSeconds -= delta;
        if (!IsFrozen)
        {
            EmitSignal(SignalName.FrozenChanged);
        }
    }

    /// <summary>Called after a hit that did damage or was blocked by a shield, unless it destroyed the tank.</summary>
    protected virtual void OnHit(Hit hit)
    {
    }

    /// <summary>Called every physics tick to drive, aim and fire.</summary>
    protected abstract void Act(float delta);

    /// <summary>
    /// Turns the hull and drives it along its own facing. Both inputs run from -1 to 1;
    /// positive throttle is forward and positive turn is left. The height is that of the ground, and level
    /// ground leaves it as it was. The speed is the level one, so a slope does not change it.
    /// </summary>
    protected void Drive(float throttle, float turn, float delta)
    {
        if (IsFrozen)
        {
            throttle = 0f;
            turn = 0f;
        }

        _turnShare = Mathf.Abs(turn);
        RotateY(turn * Mathf.DegToRad(TurnRateDegrees) * delta);
        Velocity = -GlobalBasis.Z * throttle * Speed * PowerUps.SpeedFactor;

        // Where shapes overlap, the physics can push a tank out over the top or through the ground, and nothing would
        // bring it back. An axis lock does not do here: it also keeps the physics body from following a height set in code.
        float height = GlobalPosition.Y;
        MoveAndSlide();
        if (!Ground.IsFlat)
        {
            height = Ground.HeightBelow(GlobalPosition);
        }

        if (GlobalPosition.Y != height)
        {
            GlobalPosition = GlobalPosition with { Y = height };
        }

        if (!Ground.IsFlat)
        {
            StandOnGround();
        }
    }

    /// <summary>Tilts the hull and moves the turret with it. <see cref="PointTurret"/> tilts the turret.</summary>
    private void StandOnGround()
    {
        _up = Ground.FacingAt(GlobalPosition);
        if (_up == Vector3.Up)
        {
            _hull.Transform = _levelHull;
            _turret.Position = _levelTurret;
            return;
        }

        Basis tilt = GlobalBasis.Inverse() * GroundGeometry.StandOn(_up, -GlobalBasis.Z);
        _hull.Transform = new Transform3D(tilt, Vector3.Zero) * _levelHull;
        _turret.Position = tilt * _levelTurret;
    }

    /// <summary>Fires along the barrel if the gun is loaded. Returns whether it fired.</summary>
    protected bool TryFire()
    {
        if (!_reload.TryFire(ReloadSeconds / PowerUps.FireRateFactor))
        {
            return false;
        }

        // The hull or the aim may have turned since the turret was last placed.
        PointTurret();
        Vector3 muzzle = _muzzle.GlobalPosition;
        float error = _spread.ChooseError(AdminPanel.Settings.ShotSpread, ShotRandom);
        EmitSignal(SignalName.Fired, TurnShot(BarrelLineStart(), muzzle, Mathf.DegToRad(error)), muzzle);
        return true;
    }

    /// <summary>
    /// The start of the line for a shot that leaves the same muzzle turned to the left by an angle in radians. It stays
    /// inside the turret, so a barrel poking into a wall still cannot fire through it.
    /// </summary>
    public static Vector3 TurnShot(Vector3 pivot, Vector3 muzzle, float turn) =>
        turn == 0f ? pivot : muzzle + (pivot - muzzle).Rotated(Vector3.Up, turn);

    /// <summary>
    /// The start of the barrel's line and the barrel tip as they are drawn in this frame, between two physics ticks.
    /// </summary>
    public (Vector3 Pivot, Vector3 Muzzle) VisibleBarrel() => (
        _gun is null
            ? _turret.GetGlobalTransformInterpolated().Origin
            : _gun.GetGlobalTransformInterpolated() * (Vector3.Back * -_gun.Position.Z),
        _muzzle.GetGlobalTransformInterpolated().Origin);

    /// <summary>Hides the tank and takes it out of play. It is not freed, because the camera and others refer to it.</summary>
    private void Disable()
    {
        Hide();
        CollisionLayer = 0;
        CollisionMask = 0;
        ProcessMode = ProcessModeEnum.Disabled;
    }

    /// <summary>Where the barrel's line passes the middle of the turret. For a level gun this is the turret's pivot.</summary>
    protected Vector3 BarrelLineStart() =>
        _gun is null ? _turret.GlobalPosition : _gun.ToGlobal(Vector3.Back * -_gun.Position.Z);

    /// <summary>Where the pivot of the turret would be if the tank stood at a place on the map, whose height does not matter.</summary>
    protected Vector3 TurretPlaceAt(Vector3 place) =>
        (place with { Y = Ground.HeightBelow(place) }) + Ground.FacingAt(place) * _levelTurret.Y;

    /// <summary>The barrel points along <see cref="AimYaw"/> and <see cref="AimPitch"/> in the world, also from a tilted hull.</summary>
    private void PointTurret()
    {
        if (_gun is null)
        {
            _turret.GlobalRotation = new Vector3(AimPitch, AimYaw, 0f);
            return;
        }

        if (_up != Vector3.Up)
        {
            Vector3 aim = Vector3.Forward.Rotated(Vector3.Right, AimPitch).Rotated(Vector3.Up, AimYaw);
            (_turret.GlobalBasis, float gunPitch) = GroundGeometry.PointFrom(_up, aim);
            _gun.Rotation = new Vector3(gunPitch, 0f, 0f);
            return;
        }

        _turret.GlobalRotation = new Vector3(0f, AimYaw, 0f);
        _gun.Rotation = new Vector3(AimPitch, 0f, 0f);
    }

    /// <summary>Overrides the paint on this tank's own mesh nodes, because tanks share meshes and materials.</summary>
    private void ApplyPaint()
    {
        if (Paint is null)
        {
            return;
        }

        // Nodes from the instanced model scenes are not owned by this scene, hence owned: false.
        foreach (Node node in FindChildren("*", nameof(MeshInstance3D), recursive: true, owned: false))
        {
            var mesh = (MeshInstance3D)node;
            for (int surface = 0; surface < mesh.GetSurfaceOverrideMaterialCount(); surface++)
            {
                if (mesh.GetActiveMaterial(surface)?.ResourcePath == ModelPaintPath)
                {
                    mesh.SetSurfaceOverrideMaterial(surface, Paint);
                }
            }
        }
    }
}
