using System;
using System.Collections.Generic;

namespace TankGame.Core;

/// <summary>The shells left of each type, counted from zero in the order of the starting amounts. There is no upper limit.</summary>
public sealed class Ammunition(IEnumerable<int> startAmounts)
{
    private readonly int[] _amounts = [.. startAmounts];

    public int Left(int type) => _amounts[type];

    /// <summary>Takes one shell. Returns false, changing nothing, when none are left.</summary>
    public bool TryUse(int type)
    {
        if (_amounts[type] <= 0)
        {
            return false;
        }

        _amounts[type]--;
        return true;
    }

    public void Add(int type, int amount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(amount);
        _amounts[type] += amount;
    }
}
