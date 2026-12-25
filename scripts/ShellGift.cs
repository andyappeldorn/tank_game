using Godot;

namespace TankGame;

/// <summary>Gives shells of one type.</summary>
[GlobalClass]
public partial class ShellGift : PickupGift
{
    /// <summary>The index in <see cref="PlayerTank.ShellTypes"/>.</summary>
    [Export] public int ShellTypeIndex { get; set; }
    [Export] public int Amount { get; set; } = 1;

    public override void GiveTo(PlayerTank player) => player.AddShells(ShellTypeIndex, Amount);
}
