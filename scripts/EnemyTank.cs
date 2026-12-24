using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using TankGame.Core;
using Point = System.Numerics.Vector2;

namespace TankGame;

/// <summary>
/// A computer-controlled tank. It patrols the map until it sees the player, chases and fires while it does, and
/// searches the last known position when it loses the player or is hit.
/// </summary>
public partial class EnemyTank : Tank
{
    [Export] public float TurretTurnRateDegrees { get; set; } = 120f;

    /// <summary>How far away the next patrol destination is at least, in cells.</summary>
    [Export] public float PatrolLeastCells { get; set; } = 5f;

    [Export] public float PatrolLeastPauseSeconds { get; set; } = 0.5f;
    [Export] public float PatrolMostPauseSeconds { get; set; } = 1.5f;

    /// <summary>The tank turns in place until it faces its route within this angle. Wider swings out further at corners.</summary>
    [Export] public float DriveWithinDegrees { get; set; } = 20f;

    /// <summary>How far along its route the tank steers for, in meters.</summary>
    [Export] public float LookAhead { get; set; } = 1f;

    /// <summary>The tank stops when another tank is this close in front of it, in meters.</summary>
    [Export] public float StopGap { get; set; } = 0.8f;

    /// <summary>Room to leave when driving around another tank, in meters.</summary>
    [Export] public float PassingGap { get; set; } = 0.3f;

    /// <summary>Other tanks within this distance are taken into account when planning a route, in meters.</summary>
    [Export] public float AvoidDistance { get; set; } = 6f;

    /// <summary>How long the tank gets nowhere before it gives up its route. Random, so two that meet do not act together.</summary>
    [Export] public float LeastPatienceSeconds { get; set; } = 0.4f;
    [Export] public float MostPatienceSeconds { get; set; } = 1.2f;

    /// <summary>How far the tank sees, in meters. It sees all around, but not through walls.</summary>
    [Export] public float SightRange { get; set; } = NormalSightRange;

    /// <summary>The farthest the tank fires, in meters between the centers.</summary>
    [Export] public float AttackRange { get; set; } = 10f;

    /// <summary>The most the tank aims beside the player, either way. Chosen again for every shot.</summary>
    [Export] public float AimErrorDegrees { get; set; } = 4f;

    /// <summary>Aims and chases as usual but does not fire.</summary>
    [Export] public bool HoldFire { get; set; }

    /// <summary>How long the player must stay in sight before the tank reacts.</summary>
    [Export] public float ReactionSeconds { get; set; } = 0.5f;

    /// <summary>The tank stops chasing at this distance from the player, in meters between their centers.</summary>
    [Export] public float ChaseDistance { get; set; } = 5f;

    /// <summary>How often a chase may plan a new route.</summary>
    [Export] public float ReplanSeconds { get; set; } = 0.5f;

    /// <summary>How long the tank looks around once it is at the last known position.</summary>
    [Export] public float LookAroundSeconds { get; set; } = 6f;

    /// <summary>The longest a search takes, including the way there.</summary>
    [Export] public float SearchMostSeconds { get; set; } = 20f;

    /// <summary>How far around the last known position the tank looks, in cells driven.</summary>
    [Export] public int SearchCells { get; set; } = 3;

    public const float NormalSightRange = 12f;

    public override Team Team => Team.Enemy;

    public EnemyState State => _mind.State;

    /// <summary>Lines of sight run level at this height, below the top of the walls.</summary>
    private const float SightHeight = 0.7f;

    /// <summary>A waiting tank drives on when the player is this much farther away than the chase distance.</summary>
    private const float ChaseSlack = 1f;

    private const uint WallLayer = 1;
    private const uint TankLayer = 1 << 2;

    private Tank _player = null!;
    private EnemyMind _mind = null!;
    private Gunner _gunner = null!;
    private Node3D _turret = null!;
    private EnemyState _lastState;
    private float _replan;
    private bool _isWaiting;
    private (int Column, int Row) _target;
    private float _routeYaw;

    private PathGrid _paths = null!;
    private IReadOnlyList<Tank> _tanks = [];
    private Random _random = null!;
    private RouteFollower? _route;
    private ProgressWatch _progress = null!;
    private float _pause;

    private Point MapPosition => MapPositionOf(this);

    /// <summary>Call before adding the enemy to the scene. The list has the player, may still grow, and may include this tank.</summary>
    public void Prepare(PathGrid paths, IReadOnlyList<Tank> tanks, int seed)
    {
        _paths = paths;
        _tanks = tanks;
        _player = tanks.First(tank => tank.Team != Team);
        _random = new Random(seed);
    }

    public override void _Ready()
    {
        base._Ready();
        _mind = new EnemyMind(ReactionSeconds, LookAroundSeconds, SearchMostSeconds);
        _gunner = new Gunner(AttackRange, Mathf.DegToRad(AimErrorDegrees), _random);
        _turret = GetNode<Node3D>("Turret");
        var bar = GetNode<HealthBar>("HealthBar");
        bar.Display(CurrentHitPoints, HitPoints);
        Damaged += () => bar.Display(CurrentHitPoints, HitPoints);
        _pause = RandomBetween(PatrolLeastPauseSeconds, PatrolMostPauseSeconds);
    }

    protected override void Act(float delta)
    {
        bool seesPlayer = SeesPlayer();
        _mind.Update(seesPlayer ? MapPositionOf(_player) : null, delta);
        if (State != _lastState)
        {
            // The old route leads to the wrong place.
            _lastState = State;
            _route = null;
            _replan = 0f;
            _pause = 0f;
            _isWaiting = false;
            if (State == EnemyState.Chase)
            {
                _gunner.ChooseError();
            }
        }

        switch (State)
        {
            case EnemyState.Patrol:
                Patrol(delta);
                break;
            case EnemyState.Chase:
                Chase(delta);
                break;
            case EnemyState.Search:
                Search(delta);
                break;
        }

        if (AimTarget() is { } yaw)
        {
            TurnTurret(yaw, delta);
            Attack(seesPlayer, yaw, delta);
        }
    }

    protected override void OnHit(Hit hit)
    {
        _mind.FeelHit(new Point(hit.Origin.X, hit.Origin.Z));

        // A new shot during a search can come from somewhere else.
        if (State == EnemyState.Search && !_mind.IsLookingAround)
        {
            _route = null;
            _replan = 0f;
        }
    }

    /// <summary>
    /// Where the turret should point: a little beside the player in a chase, at the last known position on the way
    /// there, and otherwise along the route. Null leaves it where it is.
    /// </summary>
    private float? AimTarget()
    {
        bool watches = State == EnemyState.Chase || (State == EnemyState.Search && !_mind.IsLookingAround);
        Point toTarget = _mind.LastKnown - MapPosition;
        if (watches && toTarget.LengthSquared() > 1f)
        {
            float error = State == EnemyState.Chase ? _gunner.AimError : 0f;
            return Mathf.Atan2(-toTarget.X, -toTarget.Y) + error;
        }

        return _route is null ? null : _routeYaw;
    }

    /// <summary>Fires when the turret points where it should and nothing is in the way.</summary>
    private void Attack(bool seesPlayer, float yaw, float delta)
    {
        float distance = Point.Distance(MapPositionOf(_player), MapPosition);
        bool isClear = seesPlayer && HasClearShot(distance);
        if (_gunner.Update(State, seesPlayer, distance, Mathf.AngleDifference(AimYaw, yaw), isClear, HoldFire, delta) && TryFire())
        {
            _gunner.ChooseError();
        }
    }

    /// <summary>Whether a shell fired now would meet no wall or other enemy before it is as far away as the player.</summary>
    private bool HasClearShot(float distance)
    {
        Vector3 pivot = _turret.GlobalPosition;
        Vector3 end = pivot + Vector3.Forward.Rotated(Vector3.Up, AimYaw) * distance;
        using var query = PhysicsRayQueryParameters3D.Create(pivot, end, WallLayer | TankLayer, [GetRid()]);
        using Godot.Collections.Dictionary hit = GetWorld3D().DirectSpaceState.IntersectRay(query);
        return hit.Count == 0 || hit["collider"].AsGodotObject() == _player;
    }

    /// <summary>Whether no wall hides the middle of the player and it is near enough.</summary>
    private bool SeesPlayer()
    {
        if (_player.IsDestroyed || Point.Distance(MapPositionOf(_player), MapPosition) > SightRange)
        {
            return false;
        }

        Vector3 height = Vector3.Up * SightHeight;
        using var query = PhysicsRayQueryParameters3D.Create(
            GlobalPosition + height, _player.GlobalPosition + height, WallLayer);
        using Godot.Collections.Dictionary wall = GetWorld3D().DirectSpaceState.IntersectRay(query);
        return wall.Count == 0;
    }

    private void Chase(float delta)
    {
        float distance = Point.Distance(_mind.LastKnown, MapPosition);
        _isWaiting = distance <= ChaseDistance + (_isWaiting ? ChaseSlack : 0f);
        if (_isWaiting)
        {
            _route = null;
            Drive(0f, 0f, delta);
            return;
        }

        DriveToLastKnown(delta);
    }

    private void Search(float delta)
    {
        if (!_mind.IsLookingAround)
        {
            if (DriveToLastKnown(delta))
            {
                _mind.ArriveAtLastKnown();
            }

            return;
        }

        if (_route is null)
        {
            (int Column, int Row)? nearby = SearchRules.ChooseNearby(
                _paths.Map, _paths.CellAt(_mind.LastKnown), _paths.CellAt(MapPosition),
                _paths.CellsWithin(NearbyTanks(teamOnly: true)), SearchCells, _random);
            if (nearby is not { } cell || !SetDestination(cell, teamOnly: true))
            {
                Drive(0f, 0f, delta);
                return;
            }
        }

        FollowRoute(delta);
    }

    /// <summary>
    /// Keeps driving to the last known position, or as near as other enemies allow, following it when it
    /// moves. Returns whether the tank cannot get any nearer for now.
    /// </summary>
    private bool DriveToLastKnown(float delta)
    {
        _replan -= delta;
        (int Column, int Row) target = _paths.CellAt(_mind.LastKnown);
        if (_replan <= 0f && (_route is null || target != _target))
        {
            _replan = ReplanSeconds;
            _target = target;
            (int Column, int Row) own = _paths.CellAt(MapPosition);

            // The player is left out: where it is now must not steer an enemy that does not see it.
            (int Column, int Row) nearest = SearchRules.NearestReachable(
                _paths.Map, own, target, _paths.CellsWithin(NearbyTanks(teamOnly: true)));
            if (nearest == own || !SetDestination(nearest, teamOnly: true))
            {
                _route = null;
                Drive(0f, 0f, delta);
                return true;
            }
        }

        if (_route is null)
        {
            Drive(0f, 0f, delta);
            return false;
        }

        return FollowRoute(delta) == Progress.Arrived;
    }

    private void Patrol(float delta)
    {
        if (_route is not null)
        {
            switch (FollowRoute(delta))
            {
                case Progress.Arrived:
                    _pause = RandomBetween(PatrolLeastPauseSeconds, PatrolMostPauseSeconds);
                    break;
                case Progress.Blocked:
                    // Something is in the way, so go somewhere else.
                    PickDestination();
                    break;
            }

            return;
        }

        Drive(0f, 0f, delta);
        _pause -= delta;
        if (_pause <= 0f)
        {
            PickDestination();
        }
    }

    private void PickDestination()
    {
        (int Column, int Row)? destination = PatrolRules.ChooseDestination(
            _paths.Map, _paths.CellAt(MapPosition), _paths.CellsWithin(NearbyTanks()), PatrolLeastCells, _random);
        if (destination is not { } cell || !SetDestination(cell))
        {
            // Boxed in. Look again after a while.
            _pause = PatrolMostPauseSeconds;
        }
    }

    /// <summary>
    /// Plans a route around walls and nearby tanks to the middle of a cell. Returns false, with no route,
    /// when there is no way there or another tank is on the cell.
    /// </summary>
    /// <param name="teamOnly">Leaves the player out, and keeps the tank moving when it changes its route on the way.</param>
    private bool SetDestination((int Column, int Row) cell, bool teamOnly = false)
    {
        List<Point>? points = _paths.FindRoute(MapPosition, cell, Radius, NearbyTanks(teamOnly), isMoving: teamOnly);
        _route = points is null ? null : new RouteFollower(points, new Handling(
            Speed, Mathf.DegToRad(TurnRateDegrees), LookAhead, Mathf.DegToRad(DriveWithinDegrees)));
        _progress = new ProgressWatch(RandomBetween(LeastPatienceSeconds, MostPatienceSeconds));
        return _route is not null;
    }

    private enum Progress
    {
        Driving,
        Arrived,
        Blocked,
    }

    /// <summary>
    /// Drives along the route for one tick, waiting for tanks in front. The route ends on arrival, and
    /// when the tank has been getting nowhere for a while.
    /// </summary>
    private Progress FollowRoute(float delta)
    {
        DriveCommand command = _route!.Steer(MapPosition, GlobalRotation.Y, delta);
        _routeYaw = command.Yaw;
        bool wait = command.Throttle > 0f && IsTankAhead(Mathf.Min(StopGap, command.Left));
        Drive(wait ? 0f : command.Throttle, command.Turn, delta);

        if (_route.HasArrived)
        {
            _route = null;
            return Progress.Arrived;
        }

        if (_progress.IsStuck(_route.Leg, _route.SecondsToNextPoint, delta))
        {
            _route = null;
            return Progress.Blocked;
        }

        return Progress.Driving;
    }

    private void TurnTurret(float yaw, float delta) =>
        AimYaw = Mathf.RotateToward(AimYaw, yaw, Mathf.DegToRad(TurretTurnRateDegrees) * delta);

    /// <summary>Looks no further than the next point of the route, so a tank beyond a turn does not count.</summary>
    private bool IsTankAhead(float distance)
    {
        Vector3 forward = -GlobalBasis.Z * distance;
        Point here = MapPosition;
        Point ahead = here + new Point(forward.X, forward.Z);
        foreach (Tank tank in _tanks)
        {
            if (IsInPlay(tank) && !Clearance.IsClear(here, ahead, new Circle(MapPositionOf(tank), Radius + tank.Radius)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The room that nearby tanks take up for the middle of this one.</summary>
    private List<Circle> NearbyTanks(bool teamOnly = false)
    {
        var circles = new List<Circle>();
        foreach (Tank tank in _tanks)
        {
            Point position = MapPositionOf(tank);
            if (IsInPlay(tank) && !(teamOnly && tank == _player) && Point.Distance(position, MapPosition) <= AvoidDistance)
            {
                circles.Add(new Circle(position, Radius + tank.Radius + PassingGap));
            }
        }

        return circles;
    }

    private bool IsInPlay(Tank tank) => tank != this && !tank.IsDestroyed;

    private float RandomBetween(float least, float most) => Mathf.Lerp(least, most, _random.NextSingle());

    private static Point MapPositionOf(Tank tank) => new(tank.GlobalPosition.X, tank.GlobalPosition.Z);
}
