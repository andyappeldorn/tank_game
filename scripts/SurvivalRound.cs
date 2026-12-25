using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using TankGame.Core;
using Point = System.Numerics.Vector2;

namespace TankGame;

/// <summary>
/// Plays one map of a survival run: keeps the number of enemies on it, a while after each is destroyed, and ends
/// the run. It does nothing in elimination.
/// </summary>
public partial class SurvivalRound : Node
{
    /// <summary>How long after an enemy is destroyed the next one appears.</summary>
    [Export] public float ReplaceSeconds { get; set; } = 2f;

    /// <summary>How far from the player a new enemy appears, in meters. On a map too small for that, as far as it can.</summary>
    [Export] public float LeastDistance { get; set; } = 12f;

    /// <summary>Makes an enemy with this scene, position, rotation and seed, and adds it to the round.</summary>
    public Func<PackedScene, Vector3, Vector3, int, EnemyTank> PlaceEnemy { get; set; } = null!;

    /// <summary>Takes a destroyed enemy out of the round and frees it.</summary>
    public Action<EnemyTank> RemoveEnemy { get; set; } = null!;

    /// <summary>The run that this map belongs to. It stays here after it has ended.</summary>
    public SurvivalRun Run { get; private set; } = null!;

    /// <summary>How many enemies this map has. The test settings win over the level.</summary>
    public int EnemiesAtOnce => AdminPanel.Settings.Enemies ?? Run.EnemiesAtOnce;

    private MapBuilder _builder = null!;
    private MapData _map = null!;
    private IReadOnlyList<Tank> _tanks = [];
    private IReadOnlyList<PackedScene> _types = [];
    private Random _random = null!;

    /// <summary>When each enemy is due, by the number that its replacements keep.</summary>
    private PickupSchedule _schedule = null!;

    /// <summary>The enemies by number. Destroyed ones stay until they are replaced.</summary>
    private EnemyTank?[] _enemies = [];

    public override void _Ready() => SetPhysicsProcess(false);

    /// <summary>Goes on with the run being played, or starts a new one.</summary>
    public void JoinRun() => Run = BattleChoice.Run ??= new SurvivalRun(
        AdminPanel.Settings.Survival, AdminPanel.Settings.MapPath ?? MapOrder.First);

    /// <summary>
    /// Keeps the number of enemies from here on, and adds at once those that the map has no start for.
    /// </summary>
    /// <param name="tanks">The player and the enemies at their starts. Shared, so it changes with the round.</param>
    public void Begin(
        MapBuilder builder, MapData map, IReadOnlyList<Tank> tanks, IReadOnlyList<PackedScene> types, Random random)
    {
        _builder = builder;
        _map = map;
        _tanks = tanks;
        _types = types;
        _random = random;
        _enemies = new EnemyTank?[EnemiesAtOnce];
        _schedule = new PickupSchedule(_enemies.Length, ReplaceSeconds);
        foreach ((int number, EnemyTank enemy) in tanks.OfType<EnemyTank>().Index())
        {
            Follow(number, enemy);
        }

        PlaceDue();
        SetPhysicsProcess(true);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (Run.State != RoundState.Playing)
        {
            return;
        }

        _schedule.Advance(delta);
        PlaceDue();
    }

    /// <summary>
    /// Ends the run and records its score. Returns its place in the top five, counted from zero, or null when it is
    /// not on it. Does nothing when the run has already ended.
    /// </summary>
    public int? EndRun(string tankName)
    {
        if (BattleChoice.Run is null)
        {
            return null;
        }

        BattleChoice.Run = null;
        return ScoreStore.Record(Run, tankName);
    }

    private void PlaceDue()
    {
        foreach (int number in _schedule.Due())
        {
            if (_enemies[number] is { } destroyed)
            {
                _enemies[number] = null;
                RemoveEnemy(destroyed);
            }

            if (ChooseCell() is not { } cell)
            {
                // No room now. All of them stay due, so this is tried again on the next tick.
                return;
            }

            (int column, int row) = SpawnRules.OpenDirection(_map, cell);
            EnemyTank enemy = PlaceEnemy(
                _types[_random.Next(_types.Count)],
                _builder.CellCenter(_map, cell.Column, cell.Row),
                new Vector3(0f, Mathf.Atan2(-column, -row), 0f),
                _random.Next());
            enemy.ResetPhysicsInterpolation();
            Follow(number, enemy);
        }
    }

    private void Follow(int number, EnemyTank enemy)
    {
        _enemies[number] = enemy;
        _schedule.Placed(number);
        enemy.Destroyed += () => _schedule.Taken(number);
    }

    private (int Column, int Row)? ChooseCell()
    {
        // Every type fits in a passage of one cell, so half a cell is room enough for each.
        Circle[] room =
        [
            .. _tanks.Where(tank => !tank.IsDestroyed)
                .Select(tank => new Circle(MapPositionOf(tank), tank.Radius + _builder.CellSize / 2f)),
        ];
        Point player = MapPositionOf(_tanks.OfType<PlayerTank>().First());
        return SpawnRules.ChoosePlace(_map, _builder.CellSize, player, LeastDistance, room, _random);
    }

    private Point MapPositionOf(Tank tank)
    {
        Vector3 position = _builder.ToLocal(tank.GlobalPosition);
        return new Point(position.X, position.Z);
    }
}
