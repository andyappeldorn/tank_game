using Godot;

namespace TankGame;

/// <summary>A computer-controlled tank. It stands still for now.</summary>
public partial class EnemyTank : Tank
{
    public override Team Team => Team.Enemy;

    public override void _Ready()
    {
        base._Ready();
        var bar = GetNode<HealthBar>("HealthBar");
        bar.Display(CurrentHitPoints, HitPoints);
        Damaged += () => bar.Display(CurrentHitPoints, HitPoints);
    }

    protected override void Act(float delta)
    {
    }
}
