using Godot;

namespace TankGame;

/// <summary>
/// A see-through bubble around its parent tank while the tank's shield is active. It flashes when it blocks a hit
/// and fades out when the shield ends. Its scale in the scene of the tank makes it fit. It has no collision.
/// </summary>
public partial class ShieldBubble : MeshInstance3D
{
    /// <summary>The instance parameters of the bubble's shader.</summary>
    private static readonly StringName Strength = "strength";
    private static readonly StringName Flash = "flash";

    [Export] public float FadeInSeconds { get; set; } = 0.15f;
    [Export] public float FlashSeconds { get; set; } = 0.3f;
    [Export] public float FadeOutSeconds { get; set; } = 0.25f;

    private Tank _tank = null!;
    private Tween? _tween;
    private int _hitsLeft;

    public override void _Ready()
    {
        _tank = GetParent<Tank>();
        _tank.PowerUpsChanged += Update;
    }

    /// <summary>The other power-ups change without a change of the hits, and then the bubble goes on as it is.</summary>
    private void Update()
    {
        int before = _hitsLeft;
        _hitsLeft = _tank.PowerUps.ShieldHitsLeft;
        if (_hitsLeft == before)
        {
            return;
        }

        if (_hitsLeft == 0)
        {
            Animate(1f, 0f, 0.5f, FadeOutSeconds).TweenCallback(Callable.From(Hide));
        }
        else if (before == 0)
        {
            Show();
            Animate(0f, 1f, 0f, FadeInSeconds);
        }
        else if (_hitsLeft < before)
        {
            Animate(1f, 1f, 1f, FlashSeconds);
        }
    }

    /// <summary>Changes how visible the bubble is, from one value to another, while a flash dies down.</summary>
    private Tween Animate(float from, float to, float flash, float seconds)
    {
        _tween?.Kill();
        _tween = CreateTween();
        _tween.TweenMethod(
            Callable.From((float done) =>
            {
                SetInstanceShaderParameter(Strength, Mathf.Lerp(from, to, done));
                SetInstanceShaderParameter(Flash, flash * (1f - done));
            }),
            0f, 1f, seconds);
        return _tween;
    }
}
