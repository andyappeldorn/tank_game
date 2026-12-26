using Godot;

namespace TankGame;

/// <summary>What decides the flight of a shell, read from its scene.</summary>
public readonly record struct ShellValues(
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
