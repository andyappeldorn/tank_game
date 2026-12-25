using Godot;

namespace TankGame;

public enum Team
{
    Player,
    Enemy,
}

/// <summary>A hit by a shell or a mine: how much it hurts, whose it was, where from, and how long it stops a tank from driving.</summary>
/// <param name="ShowsShooter">Whether the origin tells the tank where to look for its enemy. A mine does not.</param>
public readonly record struct Hit(int Damage, Team Team, Vector3 Origin, double FreezeSeconds = 0d, bool ShowsShooter = true);

/// <summary>Something that hits can damage.</summary>
public interface IDamageable
{
    void TakeHit(Hit hit);
}
