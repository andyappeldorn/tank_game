using System;
using System.Collections.Generic;
using Godot;
using TankGame.Core;

namespace TankGame;

/// <summary>
/// Keeps power-ups on the map, each of a random kind. Larger maps have more. The admin panel can set how many and how
/// soon they come back.
/// </summary>
public partial class PowerUpSpawner : ItemSpawner
{
    /// <summary>One scene for each kind, in any order.</summary>
    [Export] public Godot.Collections.Array<PackedScene> PowerUpScenes { get; set; } = [];

    /// <summary>The one of <see cref="PowerUpScenes"/> that <see cref="AlwaysHasRepair"/> keeps on the map.</summary>
    [Export] public PackedScene RepairScene { get; set; } = null!;

    /// <summary>Keeps one repair on the map besides the random power-ups, also when those are off. Set it before the round begins.</summary>
    public bool AlwaysHasRepair { get; set; }

    /// <summary>How many random power-ups there are, whatever the admin panel says. Null leaves it to the panel. Set it before the round begins.</summary>
    public int? FixedCount { get; set; }

    /// <summary>Which scene each power-up on the map was made from, by number.</summary>
    private readonly Dictionary<int, int> _kinds = [];

    /// <summary>Call after the pickups have begun. From then on, both keep off each other's cells.</summary>
    public void Begin(MapBuilder builder, MapData map, PlayerTank player, PickupSpawner pickups)
    {
        Other = pickups;
        pickups.Other = this;
        Begin(builder, map, player);
    }

    protected override PickupSchedule CreateSchedule(MapData map) => new(
        PowerUpScenes.Count == 0 ? 0 : (FixedCount ?? RandomCount(map)) + (AlwaysHasRepair ? 1 : 0),
        () => AdminPanel.Settings.PowerUps.ReturnSeconds);

    /// <summary>The random ones on the map, which come after the repair.</summary>
    private static int RandomCount(MapData map)
    {
        GameSettings settings = AdminPanel.Settings;
        return settings.PowerUpsOn ? settings.PowerUps.OnMap ?? PowerUpValues.NormalOnMap(map.Width * map.Height) : 0;
    }

    protected override Node3D CreateItem(int number, Action taken)
    {
        int kind = AlwaysHasRepair && number == 0
            ? PowerUpScenes.IndexOf(RepairScene)
            : PowerUpChoice.Choose(PowerUpScenes.Count, _kinds.Values, Random);
        _kinds[number] = kind;
        var powerUp = PowerUpScenes[kind].Instantiate<PowerUp>();
        powerUp.Collected += _ =>
        {
            _kinds.Remove(number);
            taken();
        };
        return powerUp;
    }

    protected override void OnRemoved(int number) => _kinds.Remove(number);
}
