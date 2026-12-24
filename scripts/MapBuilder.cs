using Godot;
using TankGame.Core;

namespace TankGame;

/// <summary>Builds the ground and walls for a map, centered on this node.</summary>
public partial class MapBuilder : Node3D
{
    private const uint WallLayer = 1;

    [Export] public float CellSize { get; set; } = 2f;
    [Export] public float WallHeight { get; set; } = 1.5f;
    [Export] public Color GroundColor { get; set; } = new(0.42f, 0.5f, 0.32f);

    /// <summary>Shared by all walls.</summary>
    [Export] public Material WallMaterial { get; set; } = null!;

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
