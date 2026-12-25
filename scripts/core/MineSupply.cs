namespace TankGame.Core;

/// <summary>The mines that the player holds, and the kills toward the next one.</summary>
public sealed class MineSupply
{
    public int Held { get; private set; }

    /// <summary>Kills since the last mine was earned.</summary>
    public int Kills { get; private set; }

    /// <summary>Counts a kill, unless the player can hold no more mines. Returns whether it earned one.</summary>
    public bool CountKill(MineValues values)
    {
        if (Held >= values.MostHeld)
        {
            return false;
        }

        Kills++;
        if (Kills < values.KillsPerMine)
        {
            return false;
        }

        Kills = 0;
        Held++;
        return true;
    }

    public MineSupply Copy() => (MineSupply)MemberwiseClone();

    /// <summary>Takes one mine. Returns false, changing nothing, when none are left.</summary>
    public bool TryUse()
    {
        if (Held == 0)
        {
            return false;
        }

        Held--;
        return true;
    }
}
