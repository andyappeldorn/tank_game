using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using TankGame.Core;
using Point = System.Numerics.Vector2;

namespace TankGame;

/// <summary>
/// Keeps items on the map: places them at random when the round starts, and again a while after they are taken.
/// Derived spawners decide which items, how many and how long.
/// </summary>
public abstract partial class ItemSpawner : Node
{
    /// <summary>
    /// How far a new item is from the player, the other items and the place where the last one was taken,
    /// in meters. On a map too small for that, it appears as far away as it can.
    /// </summary>
    [Export] public float LeastDistance { get; set; } = 8f;

    /// <summary>
    /// How far a new item is from the middle of any tank, in meters. This holds on every map.
    /// Less than a tank's radius plus an item's would place it on top of a tank.
    /// </summary>
    [Export] public float TankRoom { get; set; } = 1.8f;

    /// <summary>Repeats the same random choices every time. Zero chooses at random.</summary>
    [Export] public int Seed { get; set; }

    /// <summary>The spawner of the other items on the map. The two never use the same cell.</summary>
    public ItemSpawner? Other { get; set; }

    /// <summary>Keeps the items ahead of the player on the route of a siege. Null puts them anywhere on the map. Set it before the round begins.</summary>
    public AheadPlaces? Ahead { get; set; }

    /// <summary>The cells that have an item now.</summary>
    public IReadOnlyCollection<(int Column, int Row)> Cells => _onMap.Values;

    /// <summary>Set when the round's items are started.</summary>
    protected Random Random { get; private set; } = null!;

    private MapBuilder _builder = null!;
    private MapData _map = null!;
    private PlayerTank _player = null!;
    private PickupPlaces _places = null!;
    private PickupSchedule _schedule = null!;

    /// <summary>The cells of the items on the map, by their number in the schedule.</summary>
    private readonly Dictionary<int, (int Column, int Row)> _onMap = [];

    /// <summary>The items on the map, by number.</summary>
    private readonly Dictionary<int, Node3D> _items = [];

    /// <summary>Where each item was last taken, by number.</summary>
    private readonly Dictionary<int, (int Column, int Row)> _takenAt = [];
    private int _lastTaken;

    public override void _Ready() => SetPhysicsProcess(false);

    /// <summary>Starts the round's items. The player and the enemies, which are children of the builder, must be in place.</summary>
    public void Begin(MapBuilder builder, MapData map, PlayerTank player)
    {
        _builder = builder;
        _map = map;
        _player = player;
        _places = new PickupPlaces(map, builder.CellSize, TankRoom, LeastDistance);
        _schedule = CreateSchedule(map);
        Random = Seed == 0 ? new Random() : new Random(Seed);
        PlaceDue();
        SetPhysicsProcess(true);
    }

    public override void _PhysicsProcess(double delta)
    {
        _schedule.Advance(delta);
        RemoveOutOfPlace();
        PlaceDue();
    }

    /// <summary>Says how many items there are and when they come back. Called when the round starts.</summary>
    protected abstract PickupSchedule CreateSchedule(MapData map);

    /// <summary>Makes the item with this number, which must call <paramref name="taken"/> once, when a tank takes it.</summary>
    protected abstract Node3D CreateItem(int number, Action taken);

    /// <summary>Called when an item goes away without being taken.</summary>
    protected virtual void OnRemoved(int number)
    {
    }

    /// <summary>Takes items away that the player has left behind. They come back ahead at once.</summary>
    private void RemoveOutOfPlace()
    {
        if (Ahead is null)
        {
            return;
        }

        Point player = MapPositionOf(_player);
        foreach (int number in _onMap.Keys.Where(number => Ahead.IsOutOfPlace(_onMap[number], player)).ToArray())
        {
            // Out of the tree at once, so that no tank can still take it.
            _builder.RemoveChild(_items[number]);
            _items[number].QueueFree();
            _items.Remove(number);
            _onMap.Remove(number);
            _schedule.Removed(number);
            OnRemoved(number);
        }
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
        if (Ahead is not null)
        {
            return Ahead.Choose(MapPositionOf(_player), Enemies(), [.. Cells, .. Other?.Cells ?? []], Random);
        }

        IEnumerable<(int Column, int Row)> avoided = _takenAt
            .Where(taken => taken.Key == number || taken.Key == _lastTaken)
            .Select(taken => taken.Value);
        return _places.Choose(MapPositionOf(_player), [.. Enemies()], [.. Cells, .. Other?.Cells ?? []], avoided, Random);
    }

    /// <summary>Goes through all walls of the map, but not before the first one is asked for.</summary>
    private IEnumerable<Point> Enemies()
    {
        foreach (EnemyTank enemy in _builder.GetChildren().OfType<EnemyTank>())
        {
            if (!enemy.IsDestroyed)
            {
                yield return MapPositionOf(enemy);
            }
        }
    }

    private void Place(int number, (int Column, int Row) cell)
    {
        Node3D item = CreateItem(number, () =>
        {
            _onMap.Remove(number);
            _items.Remove(number);
            _takenAt[number] = cell;
            _lastTaken = number;
            _schedule.Taken(number);
        });
        item.Position = _builder.CellCenter(_map, cell.Column, cell.Row);
        _builder.AddChild(item);
        _onMap[number] = cell;
        _items[number] = item;
        _schedule.Placed(number);
    }

    private Point MapPositionOf(Tank tank)
    {
        Vector3 position = _builder.ToLocal(tank.GlobalPosition);
        return new Point(position.X, position.Z);
    }
}
