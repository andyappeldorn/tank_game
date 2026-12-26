using System;
using Godot;

namespace TankGame;

/// <summary>
/// Cleans up what C# left behind while the engine still runs. Arrays and other engine values that C# made are freed by
/// the garbage collector, and the game crashed when it was still doing so after the engine had shut down.
/// The project loads this ahead of every scene, so it is the last node to go, whatever closes the game.
/// </summary>
public partial class CleanEnd : Node
{
    public override void _Notification(int what)
    {
        if (what == NotificationPredelete)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }
    }
}
