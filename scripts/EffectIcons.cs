using System.Collections.Generic;
using System.Linq;
using Godot;
using TankGame.Core;

namespace TankGame;

/// <summary>
/// A row of small icons for the power-ups that work on a tank, and one while it is frozen. It belongs under a
/// <see cref="HealthBar"/>, which places it and turns it to the camera. Each child is the
/// icon of the kind with its name. Kinds without a child, such as the shield with its bubble, are left out.
/// </summary>
public partial class EffectIcons : Node3D
{
    /// <summary>From the middle of one icon to the next, in meters.</summary>
    [Export] public float Step { get; set; } = 0.41f;

    public void Display(IReadOnlyList<PowerUpKind> kinds, bool isFrozen)
    {
        foreach (Node3D icon in GetChildren().Cast<Node3D>())
        {
            icon.Hide();
        }

        Node3D[] active = [.. kinds.Select(kind => kind.ToString()).Concat(isFrozen ? ["Frozen"] : [])
            .Select(name => GetNodeOrNull<Node3D>(name)).OfType<Node3D>()];
        for (int i = 0; i < active.Length; i++)
        {
            active[i].Position = Vector3.Right * (i - (active.Length - 1) / 2f) * Step;
            active[i].Show();
        }
    }
}
