using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using TankGame.Core;
using Point = System.Numerics.Vector2;

namespace TankGame;

/// <summary>Keeps pickups on the map: places them at random when the round starts, and again a while after they are taken.</summary>
public partial class PickupSpawner : Node
{
    /// <summary>The kinds of pickup, dealt out in this order. A pickup that is taken comes back as the same kind.</summary>
    [Export] public Godot.Collections.Array<PackedScene> PickupScenes { get; set; } = [];

    /// <summary>
    /// How many pickups are on a normal map at once. Larger maps have more. With fewer than there are kinds, the
    /// last kinds never appear.
    /// </summary>
    [Export(PropertyHint.Range, "0,20")] public int Count { get; set; } = 3;

    /// <summary>The most pickups that a large map has at once.</summary>
    [Export(PropertyHint.Range, "0,20")] public int MostCount { get; set; } = 12;

    /// <summary>The size of the largest normal map, in cells. Above it the number of pickups grows with the size.</summary>
    [Export] public int NormalMapCells { get; set; } = 768;

    /// <summary>How long after a pickup is taken the next one appears.</summary>
    [Export] public float ReturnSeconds { get; set; } = 15f;

    /// <summary>
    /// How far a new pickup is from the player, the other pickups and the place where the last one was taken,
    /// in meters. On a map too small for that, it appears as far away as it can.
    /// </summary>
    [Export] public float LeastDistance { get; set; } = 8f;

    /// <summary>
    /// How far a new pickup is from the middle of any tank, in meters. This holds on every map.
    /// Less than a tank's radius plus a pickup's would place it on top of a tank.
    /// </summary>
    [Export] public float TankRoom { get; set; } = 1.8f;

    /// <summary>Repeats the same choice of places every time. Zero chooses at random.</summary>
    [Export] public int Seed { get; set; }

    /// <summary>Cells with items that are not pickups, such as power-ups. No pickup appears there.</summary>
    public HashSet<(int Column, int Row)> OtherItems { get; } = [];

    /// <summary>The cells that have a pickup now.</summary>
    public IReadOnlyCollection<(int Column, int Row)> Cells => _onMap.Values;

    private MapBuilder _builder = null!;
    private MapData _map = null!;
    private PlayerTank _player = null!;
    private PickupPlaces _places = null!;
    private PickupSchedule _schedule = null!;
    private Random _random = null!;

    /// <summary>The cells of the pickups on the map, by their number in the schedule.</summary>
    private readonly Dictionary<int, (int Column, int Row)> _onMap = [];

    /// <summary>Where each pickup was last taken, by number.</summary>
    private readonly Dictionary<int, (int Column, int Row)> _takenAt = [];
    private int _lastTaken;

    public override void _Ready() => SetPhysicsProcess(false);

    /// <summary>Starts the round's pickups. The player and the enemies, which are children of the builder, must be in place.</summary>
    public void Begin(MapBuilder builder, MapData map, PlayerTank player)
    {
        _builder = builder;
        _map = map;
        _player = player;
        _places = new PickupPlaces(map, builder.CellSize, TankRoom, LeastDistance);
        int count = PickupSchedule.CountFor(map.Width * map.Height, NormalMapCells, Count, MostCount);
        _schedule = new PickupSchedule(PickupScenes.Count == 0 ? 0 : count, ReturnSeconds);
        _random = Seed == 0 ? new Random() : new Random(Seed);
        PlaceDue();
        SetPhysicsProcess(true);
    }

    public override void _PhysicsProcess(double delta)
    {
        _schedule.Advance(delta);
        PlaceDue();
    }

    private void PlaceDue()
    {
        foreach (int number in _schedule.Due())
        {
            if (ChooseCell(number) is not { } cell)
            {
                // No room now. All of them stay due, so this is tried again on the next tick.
                return;
            }

            Place(number, cell);
        }
    }

    private (int Column, int Row)? ChooseCell(int number)
    {
        Point[] enemies =
        [
            .. _builder.GetChildren().OfType<EnemyTank>().Where(enemy => !enemy.IsDestroyed).Select(MapPositionOf),
        ];
        IEnumerable<(int Column, int Row)> avoided = _takenAt
            .Where(taken => taken.Key == number || taken.Key == _lastTaken)
            .Select(taken => taken.Value);
        return _places.Choose(MapPositionOf(_player), enemies, [.. _onMap.Values, .. OtherItems], avoided, _random);
    }

    private void Place(int number, (int Column, int Row) cell)
    {
        var pickup = PickupScenes[number % PickupScenes.Count].Instantiate<Pickup>();
        pickup.Position = _builder.CellCenter(_map, cell.Column, cell.Row);
        pickup.Taken += () =>
        {
            _onMap.Remove(number);
            _takenAt[number] = cell;
            _lastTaken = number;
            _schedule.Taken(number);
        };
        _builder.AddChild(pickup);
        _onMap[number] = cell;
        _schedule.Placed(number);
    }

    private Point MapPositionOf(Tank tank)
    {
        Vector3 position = _builder.ToLocal(tank.GlobalPosition);
        return new Point(position.X, position.Z);
    }
}
