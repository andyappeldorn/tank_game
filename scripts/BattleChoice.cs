using TankGame.Core;

namespace TankGame;

public enum PlayMode
{
    /// <summary>Drive a long route to the goal, past enemies that hide along it. The main game, so it comes first in the menu.</summary>
    Siege,

    /// <summary>Destroy a fixed number of enemies.</summary>
    Elimination,

    /// <summary>Destroyed enemies are replaced. Score points until destroyed.</summary>
    Survival,
}

/// <summary>
/// What the player chose in the main menu. Static, because it outlasts the menu and every new round. Never saved.
/// </summary>
public static class BattleChoice
{
    public static PlayMode Mode { get; set; }

    /// <summary>The survival run being played. Null when a new one should start.</summary>
    public static SurvivalRun? Run { get; set; }

    /// <summary>The siege being played. Null when a new one should start.</summary>
    public static SiegeRun? Siege { get; set; }

    /// <summary>The map to play: chosen in the menu, or reached by winning. Null until then, and the game then uses its normal map.</summary>
    public static string? MapPath { get; set; }

    /// <summary>The scene of the tank to drive. Null until one is chosen, and the game then uses its normal tank.</summary>
    public static string? TankPath { get; set; }
}
