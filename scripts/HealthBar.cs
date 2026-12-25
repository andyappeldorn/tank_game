using System.Collections.Generic;
using Godot;

namespace TankGame;

/// <summary>A bar above its parent with one segment per hit point. It stays level and faces the camera.</summary>
public partial class HealthBar : Node3D
{
    [Export] public float HeightAboveGround { get; set; } = 1.3f;
    [Export] public Vector2 SegmentSize { get; set; } = new(0.2f, 0.12f);
    [Export] public float Gap { get; set; } = 0.03f;
    [Export] public Color FullColor { get; set; } = new(0.35f, 0.95f, 0.3f);
    [Export] public Color LowColor { get; set; } = new(0.95f, 0.25f, 0.15f);
    [Export] public Color BackColor { get; set; } = new(0.05f, 0.05f, 0.05f);

    /// <summary>The background and the segments, but not other children such as the icons.</summary>
    private readonly List<MeshInstance3D> _quads = [];
    private readonly List<MeshInstance3D> _segments = [];
    private readonly StandardMaterial3D _fill = new()
    {
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
    };

    private Node3D _parent = null!;

    public override void _Ready()
    {
        _parent = GetParent<Node3D>();
        TopLevel = true;
        PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off; // follows the smoothed position itself
    }

    public override void _Process(double delta)
    {
        if (GetViewport().GetCamera3D() is { } camera)
        {
            Vector3 position = _parent.GetGlobalTransformInterpolated().Origin + Vector3.Up * HeightAboveGround;
            GlobalTransform = new Transform3D(camera.GlobalBasis, position);
        }
    }

    public void Display(int current, int maximum)
    {
        if (_segments.Count != maximum)
        {
            Build(maximum);
        }

        for (int i = 0; i < maximum; i++)
        {
            _segments[i].Visible = i < current;
        }

        _fill.AlbedoColor = LowColor.Lerp(FullColor, maximum > 1 ? (current - 1f) / (maximum - 1f) : 1f);
    }

    private void Build(int count)
    {
        foreach (MeshInstance3D quad in _quads)
        {
            quad.QueueFree();
        }

        _quads.Clear();
        _segments.Clear();
        float step = SegmentSize.X + Gap;
        var back = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = BackColor,
        };
        AddQuad(new Vector2(count * step + Gap, SegmentSize.Y + 2f * Gap), Vector3.Zero, back);
        for (int i = 0; i < count; i++)
        {
            // Slightly in front of the background.
            _segments.Add(AddQuad(SegmentSize, new Vector3((i - (count - 1) / 2f) * step, 0f, 0.02f), _fill));
        }
    }

    private MeshInstance3D AddQuad(Vector2 size, Vector3 position, Material material)
    {
        var quad = new MeshInstance3D
        {
            Mesh = new QuadMesh { Size = size },
            Position = position,
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(quad);
        _quads.Add(quad);
        return quad;
    }
}
