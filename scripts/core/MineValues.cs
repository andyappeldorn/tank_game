namespace TankGame.Core;

/// <summary>How mines are earned and what they do. A record, so that a change from the normal values shows.</summary>
public sealed record MineValues
{
    public int KillsPerMine { get; set; } = 2;

    /// <summary>The most mines the player can hold.</summary>
    public int MostHeld { get; set; } = 3;

    public int Damage { get; set; } = 1;

    /// <summary>How long a tank that drove over a mine cannot drive or turn.</summary>
    public int FreezeSeconds { get; set; } = 5;
}
