namespace TankGame.Core;

/// <summary>
/// How many shells of each type the player starts with, strongest type first. Null means the type's own amount.
/// A record, so that a change from the normal values shows.
/// </summary>
public sealed record StartShells
{
    public int? Heavy { get; set; }
    public int? Standard { get; set; }
    public int? Light { get; set; }

    /// <summary>The amount for a type, counted from zero. A type without a setting keeps its own amount.</summary>
    public int AmountOf(int type, int normal) => type switch
    {
        0 => Heavy,
        1 => Standard,
        2 => Light,
        _ => null,
    } ?? normal;
}
