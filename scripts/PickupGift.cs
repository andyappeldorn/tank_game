using Godot;

namespace TankGame;

/// <summary>What the player gets from a <see cref="Pickup"/>. Derive from it for each kind of power-up.</summary>
[GlobalClass]
public abstract partial class PickupGift : Resource
{
    public abstract void GiveTo(PlayerTank player);
}
