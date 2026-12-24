using Godot;

namespace TankGame;

public enum Team
{
    Player,
    Enemy,
}

/// <summary>A shell hit: how much it hurts, who fired it and where from.</summary>
public readonly record struct Hit(int Damage, Team Team, Vector3 Origin);

/// <summary>Something shells can damage.</summary>
public interface IDamageable
{
    void TakeHit(Hit hit);
}
