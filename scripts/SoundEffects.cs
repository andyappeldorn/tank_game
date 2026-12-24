using Godot;

namespace TankGame;

/// <summary>
/// Plays short sounds in the world. Each child player is a template holding the sound, volume and distances;
/// every sound is a copy that outlives the shell or tank that caused it and frees itself when finished.
/// </summary>
public partial class SoundEffects : Node3D
{
    /// <summary>The most copies of one kind that play at once. A new one then replaces the oldest.</summary>
    [Export] public int MaxCopies { get; set; } = 6;

    public void PlayShot(Vector3 position) => Play("Shot", position);

    public void PlayImpact(Vector3 position, bool metal) => Play(metal ? "MetalHit" : "WallHit", position);

    public void PlayExplosion(Vector3 position) => Play("Explosion", position);

    private void Play(string kind, Vector3 position)
    {
        var template = GetNode<AudioStreamPlayer3D>(kind);
        if (template.GetChildCount() >= MaxCopies)
        {
            Node oldest = template.GetChild(0);
            template.RemoveChild(oldest);
            oldest.QueueFree();
        }

        // Kept under its template, which holds the count per kind. Templates themselves never play.
        var player = new AudioStreamPlayer3D
        {
            Stream = template.Stream,
            Bus = template.Bus,
            VolumeDb = template.VolumeDb,
            UnitSize = template.UnitSize,
            MaxDistance = template.MaxDistance,
            ProcessMode = ProcessModeEnum.Always, // the last explosion is heard after the round freezes
        };
        player.Finished += player.QueueFree;
        template.AddChild(player);
        player.GlobalPosition = position;
        player.Play();
    }
}
