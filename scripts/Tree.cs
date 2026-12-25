using Godot;

namespace TankGame;

/// <summary>Stands in the way of tanks until a shell of either side hits it. Then it falls over and disappears.</summary>
public partial class Tree : StaticBody3D, IDamageable
{
    /// <summary>Emitted once, when the tree stops blocking.</summary>
    [Signal] public delegate void FelledEventHandler();

    [Export] public float FallSeconds { get; set; } = 0.7f;
    [Export] public float FallDegrees { get; set; } = 78f;

    /// <summary>How far the root lifts during the fall, so that the crown does not sink into the ground.</summary>
    [Export] public float RootRise { get; set; } = 0.5f;

    /// <summary>How long the tree takes to shrink away once it is down.</summary>
    [Export] public float ShrinkSeconds { get; set; } = 0.3f;

    /// <summary>The point of the lying tree that it shrinks towards, measured from the root.</summary>
    [Export] public float ShrinkDistance { get; set; } = 1.5f;

    private bool _isFelled;

    /// <summary>One hit is enough, whatever the damage.</summary>
    public void TakeHit(Hit hit)
    {
        if (_isFelled)
        {
            return;
        }

        _isFelled = true;
        CollisionLayer = 0;
        FallAwayFrom(hit.Origin);
        EmitSignal(SignalName.Felled);
    }

    private void FallAwayFrom(Vector3 origin)
    {
        Vector3 away = -ToLocal(origin) with { Y = 0f };
        Vector3 direction = away.IsZeroApprox() ? Vector3.Forward : away.Normalized();
        var fallen = new Quaternion(Vector3.Up.Cross(direction), Mathf.DegToRad(FallDegrees));
        var model = GetNode<Node3D>("Model");

        // Bound to this node, so it stands still while the game is paused.
        Tween fall = CreateTween().SetProcessMode(Tween.TweenProcessMode.Physics)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        fall.TweenProperty(model, "quaternion", fallen, FallSeconds);
        fall.Parallel().TweenProperty(model, "position", Vector3.Up * RootRise, FallSeconds)
            .SetTrans(Tween.TransitionType.Quart); // late, because the crown touches the ground only past halfway
        fall.TweenProperty(model, "scale", Vector3.One * 0.01f, ShrinkSeconds);
        fall.Parallel().TweenProperty(model, "position", direction * ShrinkDistance, ShrinkSeconds);
        fall.TweenCallback(Callable.From(QueueFree));
    }
}
