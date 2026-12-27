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

    /// <summary>How long enemies chase without sight of the player.</summary>
    public float? ChaseBlindSeconds { get; set; }

    /// <summary>How long moving enemies take to lose all of their longer sight.</summary>
    public float? SightShrinkSeconds { get; set; }

    public bool EnemiesHoldFire { get; set; }
    public bool PlayerInvulnerable { get; set; }
    /// <summary>Puts power-ups on the map. Survival has its one repair without this too.</summary>
    public bool PowerUpsOn { get; set; } = true;

    public StartShells StartShells { get; } = new();

    /// <summary>How long after an ammunition pickup is taken the next one appears.</summary>
    public float? PickupReturnSeconds { get; set; }

    /// <summary>The pull on all shells, in percent of each one's own gravity.</summary>
    public int? ShellGravityPercent { get; set; }

    public PowerUpValues PowerUps { get; init; } = new();
    public MineValues Mines { get; } = new();
    public SpreadValues ShotSpread { get; } = new();
    public SurvivalValues Survival { get; } = new();
    public SiegeValues Siege { get; } = new();

    public string? MapPath { get; set; }

    /// <summary>How many enemies to place. It may be more than a map has room for.</summary>
    public int? Enemies { get; set; }

    /// <summary>What the gravity of every shell is multiplied by.</summary>
    public float ShellGravityFactor => (ShellGravityPercent ?? 100) / 100f;

    public bool IsNormal => this == Normal;

    /// <summary>How many enemies to place on a map: its normal number by default, and never more than it has starts.</summary>
    public int EnemiesToPlace(int normal, int starts) => Math.Clamp(Enemies ?? normal, 0, starts);
}
