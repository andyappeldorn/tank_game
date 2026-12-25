using Godot;

namespace TankGame;

/// <summary>A shell the player can choose. Speed, gravity, damage and looks are set in its scene.</summary>
[GlobalClass]
public partial class ShellType : Resource
{
    [Export] public string DisplayName { get; set; } = "";
    [Export] public PackedScene Scene { get; set; } = null!;

    /// <summary>How long the gun reloads after firing this shell.</summary>
    [Export] public float ReloadSeconds { get; set; } = 0.5f;

    /// <summary>How many of these the player has at the start of a round.</summary>
    [Export] public int StartAmount { get; set; } = 10;
}
