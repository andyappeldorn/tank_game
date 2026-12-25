namespace TankGame.Core;

/// <summary>One choice out of a fixed number, counted from zero. Choices that do not exist are ignored.</summary>
public sealed class Selection(int count, int start)
{
    public int Index { get; private set; } = start;

    /// <summary>Returns whether the choice changed.</summary>
    public bool Select(int index)
    {
        if (index < 0 || index >= count || index == Index)
        {
            return false;
        }

        Index = index;
        return true;
    }
}
