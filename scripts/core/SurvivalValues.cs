namespace TankGame.Core;

/// <summary>How a survival run gets harder. A record, so that a change from the normal values shows.</summary>
public sealed record SurvivalValues
{
    /// <summary>The level that a run starts at.</summary>
    public int FirstLevel { get; set; } = 1;

    /// <summary>Enemies at once on level 1. Every level adds one.</summary>
    public int Enemies { get; set; } = 3;

    /// <summary>Kills that finish a map on level 1.</summary>
    public int Kills { get; set; } = 10;

    /// <summary>How many more kills every level adds.</summary>
    public int MoreKills { get; set; } = 5;

    /// <summary>Damage and shells carry over to the next map. Otherwise the tank is refilled.</summary>
    public bool KeepsCondition { get; set; }
}
