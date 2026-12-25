using System.Collections.Generic;
using Godot;
using TankGame.Core;

namespace TankGame;

/// <summary>
/// A dim line along the path that the player's loaded shell would fly, with a dot where it would strike.
/// It uses the speed, gravity, lifetime and hit mask of the shell itself. Hidden while that type is empty.
/// </summary>
public partial class AimLine : MeshInstance3D
{
    private const int DotCorners = 16;

    [Export] public Color Color { get; set; } = new(1f, 1f, 1f, 0.4f);

    /// <summary>How visible the far end is compared with the start.</summary>
    [Export(PropertyHint.Range, "0,1")] public float FarFade { get; set; } = 0.5f;

    /// <summary>Width of the line in meters.</summary>
    [Export] public float Width { get; set; } = 0.07f;

    [Export] public float DotRadius { get; set; } = 0.22f;

    /// <summary>Flight time between two points of the line. Shorter is smoother but needs more ray casts.</summary>
    [Export] public float StepSeconds { get; set; } = 0.05f;

    private readonly ImmediateMesh _mesh = new();
    private readonly List<Vector3> _points = [];
    private PlayerTank? _player;
    private ShellType? _type;
    private ShellValues _shell;

    public override void _Ready() => Mesh = _mesh;

    public void Follow(PlayerTank player) => _player = player;

    /// <summary>Main moves the camera first, because a parent is processed before its children.</summary>
    public override void _Process(double delta)
    {
        _mesh.ClearSurfaces();
        if (_player is null || _player.IsDestroyed || _player.ShellsLeft(_player.LoadedShellIndex) == 0)
        {
            return;
        }

        if (_type != _player.LoadedShell)
        {
            _type = _player.LoadedShell;
            _shell = ShellValues.Read(_type.Scene);
        }

        (Vector3 pivot, Vector3 muzzle) = _player.VisibleBarrel();
        Vector3? normal = FindPath(pivot, muzzle);
        if (_points.Count > 1)
        {
            DrawLine(GetViewport().GetCamera3D().GlobalPosition);
        }

        if (normal is { } facing)
        {
            DrawDot(_points[^1], facing);
        }
    }

    /// <summary>
    /// Fills the points from the muzzle to the end of the flight. Returns the direction that the struck
    /// surface faces, or null when the shell strikes nothing in its lifetime.
    /// </summary>
    private Vector3? FindPath(Vector3 pivot, Vector3 muzzle)
    {
        _points.Clear();
        Vector3 velocity = pivot.DirectionTo(muzzle) * _shell.Speed;
        double landing = ShellFlight.SecondsToGround(muzzle.Y - _shell.GroundHeight, velocity.Y, _shell.Gravity);
        double end = Mathf.Min(landing, _shell.LifetimeSeconds);

        // As the shell does, look from the pivot first, so that a barrel poking into a wall shows no way through.
        if (Strike(pivot, muzzle) is { } blocked)
        {
            _points.Add(blocked.Position);
            return blocked.Normal;
        }

        _points.Add(muzzle);
        for (int step = 1; ; step++)
        {
            double time = Mathf.Min(step * (double)StepSeconds, end);
            Vector3 next = muzzle + velocity * (float)time;
            next.Y -= (float)ShellFlight.Drop(_shell.Gravity, time);
            if (Strike(_points[^1], next) is { } hit)
            {
                _points.Add(hit.Position);
                return hit.Normal;
            }

            _points.Add(next);
            if (time >= end)
            {
                return landing <= _shell.LifetimeSeconds ? Vector3.Up : null;
            }
        }
    }

    private (Vector3 Position, Vector3 Normal)? Strike(Vector3 from, Vector3 to)
    {
        using var query = PhysicsRayQueryParameters3D.Create(from, to, _shell.HitMask, [_player!.GetRid()]);
        using Godot.Collections.Dictionary hit = GetWorld3D().DirectSpaceState.IntersectRay(query);
        return hit.Count == 0 ? null : (hit["position"].AsVector3(), hit["normal"].AsVector3());
    }

    /// <summary>A flat band that is turned toward the camera at every point.</summary>
    private void DrawLine(Vector3 camera)
    {
        _mesh.SurfaceBegin(Mesh.PrimitiveType.TriangleStrip);
        for (int i = 0; i < _points.Count; i++)
        {
            Vector3 along = _points[Mathf.Min(i + 1, _points.Count - 1)] - _points[Mathf.Max(i - 1, 0)];
            Vector3 side = along.Cross(camera - _points[i]).Normalized() * Width / 2f;
            _mesh.SurfaceSetColor(Faded((float)i / (_points.Count - 1)));
            _mesh.SurfaceAddVertex(_points[i] - side);
            _mesh.SurfaceAddVertex(_points[i] + side);
        }

        _mesh.SurfaceEnd();
    }

    /// <summary>A disc lying on the struck surface, just in front of it.</summary>
    private void DrawDot(Vector3 position, Vector3 normal)
    {
        Vector3 center = position + normal * 0.03f;
        Vector3 across = normal.Cross(Mathf.Abs(normal.Y) > 0.9f ? Vector3.Right : Vector3.Up).Normalized() * DotRadius;
        _mesh.SurfaceBegin(Mesh.PrimitiveType.Triangles);
        _mesh.SurfaceSetColor(Color);
        for (int i = 0; i < DotCorners; i++)
        {
            _mesh.SurfaceAddVertex(center);
            _mesh.SurfaceAddVertex(center + across.Rotated(normal, Mathf.Tau * i / DotCorners));
            _mesh.SurfaceAddVertex(center + across.Rotated(normal, Mathf.Tau * (i + 1) / DotCorners));
        }

        _mesh.SurfaceEnd();
    }

    private Color Faded(float way) => Color with { A = Color.A * Mathf.Lerp(1f, FarFade, way) };

    /// <summary>What decides the flight of a shell, read from its scene.</summary>
    private readonly record struct ShellValues(
        float Speed, float Gravity, float LifetimeSeconds, uint HitMask, float GroundHeight)
    {
        public static ShellValues Read(PackedScene scene)
        {
            var shell = scene.Instantiate<Shell>();
            var values = new ShellValues(
                shell.Speed, shell.Gravity, shell.LifetimeSeconds, shell.HitMask, shell.GroundHeight);
            shell.Free();
            return values;
        }
    }
}
