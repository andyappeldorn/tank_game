using Godot;

namespace TankGame;

/// <summary>What decides the flight of a shell, read from its scene.</summary>
public readonly record struct ShellValues(
    float Speed, float SceneGravity, float LifetimeSeconds, uint HitMask, float GroundHeight)
{
    /// <summary>The downward pull on a shell fired now, in m/s².</summary>
    public float Gravity => SceneGravity * AdminPanel.Settings.ShellGravityFactor;

    public static ShellValues Read(PackedScene scene)
    {
        var shell = scene.Instantiate<Shell>();
        var values = new ShellValues(
            shell.Speed, shell.Gravity, shell.LifetimeSeconds, shell.HitMask, shell.GroundHeight);
        shell.Free();
        return values;
    }
}
