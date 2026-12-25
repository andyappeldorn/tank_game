namespace TankGame.Core;

public enum PowerUpKind
{
    Speed,
    Shield,
    Power,
    FireRate,
    Repair,
}

/// <summary>
/// How strong power-ups are and how often they appear. A record, so that a change from the normal values shows.
/// Percentages are of a tank's normal value: 100 changes nothing.
/// </summary>
public sealed record PowerUpValues
{
    /// <summary>How long every power-up lasts, except repair, which works at once.</summary>
    public int DurationSeconds { get; set; } = 10;

    public int SpeedPercent { get; set; } = 130;
    public int PowerPercent { get; set; } = 150;

    /// <summary>Shots in the same time. 200 halves the reload.</summary>
    public int FireRatePercent { get; set; } = 150;

    /// <summary>The hits a shield blocks before it breaks, if its time does not run out first.</summary>
    public int ShieldHits { get; set; } = 3;

    public int RepairHitPoints { get; set; } = 2;

    /// <summary>How many are on the map at once. Read when a round starts.</summary>
    public int OnMap { get; set; } = 2;

    /// <summary>How long after one is taken the next one appears.</summary>
    public int ReturnSeconds { get; set; } = 20;
}
