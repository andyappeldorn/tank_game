using Godot;
using TankGame.Core;

namespace TankGame;

/// <summary>Builds the ground, walls, rocks, trees and fences for a map, centered on this node.</summary>
public partial class MapBuilder : Node3D
{
    /// <summary>Emitted once for each tree, when it stops blocking.</summary>
    [Signal] public delegate void TreeFelledEventHandler(int column, int row);

    private const uint WallLayer = 1;

    [Export] public float CellSize { get; set; } = 2f;
    [Export] public float WallHeight { get; set; } = 1.5f;
    [Export] public Color GroundColor { get; set; } = new(0.42f, 0.5f, 0.32f);

    /// <summary>Shared by all walls.</summary>
    [Export] public Material WallMaterial { get; set; } = null!;

    [Export] public PackedScene RockScene { get; set; } = null!;
    [Export] public PackedScene TreeScene { get; set; } = null!;

    /// <summary>A piece as long as a cell, along the row.</summary>
    [Export] public PackedScene FenceScene { get; set; } = null!;

    public void Build(MapData map)
    {
        AddChild(new MeshInstance3D
        {
            Name = "Ground",
            Mesh = new PlaneMesh { Size = new Vector2(map.Width, map.Height) * CellSize },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = GroundColor },
        });

        var size = new Vector3(CellSize, WallHeight, CellSize);
        var mesh = new BoxMesh { Size = size };
        var shape = new BoxShape3D { Size = size };

        for (int row = 0; row < map.Height; row++)
        {
            for (int column = 0; column < map.Width; column++)
            {
                if (map.Cells[column, row] != Cell.Wall)
                {
                    continue;
                }

                var wall = new StaticBody3D
                {
                    Position = CellCenter(map, column, row) + Vector3.Up * (WallHeight / 2f),
                    CollisionLayer = WallLayer,
                    CollisionMask = 0,
                };
                wall.AddChild(new MeshInstance3D { Mesh = mesh, MaterialOverride = WallMaterial });
                wall.AddChild(new CollisionShape3D { Shape = shape });
                AddChild(wall);
            }
        }

        BuildObjects(map);
    }

    private void BuildObjects(MapData map)
    {
        for (int row = 0; row < map.Height; row++)
        {
            for (int column = 0; column < map.Width; column++)
            {
                Vector3 center = CellCenter(map, column, row);
                switch (map.Cells[column, row])
                {
                    case Cell.Rock:
                        AddObject<Node3D>(RockScene, center);
                        break;
                    case Cell.Tree:
                        (int treeColumn, int treeRow) = (column, row); // the loop goes on, the signal comes later
                        AddObject<Tree>(TreeScene, center).Felled += () => EmitSignal(SignalName.TreeFelled, treeColumn, treeRow);
                        break;
                    case Cell.Fence:
                        if (map.FenceRunsAlongRow(column, row))
                        {
                            AddObject<Node3D>(FenceScene, center);
                        }

                        if (map.FenceRunsAlongColumn(column, row))
                        {
                            AddObject<Node3D>(FenceScene, center, Mathf.Pi / 2f);
                        }

                        break;
                }
            }
        }
    }

    private T AddObject<T>(PackedScene scene, Vector3 position, float yaw = 0f)
        where T : Node3D
    {
        var placed = scene.Instantiate<T>();
        placed.Position = position;
        placed.Rotation = new Vector3(0f, yaw, 0f);
        AddChild(placed);
        return placed;
    }

    /// <summary>Center of a cell at ground level, in this node's space.</summary>
    public Vector3 CellCenter(MapData map, int column, int row)
    {
        (float x, float z) = map.CenterOf(column, row, CellSize);
        return new Vector3(x, 0f, z);
    }

    /// <summary>
    /// The cell containing a position in this node's space, ignoring height. Positions outside the map
    /// are not clamped: they give a cell for which <see cref="MapData.IsPassable"/> is false.
    /// </summary>
    public (int Column, int Row) CellAt(MapData map, Vector3 position) =>
        map.CellAt(position.X, position.Z, CellSize);
}
