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
    /// <summary>The most that a large map has at once by itself, and that can be set.</summary>
    public const int MostOnMap = 8;

    /// <summary>How many a map has at once up to the normal size.</summary>
    private const int LeastOnMap = 2;

    /// <summary>The size of the largest normal map, in cells, as for the ammunition.</summary>
    private const int NormalMapCells = 768;

    /// <summary>How long every power-up lasts, except repair, which works at once.</summary>
    public int DurationSeconds { get; set; } = 10;

    public int SpeedPercent { get; set; } = 130;
    public int PowerPercent { get; set; } = 150;

    /// <summary>Shots in the same time. 200 halves the reload.</summary>
    public int FireRatePercent { get; set; } = 150;

    /// <summary>The hits a shield blocks before it breaks, if its time does not run out first.</summary>
    public int ShieldHits { get; set; } = 3;

    public int RepairHitPoints { get; set; } = 2;

    /// <summary>How many are on the map at once, whatever its size. Null means by its size. Read when a round starts.</summary>
    public int? OnMap { get; set; }

    /// <summary>How long after one is taken the next one appears.</summary>
    public int ReturnSeconds { get; set; } = 20;

    /// <summary>How many a map of this size, in cells, has at once when no number is set.</summary>
    public static int NormalOnMap(int mapCells) =>
        PickupSchedule.CountFor(mapCells, NormalMapCells, LeastOnMap, MostOnMap);
}
