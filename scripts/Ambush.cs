using System;
using System.Collections.Generic;
using System.Linq;
using TankGame.Core;
using Point = System.Numerics.Vector2;

namespace TankGame;

/// <summary>
/// Drives an enemy that hides: it waits at its hiding place, fights from the cover around it and goes back.
/// <see cref="AmbushMind"/> decides what to do, <see cref="AmbushPlaces"/> where.
/// </summary>
internal sealed class Ambush(EnemyTank tank, SiegeRoute route, float mostMeters, float wakeMeters)
{
    /// <summary>The middle of the tank stays this far within its limit, because it swings out a little in turns.</summary>
    private const float LimitRoom = 0.5f;

    /// <summary>How much farther than it is noticed the player must be to count as away.</summary>
    private const float AwaySlack = 2f;

    /// <summary>How far away it looks for a place, in cells driven. One that may go far looks farther, so that it can come around a hill.</summary>
    private const int LeastPlaceCells = 10;
    private const float PlaceCellsPerMeter = 0.65f;

    /// <summary>How long it waits when the way back is blocked, before it tries again.</summary>
    private const float RetrySeconds = 0.7f;

    /// <summary>After this many tries it hides where it is: sooner when that is near its hiding place, in meters.</summary>
    private const int MostTriesNear = 3;
    private const int MostTries = 8;
    private const float NearHome = 6f;

    private AmbushMind _mind = null!;
    private Random _random = null!;
    private (int Column, int Row) _home;
    private Point _homePlace;
    private int _move;
    private float _retry;
    private int _tries;
    private (int Column, int Row)? _lastFiringPlace;

    /// <summary>The part of the map that the tank may drive on. Its hiding place is where it stands when this is made.</summary>
    public PathGrid Paths { get; private set; } = null!;

    /// <summary>
    /// At this distance the tank already takes up a firing place, and waits there for the player to come into range.
    /// </summary>
    private float WaitRange => MathF.Max(tank.AttackRange, wakeMeters);

    public AmbushStep Step => _mind?.Step ?? AmbushStep.Hidden;

    /// <summary>Where the tank is driving to. Null when it stands.</summary>
    public Point? Destination { get; private set; }

    /// <summary>Where the turret points while the tank knows nothing about the player.</summary>
    public float WatchYaw { get; private set; }

    public bool HasBegun => _mind is not null;

    /// <summary>Makes the place where the tank is now its hiding place. Not sooner than the first tick, because it can be moved after it was added.</summary>
    public void Begin(PathGrid paths, AmbushValues values, Random random)
    {
        _mind = new AmbushMind(values, random);
        _random = random;
        _home = paths.CellAt(tank.MapPlace);
        _homePlace = paths.CenterOf(_home.Column, _home.Row);
        float cellSize = CellSizeOf(paths);
        Paths = new PathGrid(
            AmbushPlaces.Surroundings(route, cellSize, _home, mostMeters - LimitRoom), cellSize);
        Point toWatch = AmbushPlaces.WatchPoint(Paths.Map, cellSize, _home) - _homePlace;
        WatchYaw = MathF.Atan2(-toWatch.X, -toWatch.Y);
    }

    /// <summary>
    /// Whether the player has driven past and away. The tank then takes no more notice of it, although it might still see it.
    /// </summary>
    public bool IsGone(Point player) =>
        player.Y < _homePlace.Y
        && Point.Distance(player, _homePlace) > wakeMeters + AwaySlack
        && Point.Distance(player, tank.MapPlace) > wakeMeters + AwaySlack;

    public void CountShot() => _mind.CountShot();

    public void FeelHit() => _mind?.FeelHit();

    /// <summary>Before it has begun there is nothing to do, because the map it copies then has the tree felled.</summary>
    public void OpenTree(int column, int row) => Paths?.Open(column, row);

    /// <summary>Decides and drives for one tick.</summary>
    /// <param name="player">Where the player really is. Used only to notice it when it is near, and when it is gone.</param>
    /// <param name="sensesNear">Called when the tank notices where the player is without seeing it.</param>
    /// <param name="forgets">Called when the tank gives up on the player.</param>
    public void Act(bool isAlert, bool seesPlayer, Point player, Point lastKnown, float delta, Action sensesNear, Action forgets)
    {
        float distance = Point.Distance(player, tank.MapPlace);
        AmbushStep before = Step;
        var senses = new AmbushSenses(
            isAlert, seesPlayer, distance <= WaitRange,
            distance <= wakeMeters + (_mind.IsFighting ? AwaySlack : 0f), IsGone(player));
        if (_mind.Update(senses, delta))
        {
            sensesNear();
            lastKnown = player;
        }

        if (Step == AmbushStep.Returning && before != AmbushStep.Returning)
        {
            forgets();
        }

        if (_mind.Moves != _move)
        {
            _move = _mind.Moves;
            Destination = null;
            tank.DropRoute();
            _retry = 0f;
            _tries = 0;
        }

        switch (Step)
        {
            case AmbushStep.GoingToFire or AmbushStep.GoingToCover:
                GoToPlace(lastKnown, delta);
                break;
            case AmbushStep.Returning:
                Return(delta);
                break;
            default:
                Destination = null;
                tank.Stand(delta);
                break;
        }
    }

    private void GoToPlace(Point lastKnown, float delta)
    {
        if (Destination is null)
        {
            if (ChoosePlace(lastKnown) is not { } cell)
            {
                _mind.GiveUpPlace();
                tank.Stand(delta);
                return;
            }

            Destination = Paths.CenterOf(cell.Column, cell.Row);
            if (Step == AmbushStep.GoingToFire)
            {
                _lastFiringPlace = cell;
            }
        }

        // The route is lost when the tank learns something new. The place is still good enough.
        if (!tank.HasRoute && !tank.PlanRoute(Paths.CellAt(Destination.Value)))
        {
            _mind.GiveUpPlace();
            tank.Stand(delta);
            return;
        }

        switch (tank.Follow(delta))
        {
            case EnemyTank.Progress.Arrived:
                _mind.Arrive();
                break;
            case EnemyTank.Progress.Blocked:
                _mind.GiveUpPlace();
                break;
        }
    }

    private (int Column, int Row)? ChoosePlace(Point lastKnown)
    {
        List<Circle> others = tank.RoomOfOthers();
        HashSet<(int Column, int Row)> occupied = Paths.CellsWithin(others);
        List<(int Column, int Row)> reachable =
            SearchRules.ReachableFrom(Paths.Map, tank.StartCell(others), occupied,
            Math.Max(LeastPlaceCells, (int)(mostMeters * PlaceCellsPerMeter)));
        reachable.RemoveAll(cell => occupied.Contains(cell) || !Paths.Map.IsPassable(cell.Column, cell.Row));
        return Step == AmbushStep.GoingToFire
            ? FiringPlace(tank.AttackRange) ?? FiringPlace(WaitRange)
            : AmbushPlaces.ChooseCover(route.Map, CellSizeOf(Paths), tank.SightGround, reachable, lastKnown, _random);

        (int Column, int Row)? FiringPlace(float range) => AmbushPlaces.ChooseFiringPlace(
            route.Map, CellSizeOf(Paths), tank.SightGround, place => tank.ShotPassesHills(place, lastKnown), reachable, lastKnown, range, tank.FiringLineRoom,
            tank.OthersInLine(), _lastFiringPlace, _random);
    }

    /// <summary>Goes to the hiding place, or as near as others allow, and stays there if it does not become free soon.</summary>
    private void Return(float delta)
    {
        _retry -= delta;
        if (!tank.HasRoute)
        {
            if (_retry > 0f)
            {
                tank.Stand(delta);
                return;
            }

            (int Column, int Row) own = Paths.CellAt(tank.MapPlace);
            List<Circle> others = tank.RoomOfOthers();
            (int Column, int Row) nearest = SearchRules.NearestReachable(
                Paths.Map, tank.StartCell(others, _home), _home, Paths.CellsWithin(others));
            if ((nearest == own && own != _home) || !tank.PlanRoute(nearest))
            {
                WaitToTryAgain();
                tank.Stand(delta);
                return;
            }

            Destination = Paths.CenterOf(nearest.Column, nearest.Row);
        }

        switch (tank.Follow(delta))
        {
            case EnemyTank.Progress.Arrived when Paths.CellAt(tank.MapPlace) == _home:
                _mind.Arrive();
                break;
            case EnemyTank.Progress.Arrived or EnemyTank.Progress.Blocked:
                WaitToTryAgain();
                break;
        }
    }

    private void WaitToTryAgain()
    {
        _retry = RetrySeconds * (1f + _random.NextSingle());
        Destination = null;
        if (++_tries >= (Point.Distance(tank.MapPlace, _homePlace) <= NearHome ? MostTriesNear : MostTries))
        {
            // Another enemy may be on its place or in the only way, and waiting for the same reason.
            _mind.Arrive();
        }
    }

    private static float CellSizeOf(PathGrid paths) => paths.CenterOf(1, 0).X - paths.CenterOf(0, 0).X;
}
