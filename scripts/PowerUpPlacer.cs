using System;
using System.Collections.Generic;
using Godot;
using TankGame.Core;

namespace TankGame;

/// <summary>Puts one power-up of each kind on the map at random places.</summary>
public partial class PowerUpPlacer : Node
{
    [Export] public Godot.Collections.Array<PackedScene> PowerUpScenes { get; set; } = [];

    /// <summary>Call after the pickups are placed. Both kinds of item keep off each other's cells.</summary>
    public void Place(MapBuilder builder, MapData map, PickupSpawner pickups)
    {
        IReadOnlyList<(int Column, int Row)> cells =
            PowerUpPlacement.ChooseCells(map, PowerUpScenes.Count, pickups.Cells, new Random());
        for (int i = 0; i < cells.Count; i++)
        {
            (int Column, int Row) cell = cells[i];
            var powerUp = PowerUpScenes[i].Instantiate<PowerUp>();
            powerUp.Position = builder.CellCenter(map, cell.Column, cell.Row);
            powerUp.Collected += _ => pickups.OtherItems.Remove(cell);
            pickups.OtherItems.Add(cell);
            builder.AddChild(powerUp);
        }
    }
}
