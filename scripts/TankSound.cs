using System;
using Godot;

namespace TankGame;

/// <summary>
/// Engine and track loops for the tank it belongs to. They follow how the tank really moved
/// in the last physics tick, so a tank pushing against a wall idles. Stops when the tank is destroyed.
/// </summary>
public partial class TankSound : Node3D
{
    /// <summary>Pitch of both loops for this type of tank: above 1 is lighter, below 1 heavier.</summary>
    [Export] public float TypePitch { get; set; } = 1f;

    [Export] public float EngineIdlePitch { get; set; } = 0.75f;
    [Export] public float EngineFullPitch { get; set; } = 1.4f;
    [Export] public float EngineIdleVolumeDb { get; set; } = -15f;
    [Export] public float EngineFullVolumeDb { get; set; } = -8f;

    [Export] public float TracksSlowPitch { get; set; } = 0.6f;
    [Export] public float TracksFullPitch { get; set; } = 1.15f;
    [Export] public float TracksFullVolumeDb { get; set; } = -9f;

    /// <summary>How hard turning in place works the engine and tracks, as a share of driving at full speed.</summary>
    [Export] public float TurnEffort { get; set; } = 0.4f;

    /// <summary>How long the engine takes to follow most of a change in speed.</summary>
    [Export] public float ResponseSeconds { get; set; } = 0.15f;

    private const float Still = 0.01f;

    private Tank _tank = null!;
    private AudioStreamPlayer3D _engine = null!;
    private AudioStreamPlayer3D _tracks = null!;
    private Transform3D? _last;
    private float _effort;

    public override void _Ready()
    {
        _tank = GetParent<Tank>();
        _engine = GetNode<AudioStreamPlayer3D>("Engine");
        _tracks = GetNode<AudioStreamPlayer3D>("Tracks");
        _tank.Destroyed += Stop;
        Apply();

        // Each tank starts at its own point in the loops, so equal engines do not merge into one.
        Start(_engine);
        Start(_tracks);
    }

    public override void _PhysicsProcess(double delta)
    {
        Transform3D now = _tank.GlobalTransform;
        Transform3D last = _last ?? now;
        _last = now;

        float speed = now.Origin.DistanceTo(last.Origin) / (float)delta;
        float turn = last.Basis.Z.AngleTo(now.Basis.Z) / (float)delta;
        float drive = _tank.Speed > 0f ? speed / _tank.Speed : 0f;
        float pivot = _tank.TurnRateDegrees > 0f ? turn / Mathf.DegToRad(_tank.TurnRateDegrees) : 0f;
        float target = Mathf.Min(Mathf.Max(drive, pivot * TurnEffort), 1f);

        _effort = Mathf.Lerp(_effort, target, 1f - Mathf.Exp(-(float)delta / ResponseSeconds));
        Apply();
    }

    private void Apply()
    {
        _engine.PitchScale = TypePitch * Mathf.Lerp(EngineIdlePitch, EngineFullPitch, _effort);
        _engine.VolumeDb = Mathf.Lerp(EngineIdleVolumeDb, EngineFullVolumeDb, _effort);
        _tracks.PitchScale = TypePitch * Mathf.Lerp(TracksSlowPitch, TracksFullPitch, _effort);
        _tracks.VolumeDb = TracksFullVolumeDb + Mathf.LinearToDb(Mathf.Sqrt(Mathf.Max(_effort, 0.0001f)));
        _tracks.StreamPaused = _effort < Still;
    }

    private void Stop()
    {
        _engine.Stop();
        _tracks.Stop();
    }

    private static void Start(AudioStreamPlayer3D player) =>
        player.Play((float)(Random.Shared.NextDouble() * player.Stream.GetLength()));
}
