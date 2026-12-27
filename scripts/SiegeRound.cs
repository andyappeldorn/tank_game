using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using TankGame.Core;

namespace TankGame;

/// <summary>
/// Plays one attempt of a siege: the enemies of each section, the checkpoints, the red strips and the goal. It does
/// nothing in the other modes.
/// </summary>
public partial class SiegeRound : Node
{
    /// <summary>Emitted once, when the player reaches the goal.</summary>
    [Signal] public delegate void GoalReachedEventHandler();

    [Export(PropertyHint.File, "*.txt")] public string RoutePath { get; set; } = "res://maps/siege/route.txt";

    /// <summary>
    /// Makes an enemy with this scene, position, rotation and seed, and adds it to the round. The last one prepares
    /// it before it is added.
    /// </summary>
    public Func<PackedScene, Vector3, Vector3, int, Action<EnemyTank>, EnemyTank> PlaceEnemy { get; set; } = null!;

    /// <summary>Takes an enemy out of the round and frees it.</summary>
    public Action<EnemyTank> RemoveEnemy { get; set; } = null!;

    /// <summary>The run that this attempt belongs to. It stays here after it has ended.</summary>
    public SiegeRun Run { get; private set; } = null!;

    public SiegeRoute Route { get; private set; } = null!;

    private MapBuilder _builder = null!;
    private Hud _hud = null!;
    private IReadOnlyList<Tank> _tanks = [];
    private PlayerTank _player = null!;
    private IReadOnlyList<PackedScene> _types = [];
    private Random _random = null!;
    private BorderWarning _warning = null!;

    /// <summary>The enemies of this attempt, with the section that each belongs to.</summary>
    private readonly List<(EnemyTank Tank, int Section)> _enemies = [];

    /// <summary>The first section that has not got its enemies yet.</summary>
    private int _nextSection;

    public override void _Ready() => SetPhysicsProcess(false);

    /// <summary>Goes on with the run being played, or starts a new one.</summary>
    public void JoinRun() => Run = BattleChoice.Siege ??= new SiegeRun(AdminPanel.Settings.Siege);

    /// <summary>Reads the route. In the map returned, the player starts where the run goes on.</summary>
    public MapData ReadRoute(string text)
    {
        Route = SiegeRoute.Parse(text);
        (int column, int row) = Route.StartOf(Run.Section);
        return Route.Map with { PlayerColumn = column, PlayerRow = row };
    }

    /// <summary>Places the enemies near the start and plays the attempt from here on. The player must be in place.</summary>
    /// <param name="tanks">The player, and then the enemies that this places. Shared, so it changes with the round.</param>
    public void Begin(
        MapBuilder builder, Hud hud, IReadOnlyList<Tank> tanks, IReadOnlyList<PackedScene> types, Random random)
    {
        _builder = builder;
        _hud = hud;
        _tanks = tanks;
        _player = tanks.OfType<PlayerTank>().First();
        _types = types;
        _random = random;
        _warning = new BorderWarning(Run.Values.WarningSeconds, Run.Values.HarmSeconds);
        builder.TreeFelled += (column, row) =>
        {
            foreach ((EnemyTank enemy, _) in _enemies)
            {
                enemy.OpenTree(column, row);
            }
        };
        SiegeScenery.Build(builder, Route);
        for (int checkpoint = 0; checkpoint < Run.Section; checkpoint++)
        {
            SiegeScenery.MarkReached(builder, checkpoint);
        }

        _nextSection = Run.Section;
        PlaceEnemies();
        SetPhysicsProcess(true);
    }

    /// <summary>Makes both kinds of items stay ahead of the player. Call before they begin.</summary>
    public void KeepAhead(PickupSpawner pickups, PowerUpSpawner powerUps)
    {
        foreach (ItemSpawner spawner in (ItemSpawner[])[pickups, powerUps])
        {
            spawner.Ahead = new AheadPlaces(
                Route, _builder.CellSize, Run.Values.AheadMeters, spawner.TankRoom, spawner.LeastDistance);
        }

        powerUps.FixedCount = Run.Values.PowerUpsAhead;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (Run.State == RoundState.Playing)
        {
            Run.Advance(delta);
            (int column, int row) = CellOf(_player);
            ReachSection(Route.SectionAt(row));
            if (row <= Route.GoalRow)
            {
                Run.ReachGoal();
                EmitSignal(SignalName.GoalReached);
            }
            else if (_warning.Update(Route.IsStrip(column, row), delta))
            {
                _player.LoseHitPoints(1);
            }
        }

        // The result is final, so nothing threatens the player any more.
        bool isPlaying = Run.State == RoundState.Playing;
        _hud.ShowBorderWarning(isPlaying ? _warning.SecondsLeft : null, isPlaying && _warning.IsHarming);
        ShowRun();
    }

    public void ShowRun() => _hud.ShowSiege(
        Run, Route.MetersToGoal(_builder.ToLocal(_player.GlobalPosition).Z, _builder.CellSize));

    /// <summary>Notes when test settings are in use. The map and the number of enemies are for the other modes.</summary>
    public void NoteSettings(GameSettings settings) =>
        Run.WasTested |= !(settings with { MapPath = null, Enemies = null }).IsNormal;

    /// <summary>Shows how the attempt ended, and ends the run unless the player has another life.</summary>
    public void ShowResult(string tankName)
    {
        int? place = Run.CanGoOn ? null : EndRun(tankName);
        _hud.ShowSiegeResult(Run, Route.Sections, ScoreStore.SiegeScores, place);
    }

    /// <summary>Goes back to the last checkpoint, for the next time the game is loaded. Returns false when the run is over.</summary>
    public bool TryGoOn()
    {
        if (!Run.CanGoOn)
        {
            return false;
        }

        Run.GoOn();
        return true;
    }

    /// <summary>
    /// Ends the run and records its score. Returns its place in the top five, counted from zero, or null when it is
    /// not on it. Does nothing when the run has already ended.
    /// </summary>
    public int? EndRun(string tankName)
    {
        if (BattleChoice.Siege is null)
        {
            return null;
        }

        BattleChoice.Siege = null;
        return ScoreStore.Record(Run, Route.Sections, tankName);
    }

    private void ReachSection(int section)
    {
        int before = Run.Section;
        if (!Run.Reach(section))
        {
            return;
        }

        for (int checkpoint = before; checkpoint < section; checkpoint++)
        {
            SiegeScenery.MarkReached(_builder, checkpoint);
        }

        _hud.ShowCheckpoint();
        RemoveEnemiesBehind();
        PlaceEnemies();
    }

    /// <summary>Fills this section and the next one, unless they already are. The next one is far enough away that nobody sees it.</summary>
    private void PlaceEnemies()
    {
        for (int last = Math.Min(Run.Section + 1, Route.Sections - 1); _nextSection <= last; _nextSection++)
        {
            IEnumerable<(int Column, int Row)> free = Route.HidingPlacesIn(_nextSection).Where(IsFree);
            foreach ((int column, int row) in SiegeStarts.Choose(free, Run.Values.EnemiesPerSection, _random))
            {
                // From behind a hill the shorter way does not reach a place to fire from.
                bool follows = _random.Next(100) < Run.Values.FollowPercent || Route.Map.IsHill(column, row + 1);
                EnemyTank enemy = PlaceEnemy(
                    _types[_random.Next(_types.Count)],
                    _builder.CellCenter(Route.Map, column, row),
                    new Vector3(0f, Mathf.Pi, 0f), // down the route, where the player comes from
                    _random.Next(),
                    tank => tank.HideAndWait(
                        Route, follows ? Run.Values.FollowMeters : Run.Values.StayMeters, Run.Values.WakeMeters));
                enemy.ResetPhysicsInterpolation();
                _enemies.Add((enemy, _nextSection));
            }
        }
    }

    /// <summary>Removes the enemies of the sections before the last one, but not those that have followed the player out of there.</summary>
    private void RemoveEnemiesBehind()
    {
        foreach ((EnemyTank Tank, int Section) enemy in _enemies.ToArray())
        {
            if (enemy.Section < Run.Section - 1
                && (enemy.Tank.IsDestroyed || Route.SectionAt(CellOf(enemy.Tank).Row) < Run.Section - 1))
            {
                _enemies.Remove(enemy);
                RemoveEnemy(enemy.Tank);
            }
        }
    }

    /// <summary>Whether no tank is in the way of a new one there.</summary>
    private bool IsFree((int Column, int Row) cell)
    {
        Vector3 place = _builder.ToGlobal(_builder.CellCenter(Route.Map, cell.Column, cell.Row));
        return _tanks.All(tank => tank.IsDestroyed
            || tank.GlobalPosition.DistanceTo(place) >= tank.Radius + _builder.CellSize / 2f);
    }

    private (int Column, int Row) CellOf(Tank tank) =>
        _builder.CellAt(Route.Map, _builder.ToLocal(tank.GlobalPosition));
}
