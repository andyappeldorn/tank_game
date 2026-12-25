namespace TankGame;

/// <summary>What the player chose in the main menu, or moved on to after a win. Static, because it outlasts the menu and every new round.</summary>
public static class BattleChoice
{
    /// <summary>The map to play. Never saved. Null until one is chosen, and the game then uses its normal map.</summary>
    public static string? MapPath { get; set; }
}
