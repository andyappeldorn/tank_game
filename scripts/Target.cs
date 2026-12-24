using Godot;
using TankGame.Core;

namespace TankGame;

/// <summary>A stationary practice target that changes color once damaged.</summary>
public partial class Target : StaticBody3D, IDamageable
{
    [Export] public int HitsToDestroy { get; set; } = 5;
    [Export] public Color HealthyColor { get; set; } = new(0.2f, 0.8f, 0.25f);
    [Export] public Color DamagedColor { get; set; } = new(0.85f, 0.2f, 0.15f);

    private readonly StandardMaterial3D _material = new();
    private Health _health = null!;

    public override void _Ready()
    {
        _health = new Health(HitsToDestroy);
        _material.AlbedoColor = HealthyColor;
        GetNode<MeshInstance3D>("Mesh").MaterialOverride = _material;
    }

    public void TakeHit(Hit hit)
    {
        _health.Damage(hit.Damage);
        if (_health.IsDestroyed)
        {
            QueueFree();
            return;
        }

        _material.AlbedoColor = DamagedColor;
    }
}
