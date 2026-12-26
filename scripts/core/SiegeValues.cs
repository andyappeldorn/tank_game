namespace TankGame.Core;

/// <summary>The rules of a siege. A record, so that a change from the normal values shows.</summary>
public sealed record SiegeValues
{
    /// <summary>How many tanks the player has for the whole run.</summary>
    public int Lives { get; set; } = 3;

    public int EnemiesPerSection { get; set; } = 4;

    /// <summary>A hidden enemy wakes when the player is this near, also without seeing it, in meters.</summary>
    public int WakeMeters { get; set; } = 24;

    /// <summary>How far most enemies go from their hiding place, in meters.</summary>
    public int StayMeters { get; set; } = 12;

    /// <summary>How far the others go, in meters.</summary>
    public int FollowMeters { get; set; } = 25;

    /// <summary>How many of the enemies follow, out of a hundred.</summary>
    public int FollowPercent { get; set; } = 33;

    /// <summary>How long the player can stay on a red strip without harm.</summary>
    public int WarningSeconds { get; set; } = 3;

    /// <summary>After the warning, a hit point is lost at once and again after each of these times.</summary>
    public int HarmSeconds { get; set; } = 2;

    public int PowerUpsAhead { get; set; } = 2;

    /// <summary>How far ahead of the player items lie at most, in meters.</summary>
    public int AheadMeters { get; set; } = 80;

    /// <summary>How many times its normal points a destroyed enemy is worth.</summary>
    public int KillFactor { get; set; } = 2;

    public int GoalPoints { get; set; } = 500;

    /// <summary>Points at the goal for each life beside the one in use.</summary>
    public int LifePoints { get; set; } = 200;

    /// <summary>Points at the goal for each full second below <see cref="ParSeconds"/>.</summary>
    public int SecondPoints { get; set; } = 1;

    public int ParSeconds { get; set; } = 480;
}
