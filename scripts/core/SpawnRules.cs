using System;
using System.Collections.Generic;

namespace TankGame.Core;

/// <summary>Decides where the enemies of a round start.</summary>
public static class SpawnRules
{
    /// <summary>Different starts chosen at random, as many as asked for or all there are.</summary>
    public static (int Column, int Row)[] ChooseStarts(
        IReadOnlyList<(int Column, int Row)> starts, int count, Random random)
    {
        (int Column, int Row)[] shuffled = [.. starts];
        random.Shuffle(shuffled);
        return shuffled[..Math.Min(count, shuffled.Length)];
    }
}
