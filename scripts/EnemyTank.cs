using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using TankGame.Core;
using Point = System.Numerics.Vector2;

namespace TankGame;

/// <summary>
/// A computer-controlled tank. It patrols the map until it sees the player, chases and fires while it does, and
/// searches the last known position when it loses the player or is hit. It sees a short way all around, and
/// farther along its turret the longer it stands still. In a chase it sees much farther in
/// all directions, and goes on for a while without sight.
/// </summary>
public partial class EnemyTank : Tank
{
    /// <summary>The name of the type on the score board.</summary>
    [Export] public string DisplayName { get; set; } = "Standard";

    /// <summary>What destroying it is worth in survival.</summary>
    [Export] public int Points { get; set; } = 50;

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

    /// <summary>
    /// The farthest the tank sees along its turret, in meters, after standing still long enough. Walls block its sight.
    /// Below the short range it limits sight in all directions. May change at any time.
    /// </summary>
    [Export] public float SightRange { get; set; } = NormalSightRange;

    /// <summary>How far the tank always sees in all directions, in meters.</summary>
    [Export] public float ShortSightRange { get; set; } = 10f;

    /// <summary>How long the tank must stand still to see as far as it can.</summary>
    [Export] public float SightExtendSeconds { get; set; } = 1.5f;

    /// <summary>How long a moving tank takes to lose all of its longer sight. May change at any time.</summary>
    [Export] public float SightShrinkSeconds { get; set; } = NormalSightShrinkSeconds;

    /// <summary>The full width of the longer sight along the turret.</summary>
    [Export] public float SightConeDegrees { get; set; } = 45f;

    /// <summary>
    /// How far a chasing tank sees in all directions, also while it drives, as a multiple of <see cref="SightRange"/>.
    /// At least 1, or it could lose a player that it has just seen by driving off.
    /// </summary>
    [Export] public float ChaseSightFactor { get; set; } = 1.25f;

    /// <summary>A tank at or below this speed counts as standing still, in m/s.</summary>
    [Export] public float StillSpeed { get; set; } = 0.2f;

    /// <summary>The farthest the tank fires, in meters between the centers.</summary>
    [Export] public float AttackRange { get; set; } = 10f;

    /// <summary>The most the tank aims beside the player, either way. Chosen again for every shot.</summary>
    [Export] public float AimErrorDegrees { get; set; } = 4f;

    /// <summary>Aims and chases as usual but does not fire.</summary>
    [Export] public bool HoldFire { get; set; }

    /// <summary>How long the player must stay in sight before the tank reacts.</summary>
    [Export] public float ReactionSeconds { get; set; } = 0.5f;

    /// <summary>How long a chase goes on without sight of the player before the tank searches. May change at any time.</summary>
    [Export] public float ChaseBlindSeconds { get; set; } = NormalChaseBlindSeconds;

    /// <summary>
    /// How long a chasing tank must have the player back in sight, without a break, before it fires. May change at any time.
    /// </summary>
    [Export] public float ReturnSeconds { get; set; } = 0.2f;

    /// <summary>
    /// A chasing tank that sees the player stops at this distance from it, in meters between their centers.
    /// Without sight it drives on to the last known position.
    /// </summary>
    [Export] public float ChaseDistance { get; set; } = 8f;

    /// <summary>How often a chase may plan a new route.</summary>
    [Export] public float ReplanSeconds { get; set; } = 0.5f;

    /// <summary>
    /// How long another enemy must block the line of fire of a standing tank before it goes to a place with a clear one.
    /// Longer than the reload, so a tank that still gets to fire stays.
    /// </summary>
    [Export] public float BlockedLineSeconds { get; set; } = 2.5f;

    /// <summary>How far away such a place may be, in cells driven.</summary>
    [Export] public int FiringPlaceCells { get; set; } = 12;

    /// <summary>Room to leave beside a line of fire when choosing such a place, in meters, because aim is not exact.</summary>
    [Export] public float FiringLineRoom { get; set; } = 0.5f;

    /// <summary>How long the tank looks around once it is at the last known position.</summary>
    [Export] public float LookAroundSeconds { get; set; } = 6f;

    /// <summary>The longest a search takes, including the way there.</summary>
    [Export] public float SearchMostSeconds { get; set; } = 20f;

    /// <summary>How far around the last known position the tank looks, in cells driven.</summary>
    [Export] public int SearchCells { get; set; } = 3;

    /// <summary>
    /// The farthest a hiding tank fires, in place of <see cref="AttackRange"/>. Less if its shells do not fly that far.
    /// </summary>
    [Export] public float HidingAttackRange { get; set; } = 16f;

    /// <summary>How long the player must stay in sight before a hiding tank reacts, in place of <see cref="ReactionSeconds"/>.</summary>
    [Export] public float HidingReactionSeconds { get; set; } = 0.25f;

    /// <summary>How long a hiding tank stays in cover between two attacks. Random between the two.</summary>
    [Export] public float LeastCoverSeconds { get; set; } = 0.8f;
    [Export] public float MostCoverSeconds { get; set; } = 2.2f;

    /// <summary>How long a hiding tank goes on without sight of the player before it returns.</summary>
    [Export] public float QuietSeconds { get; set; } = 8f;

    public const float NormalSightRange = 24f;

    /// <summary>The normal <see cref="ChaseBlindSeconds"/>, as <see cref="NormalSightRange"/>.</summary>
    public const float NormalChaseBlindSeconds = 5f;

    /// <summary>The normal <see cref="SightShrinkSeconds"/>, as <see cref="NormalSightRange"/>.</summary>
    public const float NormalSightShrinkSeconds = 1f;

    public override Team Team => Team.Enemy;

    public EnemyState State => _mind.State;

    /// <summary>Lines of sight run at this height above the ground, below the top of the walls. On hills the gun aims at it too.</summary>
    private const float SightHeight = 0.7f;

    /// <summary>A waiting tank drives on when the player is this much farther away than the chase distance.</summary>
    private const float ChaseSlack = 1f;

    private const uint WallLayer = 1;
    private const uint TankLayer = 1 << 2;

    private Tank _player = null!;
    private ShellValues _shell;
    private EnemyMind _mind = null!;
    private Gunner _gunner = null!;
    private Sight _sight = null!;

    /// <summary>The sight outside a chase, as set on the scene.</summary>
    private SightValues _normalSight = null!;

    /// <summary>What the ray queries leave out. Kept, because a query without its own list makes a new one each time and leaves it to the garbage collector.</summary>
    private Godot.Collections.Array<Rid> _self = null!;
    private readonly Godot.Collections.Array<Rid> _nothing = [];
    private EnemyState _lastState;
    private float _replan;
    private bool _isWaiting;
    private (int Column, int Row) _target;
    private float _routeYaw;
    private BlockedLineWatch _blockedLine = null!;

    /// <summary>Where the tank is going to get a clear line of fire. Null when it is not on such a drive.</summary>
    private Point? _firingPlace;

    /// <summary>The cell the player was on when the firing place was chosen.</summary>
    private (int Column, int Row) _firingTarget;

    private PathGrid _paths = null!;
    private IReadOnlyList<Tank> _tanks = [];
    private Random _random = null!;
    private RouteFollower? _route;
    private ProgressWatch _progress = null!;
    private float _pause;

    /// <summary>How the tank hides and fights around its hiding place. Null when it patrols.</summary>
    private Ambush? _ambush;

    /// <summary>Whether the tank drives backward along its route.</summary>
    private bool _backs;

    private Point MapPosition => MapPositionOf(this);

    /// <summary>Call before adding the enemy to the scene. The list has the player, may still grow, and may include this tank.</summary>
    /// <param name="shell">The shell it fires, which decides how far it can shoot.</param>
    public void Prepare(PathGrid paths, IReadOnlyList<Tank> tanks, ShellValues shell, int seed)
    {
        _shell = shell;
        _paths = paths;
        _tanks = tanks;
        _player = tanks.First(tank => tank.Team != Team);
        _random = new Random(seed);
        ShotRandom = ShotSpread.RandomFor(seed);
    }

    public override void _Ready()
    {
        base._Ready();
        _mind = new EnemyMind(ReactionSeconds, ChaseBlindSeconds, LookAroundSeconds, SearchMostSeconds);
        _gunner = new Gunner(AttackRange, Mathf.DegToRad(AimErrorDegrees), _random);
        _normalSight = new SightValues
        {
            ShortRange = ShortSightRange,
            LongRange = SightRange,
            ExtendSeconds = SightExtendSeconds,
            ShrinkSeconds = SightShrinkSeconds,
            ConeDegrees = SightConeDegrees,
            StillSpeed = StillSpeed,
        };
        _sight = new Sight(_normalSight);
        _blockedLine = new BlockedLineWatch(BlockedLineSeconds);
        _self = [GetRid()];
        var bar = GetNode<HealthBar>("HealthBar");
        bar.Display(CurrentHitPoints, HitPoints);
        Damaged += () => bar.Display(CurrentHitPoints, HitPoints);
        Repaired += () => bar.Display(CurrentHitPoints, HitPoints);
        var icons = bar.GetNode<EffectIcons>("EffectIcons");
        PowerUpsChanged += () => icons.Display(PowerUps.Kinds, IsFrozen && !IsDestroyed);
        FrozenChanged += () => icons.Display(PowerUps.Kinds, IsFrozen);
        _pause = RandomBetween(PatrolLeastPauseSeconds, PatrolMostPauseSeconds);
    }

    protected override void Act(float delta)
    {
        UpdateSight(delta);
        bool seesPlayer = SeesPlayer() && _ambush?.IsGone(MapPositionOf(_player)) != true;
        bool wasBlind = _mind.IsBlind;
        _mind.ChaseSeconds = ChaseBlindSeconds;
        _mind.ReturnSeconds = ReturnSeconds;
        _mind.Update(seesPlayer ? MapPositionOf(_player) : null, delta);
        if (State != _lastState)
        {
            _lastState = State;
            if (State == EnemyState.Patrol || _firingPlace is null)
            {
                // The old route leads to the wrong place. The way to a firing place may lead out of sight, so that one stays.
                _firingPlace = null;
                _route = null;
            }

            _blockedLine.Restart();
            _replan = 0f;
            _pause = 0f;
            _isWaiting = false;
            if (State == EnemyState.Chase)
            {
                _gunner.ChooseError();
            }
        }
        else if (wasBlind && !_mind.IsBlind)
        {
            // It aims anew, not with the aim from before.
            _gunner.ChooseError();
        }

        switch (State)
        {
            case var _ when _ambush is not null:
                FightFromCover(_ambush, seesPlayer, delta);
                break;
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
            float pitch = Watches ? PitchTo(BarrelLineStart(), _mind.LastKnown) : 0f;
            TurnTurret(yaw, pitch, delta);
            Attack(seesPlayer, yaw, pitch, delta);
        }
    }

    /// <summary>Makes the tank hide where it is until the player comes near, and then fight around that place. Call after
    /// <see cref="Prepare"/> and before it is added to the scene.</summary>
    /// <param name="route">For the red strips, which it keeps off.</param>
    /// <param name="mostMeters">How far it goes from its hiding place.</param>
    /// <param name="wakeMeters">How near the player wakes it, also without being seen.</param>
    public void HideAndWait(SiegeRoute route, float mostMeters, float wakeMeters)
    {
        _ambush = new Ambush(this, route, mostMeters, wakeMeters);
        AttackRange = Mathf.Min(HidingAttackRange, ShellReach());
        ReactionSeconds = HidingReactionSeconds;
        GetNode<HealthBar>("HealthBar").Hide();
    }

    /// <summary>How far away a shell from this gun, fired level, can still strike a tank.</summary>
    private float ShellReach()
    {
        const float Barrel = 1f;
        return (float)ShellFlight.Range(GetNode<Node3D>("Turret").Position.Y, 0d, _shell.Speed, _shell.Gravity) + Barrel;
    }

    private void FightFromCover(Ambush ambush, bool seesPlayer, float delta)
    {
        if (!ambush.HasBegun)
        {
            ambush.Begin(_paths, new AmbushValues
            {
                LeastCover = LeastCoverSeconds,
                MostCover = MostCoverSeconds,
                Quiet = QuietSeconds,
            }, _random);
            _paths = ambush.Paths;
        }

        // The camera looks over the walls, and the bar would give a hiding tank away.
        GetNode<HealthBar>("HealthBar").Visible = State != EnemyState.Patrol;

        ambush.Act(
            State != EnemyState.Patrol, seesPlayer, MapPositionOf(_player), _mind.LastKnown, delta,
            () => _mind.FeelHit(MapPositionOf(_player)), _mind.Forget);
    }

    // What an ambush needs from the tank that it drives.
    internal Point MapPlace => MapPosition;

    internal bool HasRoute => _route is not null;

    /// <summary>Plans a route to a cell. The tank backs up along it when it faces away from its beginning.</summary>
    internal bool PlanRoute((int Column, int Row) cell) => SetDestination(cell);

    internal Progress Follow(float delta) => FollowRoute(delta);

    internal void DropRoute() => _route = null;

    /// <summary>Lets a hiding tank drive where a tree has been felled. Its map is a copy of its own.</summary>
    public void OpenTree(int column, int row) => _ambush?.OpenTree(column, row);

    internal void Stand(float delta)
    {
        DropRoute();
        Drive(0f, 0f, delta);
    }

    /// <summary>The room that all tanks near by take up for the middle of this one, and the other enemies also where they are going.</summary>
    internal List<Circle> RoomOfOthers() =>
        [.. NearbyTanks(), .. OtherEnemies().Where(enemy => enemy._ambush?.Destination is not null)
            .Select(enemy => new Circle(enemy._ambush!.Destination!.Value, Radius + enemy.Radius + PassingGap))];

    internal IReadOnlyList<Circle> OthersInLine() =>
        [.. OtherEnemies().Select(enemy => new Circle(enemy._ambush?.Destination ?? enemy.MapPosition, enemy.Radius))];

    private bool IsBehind(Point point)
    {
        Point toPoint = point - MapPosition;
        return new Vector3(toPoint.X, 0f, toPoint.Y).Dot(GlobalBasis.Z) > 0f;
    }

    protected override void OnHit(Hit hit)
    {
        _ambush?.FeelHit();
        if (!hit.ShowsShooter && State != EnemyState.Patrol)
        {
            // It already has a better idea of where the player is.
            return;
        }

        _mind.FeelHit(new Point(hit.Origin.X, hit.Origin.Z));

        // A new shot can come from somewhere else than where the tank is going.
        if (_mind.IsBlind || (State == EnemyState.Search && !_mind.IsLookingAround))
        {
            _route = null;
            _firingPlace = null;
            _replan = 0f;
        }
    }

    /// <summary>Whether the turret points at the last known position rather than along the route.</summary>
    private bool Watches => State == EnemyState.Chase || (State == EnemyState.Search && !_mind.IsLookingAround);

    /// <summary>
    /// Where the turret should point: a little beside the player while it is in sight, at the last known position on
    /// the way there, and otherwise along the route. Null leaves it where it is.
    /// </summary>
    private float? AimTarget()
    {
        if (_ambush is not null && State == EnemyState.Patrol)
        {
            return _ambush.WatchYaw;
        }

        Point toTarget = _mind.LastKnown - MapPosition;
        if (Watches && toTarget.LengthSquared() > 1f)
        {
            // The spread of the shots takes the place of this error.
            bool errs = State == EnemyState.Chase && !_mind.IsBlind && !AdminPanel.Settings.ShotSpread.IsOn;
            float error = errs ? _gunner.AimError : 0f;
            return Mathf.Atan2(-toTarget.X, -toTarget.Y) + error;
        }

        return _route is null ? null : _routeYaw;
    }

    /// <summary>
    /// How far to raise the gun so that a shell from this pivot hits the player at a point, or as near to that as the
    /// gun goes. Level when both tanks are on level ground.
    /// </summary>
    private float PitchTo(Vector3 pivot, Point target)
    {
        float height = Ground.HeightAt(target.X, target.Y);
        return height == 0f && Ground.HeightBelow(pivot) == 0f ? 0f : ShotFrom(pivot).PitchTo(
            new System.Numerics.Vector3(target.X, height + SightHeight, target.Y),
            Mathf.DegToRad(LowestGunDegrees), Mathf.DegToRad(HighestGunDegrees));
    }

    private GunShot ShotFrom(Vector3 pivot) => new(
        new System.Numerics.Vector3(pivot.X, pivot.Y, pivot.Z), BarrelLineStart().DistanceTo(MuzzlePosition), _shell.Speed, _shell.Gravity);

    /// <summary>Fires when the tank is ready to, the turret and the gun point where they should and nothing is in the way.</summary>
    private void Attack(bool seesPlayer, float yaw, float pitch, float delta)
    {
        float distance = Point.Distance(MapPositionOf(_player), MapPosition);
        bool isClear = seesPlayer && HasClearShot(distance);
        _gunner.Reach = ShotReach();
        float offAim = Mathf.Max(Mathf.Abs(Mathf.AngleDifference(AimYaw, yaw)), Mathf.Abs(pitch - AimPitch));
        if (_gunner.Update(State, seesPlayer, distance, offAim, isClear, HoldFire, delta)
            && _mind.IsReadyToFire && TryFire())
        {
            _gunner.ChooseError();
            _blockedLine.Restart();
            _ambush?.CountShot();
        }
    }

    /// <summary>
    /// How far from the middle of the tank a shell fired now would land on open ground, where the gun is level. Without
    /// a limit on a map with hills, where <see cref="HasClearShot"/> follows the shell over the real ground.
    /// </summary>
    private float ShotReach()
    {
        if (!Ground.IsFlat)
        {
            return float.PositiveInfinity;
        }

        Vector3 muzzle = MuzzlePosition;
        double flight = ShellFlight.Range(muzzle.Y - _shell.GroundHeight, 0d, _shell.Speed, _shell.Gravity);
        return Point.Distance(new Point(muzzle.X, muzzle.Z), MapPosition) + (float)flight;
    }

    /// <summary>Whether a shell fired now would meet no wall, hill or other enemy before it is as far away as the player.</summary>
    private bool HasClearShot(float distance)
    {
        Vector3 pivot = BarrelLineStart();
        Vector3 end = pivot + Vector3.Forward.Rotated(Vector3.Up, AimYaw) * distance;
        if (!Ground.IsFlat)
        {
            end.Y = ShotFrom(pivot).HeightAt(distance, AimPitch);
        }

        using var query = PhysicsRayQueryParameters3D.Create(pivot, end, WallLayer | TankLayer, _self);
        using Godot.Collections.Dictionary hit = GetWorld3D().DirectSpaceState.IntersectRay(query);
        return (hit.Count == 0 || hit["collider"].AsGodotObject() == _player)
            && HitsPlayerAt(new Point(end.X, end.Z), pivot, AimPitch);
    }

    /// <summary>Whether a shot that this tank aims from a place would get past the hills to the player at a point.</summary>
    internal bool ShotPassesHills(Point from, Point target)
    {
        Vector3 pivot = TurretPlaceAt(new Vector3(from.X, 0f, from.Y));
        return HitsPlayerAt(target, pivot, PitchTo(pivot, target));
    }

    /// <summary>Whether a shell gets past the hills to the player at a point. Leaves out all else in the way.</summary>
    private bool HitsPlayerAt(Point target, Vector3 pivot, float pitch) =>
        Ground.IsFlat || ShotFrom(pivot).Reaches(Ground, target, _player.Radius, _player.Height, pitch);

    /// <summary>Uses the speed that the last move really had, so a tank that is waiting or blocked counts as still.</summary>
    private void UpdateSight(float delta)
    {
        SightValues values = _normalSight with { LongRange = SightRange, ShrinkSeconds = SightShrinkSeconds };
        _sight.Values = State == EnemyState.Chase ? values.InChase(ChaseSightFactor) : values;

        _sight.Update(GetRealVelocity().Length(), delta);
    }

    /// <summary>Whether the middle of the player is within sight and no wall or hill hides it.</summary>
    private bool SeesPlayer()
    {
        if (_player.IsDestroyed || !_sight.IsWithin(MapPosition, AimYaw, MapPositionOf(_player)))
        {
            return false;
        }

        Vector3 height = Vector3.Up * SightHeight;
        using var query = PhysicsRayQueryParameters3D.Create(
            GlobalPosition + height, _player.GlobalPosition + height, WallLayer, _nothing);
        using Godot.Collections.Dictionary wall = GetWorld3D().DirectSpaceState.IntersectRay(query);
        return wall.Count == 0 && !Ground.Hides(query.From, query.To);
    }

    private void Chase(float delta)
    {
        if (ContinueToFiringPlace(delta))
        {
            return;
        }

        bool isBehindHill = StandsBehindHill();
        if (_blockedLine.Update(isBehindHill || StandsBehindAnother(), delta)
            && (GoToFiringPlace() || (isBehindHill && GoNearby())))
        {
            FollowRoute(delta);
            return;
        }

        if (_mind.IsBlind)
        {
            _isWaiting = false;
            DriveToLastKnown(delta);
            return;
        }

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

    /// <summary>Whether the tank stands still and sees the player, but another enemy is in the line between them.</summary>
    private bool StandsBehindAnother() =>
        !_mind.IsBlind && GetRealVelocity().Length() <= StillSpeed
        && FiringPlaces.IsBlocked(MapPosition, _mind.LastKnown, OtherEnemies()
            .Select(enemy => new Circle(enemy.MapPosition, enemy.Radius)));

    /// <summary>
    /// Whether the tank stands still and sees the player, but its gun cannot hit the player because of a hill, which is
    /// in the way or too steep.
    /// </summary>
    private bool StandsBehindHill() =>
        !Ground.IsFlat && !_mind.IsBlind && GetRealVelocity().Length() <= StillSpeed
        && !ShotPassesHills(MapPosition, _mind.LastKnown);

    /// <summary>
    /// Plans a drive to a random cell close by, so that a tank that cannot hit the player from anywhere is not an easy
    /// target. Returns false when there is none.
    /// </summary>
    private bool GoNearby()
    {
        (int Column, int Row)? nearby = SearchRules.ChooseNearby(
            _paths.Map, _paths.OpenCellAt(MapPosition), _paths.CellAt(MapPosition),
            _paths.CellsWithin(NearbyTanks()), SearchCells, _random);
        if (nearby is not { } cell || !SetDestination(cell))
        {
            return false;
        }

        FollowToPlace(cell);
        return true;
    }

    /// <summary>Plans a drive to a place with a clear line of fire. Returns false when there is none.</summary>
    private bool GoToFiringPlace()
    {
        List<Circle> room = [];
        foreach (Tank tank in _tanks.Where(IsInPlay))
        {
            float radius = Radius + tank.Radius + PassingGap;
            room.Add(new Circle(MapPositionOf(tank), radius));
            if (tank is EnemyTank { _firingPlace: { } taken })
            {
                room.Add(new Circle(taken, radius));
            }
        }

        // Within this distance it sees the player wherever its turret points, so it does not arrive blind.
        float range = Mathf.Min(ChaseDistance, Mathf.Min(ShortSightRange, SightRange));
        (int Column, int Row)? place = _paths.FindFiringPlace(
            StartCell(room, _paths.CellAt(_mind.LastKnown)), _mind.LastKnown, room, FiringPlaceCells, range, Radius, FiringLineRoom,
            [.. OtherEnemies().Select(enemy => new Circle(enemy._firingPlace ?? enemy.MapPosition, enemy.Radius))],
            [.. OtherEnemies().Where(enemy => enemy.State == EnemyState.Chase)
                .Select(enemy => enemy._firingPlace ?? enemy.MapPosition)],
            Ground.IsFlat ? null : from => ShotPassesHills(from, _mind.LastKnown));
        if (place is not { } cell || !SetDestination(cell))
        {
            return false;
        }

        FollowToPlace(cell);
        return true;
    }

    /// <summary>Keeps the planned route until the tank is there or the player leaves its cell.</summary>
    private void FollowToPlace((int Column, int Row) cell)
    {
        _firingPlace = _paths.CenterOf(cell.Column, cell.Row);
        _firingTarget = _paths.CellAt(_mind.LastKnown);
        _isWaiting = false;
    }

    /// <summary>
    /// Drives on to the firing place, also out of sight of the player. Gives it up when the player turns out to have
    /// left its cell. Returns false when there is no such drive.
    /// </summary>
    private bool ContinueToFiringPlace(float delta)
    {
        if (_firingPlace is null)
        {
            return false;
        }

        if (_paths.CellAt(_mind.LastKnown) != _firingTarget)
        {
            _firingPlace = null;
            _route = null;
            _replan = 0f;
            return false;
        }

        if (FollowRoute(delta) != Progress.Driving)
        {
            _firingPlace = null;
        }

        return true;
    }

    private IEnumerable<EnemyTank> OtherEnemies() => _tanks.OfType<EnemyTank>().Where(IsInPlay);

    private void Search(float delta)
    {
        if (!_mind.IsLookingAround)
        {
            if (ContinueToFiringPlace(delta))
            {
                return;
            }

            if (DriveToLastKnown(delta))
            {
                _mind.ArriveAtLastKnown();
            }

            return;
        }

        if (_route is null)
        {
            if (_pause > 0f)
            {
                _pause -= delta;
                Drive(0f, 0f, delta);
                return;
            }

            (int Column, int Row)? nearby = SearchRules.ChooseNearby(
                _paths.Map, _paths.OpenCellAt(_mind.LastKnown), _paths.CellAt(MapPosition),
                _paths.CellsWithin(NearbyTanks(teamOnly: true)), SearchCells, _random);
            if (nearby is not { } cell || !SetDestination(cell, teamOnly: true))
            {
                // Finding a way off a blocked cell takes long, so do not try it on every tick.
                (int column, int row) = _paths.CellAt(MapPosition);
                _pause = _paths.Map.IsDrivable(column, row) ? 0f : ReplanSeconds;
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
            List<Circle> others = NearbyTanks(teamOnly: true);
            (int Column, int Row) nearest = SearchRules.NearestReachable(
                _paths.Map, StartCell(others, target), target, _paths.CellsWithin(others));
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
        List<Circle> others = NearbyTanks();
        (int Column, int Row)? destination = PatrolRules.ChooseDestination(
            _paths.Map, StartCell(others), _paths.CellsWithin(others), PatrolLeastCells, _random);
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
        List<Point>? points = _paths.FindRoute(
            MapPosition, cell, Radius, NearbyTanks(teamOnly), CanDriveTo, isMoving: teamOnly);
        _route = points is null ? null : new RouteFollower(points, new Handling(
            Speed, Mathf.DegToRad(TurnRateDegrees), LookAhead, Mathf.DegToRad(DriveWithinDegrees)));
        _backs = _ambush is not null && points is not null && IsBehind(points[1]);
        _progress = new ProgressWatch(RandomBetween(LeastPatienceSeconds, MostPatienceSeconds));
        return _route is not null;
    }

    /// <summary>
    /// The cell to plan from: its own, or an open one from which it can go on when its middle is on the cell of a
    /// fence, tree or anything else that is not passable.
    /// </summary>
    internal (int Column, int Row) StartCell(IReadOnlyList<Circle> others, (int Column, int Row)? destination = null) =>
        _paths.StartOf(MapPosition, destination, Radius, others, CanDriveTo);

    /// <summary>Whether the tank can drive straight there without touching anything on the way.</summary>
    private bool CanDriveTo(Point point) =>
        !TestMove(GlobalTransform, new Vector3(point.X, GlobalPosition.Y, point.Y) - GlobalPosition);

    internal enum Progress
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
        if (IsFrozen)
        {
            // Standing still now is not a reason to look for another route.
            Drive(0f, 0f, delta);
            return Progress.Driving;
        }

        DriveCommand command = _route!.Steer(MapPosition, GlobalRotation.Y + (_backs ? Mathf.Pi : 0f), delta, PowerUps.SpeedFactor);
        _routeYaw = command.Yaw;
        bool wait = command.Throttle > 0f && IsTankAhead(Mathf.Min(StopGap, command.Left));
        Drive(wait ? 0f : _backs ? -command.Throttle : command.Throttle, command.Turn, delta);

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

    private void TurnTurret(float yaw, float pitch, float delta)
    {
        float most = Mathf.DegToRad(TurretTurnRateDegrees) * delta;
        AimYaw = Mathf.RotateToward(AimYaw, yaw, most);
        AimPitch = Mathf.MoveToward(AimPitch, pitch, most);
    }

    /// <summary>Looks no further than the next point of the route, so a tank beyond a turn does not count.</summary>
    private bool IsTankAhead(float distance)
    {
        Vector3 forward = (_backs ? GlobalBasis.Z : -GlobalBasis.Z) * distance;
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
