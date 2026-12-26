using System;
using Godot;
using TankGame.Core;

namespace TankGame;

/// <summary>Keeps ammunition pickups on the map.</summary>
public partial class PickupSpawner : ItemSpawner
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

    protected override PickupSchedule CreateSchedule(MapData map) => new(
        PickupScenes.Count == 0 ? 0 : PickupSchedule.CountFor(map.Width * map.Height, NormalMapCells, Count, MostCount),
        () => AdminPanel.Settings.PickupReturnSeconds ?? ReturnSeconds);

    protected override Node3D CreateItem(int number, Action taken)
    {
        var pickup = PickupScenes[number % PickupScenes.Count].Instantiate<Pickup>();
        pickup.Taken += () => taken();
        return pickup;
    }
}
