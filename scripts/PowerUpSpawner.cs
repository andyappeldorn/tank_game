using System;
using System.Collections.Generic;
using Godot;
using TankGame.Core;

namespace TankGame;

/// <summary>Keeps power-ups on the map, each of a random kind. The admin panel sets how many and how soon they come back.</summary>
public partial class PowerUpSpawner : ItemSpawner
{
    /// <summary>One scene for each kind, in any order.</summary>
    [Export] public Godot.Collections.Array<PackedScene> PowerUpScenes { get; set; } = [];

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
        PowerUpScenes.Count == 0 ? 0 : AdminPanel.Settings.PowerUps.OnMap,
        () => AdminPanel.Settings.PowerUps.ReturnSeconds);

    protected override Node3D CreateItem(int number, Action taken)
    {
        int kind = PowerUpChoice.Choose(PowerUpScenes.Count, _kinds.Values, Random);
        _kinds[number] = kind;
        var powerUp = PowerUpScenes[kind].Instantiate<PowerUp>();
        powerUp.Collected += _ =>
        {
            _kinds.Remove(number);
            taken();
        };
        return powerUp;
    }
}
