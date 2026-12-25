using System;

namespace TankGame.Core;

/// <summary>How far a siege got and how long it took, as saved in the top five and shown to the player.</summary>
public static class SiegeText
{
    /// <summary>The section reached, counted from one, and one more than there are when the goal was reached.</summary>
    public static int Reached(SiegeRun run, int sections) =>
        run.State == RoundState.Won ? sections + 1 : run.Section + 1;

    /// <param name="reached">As from <see cref="Reached"/>.</param>
    public static string Describe(int reached, int sections) => reached > sections ? "Goal" : $"Section {reached}";

    /// <summary>Full minutes and seconds, such as "4:05".</summary>
    public static string Time(double seconds) => $"{(int)seconds / 60}:{(int)seconds % 60:00}";

    /// <summary>In full meters. Only zero at the goal itself.</summary>
    public static string Distance(float meters) => $"{(int)Math.Ceiling(meters)} m";
}
