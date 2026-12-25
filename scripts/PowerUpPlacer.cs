using System;
using System.Collections.Generic;
using Godot;
using TankGame.Core;

namespace TankGame;

/// <summary>Puts one power-up of each kind on the map at random places.</summary>
public partial class PowerUpPlacer : Node
{
    [Export] public Godot.Collections.Array<PackedScene> PowerUpScenes { get; set; } = [];

    public void Place(MapBuilder builder, MapData map)
    {
        IReadOnlyList<(int Column, int Row)> cells =
            PowerUpPlacement.ChooseCells(map, PowerUpScenes.Count, new Random());
        for (int i = 0; i < cells.Count; i++)
        {
            var powerUp = PowerUpScenes[i].Instantiate<PowerUp>();
            powerUp.Position = builder.CellCenter(map, cells[i].Column, cells[i].Row);
            builder.AddChild(powerUp);
        }
    }
}
