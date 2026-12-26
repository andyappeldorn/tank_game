using System;

namespace TankGame.Core;

/// <summary>
/// Changes to the game's behavior for testing. The values of a new one are how the game normally is.
/// A record, so that <see cref="IsNormal"/> covers every property without listing them.
/// </summary>
public sealed record GameSettings
{
    private static readonly GameSettings Normal = new();

    /// <summary>How far enemies see, in meters.</summary>
    public float? SightRange { get; set; }

    public bool EnemiesHoldFire { get; set; }
    public bool PlayerInvulnerable { get; set; }
    /// <summary>Puts power-ups on the map. Survival has its one repair without this too.</summary>
    public bool PowerUpsOn { get; set; } = true;

    public PowerUpValues PowerUps { get; init; } = new();
    public MineValues Mines { get; } = new();
    public SurvivalValues Survival { get; } = new();

    public string? MapPath { get; set; }

    /// <summary>How many enemies to place. It may be more than a map has room for.</summary>
    public int? Enemies { get; set; }

    public bool IsNormal => this == Normal;

    /// <summary>How many enemies to place on a map: its normal number by default, and never more than it has starts.</summary>
    public int EnemiesToPlace(int normal, int starts) => Math.Clamp(Enemies ?? normal, 0, starts);
}
