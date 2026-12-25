namespace TankGame;

/// <summary>
/// What the player chose in the main menu. Static, because it outlasts the menu and every new round. Never saved.
/// </summary>
public static class BattleChoice
{
    /// <summary>The map to play: chosen in the menu, or reached by winning. Null until then, and the game then uses its normal map.</summary>
    public static string? MapPath { get; set; }

    /// <summary>The scene of the tank to drive. Null until one is chosen, and the game then uses its normal tank.</summary>
    public static string? TankPath { get; set; }
}
