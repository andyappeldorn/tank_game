using System;
using System.Collections.Generic;
using System.Linq;

namespace TankGame.Core;

/// <summary>Decides at which hiding places the enemies of a section of a siege start.</summary>
public static class SiegeStarts
{
    /// <summary>How much a step across the route counts, beside a step along it. Enemies side by side attack at once.</summary>
    private const float AcrossShare = 0.25f;

    /// <summary>
    /// Different places chosen at random, as many as asked for or all there are. They are spread out along the
    /// section as far as the choice of places allows.
    /// </summary>
    public static (int Column, int Row)[] Choose(IEnumerable<(int Column, int Row)> places, int count, Random random)
    {
        (int Column, int Row)[] shuffled = [.. places.Distinct()];
        random.Shuffle(shuffled);
        if (count <= 0 || count >= shuffled.Length)
        {
            return count <= 0 ? [] : shuffled;
        }

        // Ask for less room between them until there are enough. Without any, every place is good.
        int length = shuffled.Max(place => place.Row) - shuffled.Min(place => place.Row) + 1;
        for (float room = (float)length / count; ; room = room > AcrossShare ? room * 0.75f : 0f)
        {
            var chosen = new List<(int Column, int Row)>();
            foreach ((int Column, int Row) place in shuffled)
            {
                if (chosen.Count < count && chosen.All(other => Distance(other, place) >= room))
                {
                    chosen.Add(place);
                }
            }

            if (chosen.Count == count)
            {
                return [.. chosen];
            }
        }
    }

    private static float Distance((int Column, int Row) one, (int Column, int Row) other) =>
        Math.Abs(one.Row - other.Row) + AcrossShare * Math.Abs(one.Column - other.Column);
}
