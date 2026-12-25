using System.Linq;
using Godot;
using TankGame.Core;

namespace TankGame;

/// <summary>Draws the red strips, the checkpoints and the goal of a siege. They are flat and stop nothing.</summary>
public static class SiegeScenery
{
    /// <summary>Length of one light and one dark stripe along a red strip, in meters.</summary>
    private const float StripeLength = 4f;

    /// <summary>How far a stripe runs along the strip while it crosses it, in meters.</summary>
    private const float StripeSlant = 2f;

    /// <summary>Heights above the ground, in meters. Far enough apart not to flicker at a distance.</summary>
    private const float StripHeight = 0.02f;
    private const float LineHeight = 0.04f;

    private const float LineLength = 1f;
    private const float PostWidth = 0.6f;
    private const float CheckpointPostHeight = 3f;
    private const float GateHeight = 10f;
    private const float GateBeamHeight = 1f;

    private static readonly Color StripeRed = new(0.9f, 0.08f, 0.06f);
    private static readonly Color StripeDark = new(0.42f, 0.02f, 0.02f);
    private static readonly Color CheckpointAhead = new(1f, 0.75f, 0.1f);
    private static readonly Color CheckpointReached = new(0.2f, 0.85f, 0.3f);
    private static readonly Color GoalColor = new(0.25f, 0.75f, 1f);
    private static readonly Color GoalVeil = GoalColor with { A = 0.25f };

    /// <summary>Call once, after the builder has built the map of the route.</summary>
    public static void Build(MapBuilder builder, SiegeRoute route)
    {
        foreach (IGrouping<int, (int Column, int Row)> strip in route.Strips.GroupBy(cell => cell.Column))
        {
            AddStrip(builder, route.Map, strip.Key, strip.Min(cell => cell.Row), strip.Max(cell => cell.Row));
        }

        foreach ((int index, (_, int row)) in route.Checkpoints.Index())
        {
            var checkpoint = new Node3D
            {
                Name = CheckpointName(index),
                Position = MiddleOfRow(builder, route.Map, row),
            };
            StandardMaterial3D material = Flat(CheckpointAhead);
            AddBox(checkpoint, material, new Vector3(OpenWidth(builder, route.Map), 0f, LineLength), Vector3.Up * LineHeight);
            AddPosts(checkpoint, builder, route.Map, material, CheckpointPostHeight);
            builder.AddChild(checkpoint);
        }

        AddGoal(builder, route);
    }

    /// <summary>Shows that a checkpoint is reached. Checkpoints are counted from zero.</summary>
    public static void MarkReached(MapBuilder builder, int checkpoint)
    {
        // The line and the posts share one material.
        var line = builder.GetNode(CheckpointName(checkpoint)).GetChild<MeshInstance3D>(0);
        ((StandardMaterial3D)line.MaterialOverride).AlbedoColor = CheckpointReached;
    }

    private static string CheckpointName(int index) => $"Checkpoint{index}";

    /// <summary>Slanted stripes in one mesh, for one column of cells.</summary>
    private static void AddStrip(MapBuilder builder, MapData map, int column, int firstRow, int lastRow)
    {
        float half = builder.CellSize / 2f;
        Vector3 first = builder.CellCenter(map, column, firstRow);
        float x = first.X;
        float top = first.Z - half;
        float bottom = builder.CellCenter(map, column, lastRow).Z + half;

        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        surface.SetNormal(Vector3.Up);
        bool isDark = false;
        for (float z = top - StripeSlant; z < bottom; z += StripeLength / 2f)
        {
            surface.SetColor(isDark ? StripeDark : StripeRed);
            isDark = !isDark;

            // Both ends are cut off straight.
            Vector3 Corner(float side, float along) => new(x + side * half, StripHeight, Mathf.Clamp(along, top, bottom));
            Vector3 topLeft = Corner(-1f, z);
            Vector3 topRight = Corner(1f, z + StripeSlant);
            Vector3 bottomRight = Corner(1f, z + StripeSlant + StripeLength / 2f);
            Vector3 bottomLeft = Corner(-1f, z + StripeLength / 2f);
            foreach (Vector3 corner in new[] { topLeft, topRight, bottomRight, topLeft, bottomRight, bottomLeft })
            {
                surface.AddVertex(corner);
            }
        }

        StandardMaterial3D material = Flat(Colors.White);
        material.VertexColorUseAsAlbedo = true;
        material.VertexColorIsSrgb = true;
        builder.AddChild(new MeshInstance3D
        {
            Name = $"RedStrip{column}",
            Mesh = surface.Commit(),
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }

    /// <summary>A tall gate at the near edge of the goal's row, which can be seen over the walls, and the row itself.</summary>
    private static void AddGoal(MapBuilder builder, SiegeRoute route)
    {
        float width = OpenWidth(builder, route.Map);
        var goal = new Node3D { Name = "Goal", Position = MiddleOfRow(builder, route.Map, route.GoalRow) };
        StandardMaterial3D solid = Flat(GoalColor);
        StandardMaterial3D veil = Flat(GoalVeil);
        veil.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
        veil.CullMode = BaseMaterial3D.CullModeEnum.Disabled;

        AddBox(goal, solid, new Vector3(width, 0f, builder.CellSize), Vector3.Up * LineHeight);
        AddPosts(goal, builder, route.Map, solid, GateHeight);
        float full = (route.Map.Width - 1) * builder.CellSize;
        AddBox(goal, solid, new Vector3(full, GateBeamHeight, PostWidth), Vector3.Up * (builder.WallHeight + GateHeight));
        float top = builder.WallHeight + GateHeight;
        goal.AddChild(new MeshInstance3D
        {
            Mesh = new QuadMesh { Size = new Vector2(full, top) },
            Position = new Vector3(0f, top / 2f, builder.CellSize / 2f),
            MaterialOverride = veil,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
        builder.AddChild(goal);
    }

    /// <summary>One post on the outer wall at each side, so that none stands in the way.</summary>
    private static void AddPosts(Node3D parent, MapBuilder builder, MapData map, Material material, float height)
    {
        float x = (map.Width - 1) * builder.CellSize / 2f;
        foreach (float side in new[] { -x, x })
        {
            AddBox(parent, material, new Vector3(PostWidth, height, PostWidth), new Vector3(side, builder.WallHeight + height / 2f, 0f));
        }
    }

    private static void AddBox(Node3D parent, Material material, Vector3 size, Vector3 position) =>
        parent.AddChild(new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = size },
            Position = position,
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });

    /// <summary>Not shaded, so that the colors stay clear in the shadow of a wall.</summary>
    private static StandardMaterial3D Flat(Color color) => new()
    {
        AlbedoColor = color,
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
    };

    /// <summary>The width between the outer walls, red strips included, in meters.</summary>
    private static float OpenWidth(MapBuilder builder, MapData map) => (map.Width - 2) * builder.CellSize;

    private static Vector3 MiddleOfRow(MapBuilder builder, MapData map, int row) =>
        new(0f, 0f, builder.CellCenter(map, 0, row).Z);
}
