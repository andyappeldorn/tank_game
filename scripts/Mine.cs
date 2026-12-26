using System.Linq;
using Godot;
using TankGame.Core;

namespace TankGame;

/// <summary>
/// Lies on the ground until an enemy touches it. It then damages and freezes that one enemy and is gone.
/// The player and shells pass over it.
/// </summary>
public partial class Mine : Area3D
{
    /// <summary>The radius of the shape and the disc in the scene, in meters.</summary>
    public const float Radius = 0.4f;

    /// <summary>Emitted once, when an enemy set the mine off.</summary>
    [Signal] public delegate void ExplodedEventHandler(Vector3 position);

    /// <summary>Looks every tick, not only when a tank arrives, so that an enemy already standing here counts too.</summary>
    public override void _PhysicsProcess(double delta)
    {
        if (!HasOverlappingBodies())
        {
            return; // the list of bodies would be a new one on every tick
        }

        Tank? enemy = GetOverlappingBodies().OfType<Tank>()
            .FirstOrDefault(tank => tank.Team == Team.Enemy && !tank.IsDestroyed);
        if (enemy is null)
        {
            return;
        }

        SetPhysicsProcess(false);
        QueueFree();
        EmitSignal(SignalName.Exploded, GlobalPosition);
        MineValues values = AdminPanel.Settings.Mines;
        enemy.TakeHit(new Hit(values.Damage, Team.Player, GlobalPosition, values.FreezeSeconds, ShowsShooter: false));
    }
}
