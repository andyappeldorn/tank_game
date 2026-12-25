using System.Collections.Generic;
using Godot;
using TankGame.Core;

namespace TankGame;

/// <summary>Builds the ground, hills, walls, rocks, trees and fences for a map, centered on this node.</summary>
public partial class MapBuilder : Node3D
{
    /// <summary>Emitted once for each tree, when it stops blocking.</summary>
    [Signal] public delegate void TreeFelledEventHandler(int column, int row);

    private const uint WallLayer = 1;

    /// <summary>Only enemies collide with it. The rest of the game asks the <see cref="Terrain"/> for the height of a hill.</summary>
    private const uint HillEdgeLayer = 1 << 5;

    [Export] public float CellSize { get; set; } = 2f;
    [Export] public float WallHeight { get; set; } = 1.5f;
    [Export] public Color GroundColor { get; set; } = new(0.42f, 0.5f, 0.32f);

    /// <summary>Hills change from the color of the ground to this one, so that they can be seen from far away.</summary>
    [Export] public Color HillColor { get; set; } = new(0.66f, 0.58f, 0.38f);

    /// <summary>The height at which a hill has its full color, in meters.</summary>
    [Export] public float HillColorHeight { get; set; } = 1.8f;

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
        BuildHills(map);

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

    private void BuildHills(MapData map)
    {
        if (map.Hills.Count == 0)
        {
            return;
        }

        // The flat ground goes on below the hills, so there can be no gap at their edges.
        Terrain terrain = map.TerrainFor(CellSize);
        var material = new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true };
        foreach (Hill hill in map.Hills)
        {
            AddChild(new MeshInstance3D
            {
                Name = $"Hill{hill.Column}_{hill.Row}",
                Mesh = HillMesh(terrain, CellCenter(map, hill.Column, hill.Row), hill.Radius * CellSize),
                MaterialOverride = material,
            });
        }

        // Without these, another tank could push an enemy onto a hill, where it finds no route.
        var size = new Vector3(CellSize, WallHeight, CellSize);
        var shape = new BoxShape3D { Size = size };
        for (int row = 0; row < map.Height; row++)
        {
            for (int column = 0; column < map.Width; column++)
            {
                if (map.Cells[column, row] == Cell.Hill)
                {
                    var edge = new StaticBody3D
                    {
                        Position = CellCenter(map, column, row) + Vector3.Up * (WallHeight / 2f),
                        CollisionLayer = HillEdgeLayer,
                        CollisionMask = 0,
                    };
                    edge.AddChild(new CollisionShape3D { Shape = shape });
                    AddChild(edge);
                }
            }
        }
    }

    /// <summary>A round piece of ground in rings around the middle, fine enough to lie within a centimeter of the terrain.</summary>
    private ArrayMesh HillMesh(Terrain terrain, Vector3 middle, float radius)
    {
        const float detail = 0.5f; // meters
        int rings = Mathf.CeilToInt(radius / detail);
        int spokes = Mathf.CeilToInt(Mathf.Tau * radius / detail);
        var points = new List<Vector3>();
        var normals = new List<Vector3>();
        var colors = new List<Color>();
        var corners = new List<int>();

        AddPoint(middle);
        for (int ring = 1; ring <= rings; ring++)
        {
            for (int spoke = 0; spoke < spokes; spoke++)
            {
                AddPoint(middle + Vector3.Right.Rotated(Vector3.Up, Mathf.Tau * spoke / spokes) * (radius * ring / rings));

                // The point and the next one on this ring, and the two on the ring inside, which is the middle for the first ring.
                int next = (spoke + 1) % spokes;
                int outer = Index(ring, spoke);
                int outerNext = Index(ring, next);
                corners.AddRange([Index(ring - 1, spoke), outerNext, outer]);
                if (ring > 1)
                {
                    corners.AddRange([Index(ring - 1, spoke), Index(ring - 1, next), outerNext]);
                }
            }
        }

        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = points.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = normals.ToArray();
        arrays[(int)Mesh.ArrayType.Color] = colors.ToArray();
        arrays[(int)Mesh.ArrayType.Index] = corners.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;

        int Index(int ring, int spoke) => ring == 0 ? 0 : 1 + (ring - 1) * spokes + spoke;

        void AddPoint(Vector3 point)
        {
            System.Numerics.Vector3 normal = terrain.NormalAt(point.X, point.Z);
            float height = terrain.HeightAt(point.X, point.Z);
            points.Add(point with { Y = height });
            colors.Add(GroundColor.Lerp(HillColor, Mathf.Min(height / HillColorHeight, 1f)));
            normals.Add(new Vector3(normal.X, normal.Y, normal.Z));
        }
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
