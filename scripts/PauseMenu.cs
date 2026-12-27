using System;
using Godot;

namespace TankGame;

/// <summary>
/// The menu that Escape opens during the game. It reports what the player wants, and Main pauses the game
/// and handles the mouse. It must come after the other nodes that read keys, so that it gets them first.
/// </summary>
public partial class PauseMenu : CanvasLayer
{
    [Signal] public delegate void OpenedEventHandler();

    /// <summary>Emitted when the game should go on where it was.</summary>
    [Signal] public delegate void ResumedEventHandler();

    [Signal] public delegate void RestartRequestedEventHandler();
    [Signal] public delegate void MainMenuRequestedEventHandler();

    /// <summary>Emitted when the player changed a key or a speed.</summary>
    [Signal] public delegate void ControlsChangedEventHandler();

    /// <summary>Emitted when the admin panel should show in the place of the menu, until <see cref="LeaveTestSettings"/>.</summary>
    [Signal] public delegate void TestSettingsRequestedEventHandler();

    /// <summary>What the button to start over says.</summary>
    public string RestartText { set => GetNode<Button>("%Restart").Text = value; }

    private Control _window = null!;
    private ControlsPage _controls = null!;
    private Button _resume = null!;
    private Button _testSettings = null!;
    private bool _inTestSettings;

    public override void _Ready()
    {
        _window = GetNode<Control>("%Window");
        _controls = GetNode<ControlsPage>("%ControlsPage");
        _resume = GetNode<Button>("%Resume");
        var openControls = GetNode<Button>("%Controls");
        _resume.Pressed += Resume;
        openControls.Pressed += () =>
        {
            _window.Hide();
            _controls.Show();
        };
        _controls.Closed += () =>
        {
            _controls.Hide();
            _window.Show();
            openControls.GrabFocus();
        };
        _testSettings = GetNode<Button>("%TestSettings");
        // A released game has no admin panel.
        _testSettings.Visible = OS.IsDebugBuild();
        _testSettings.Pressed += () =>
        {
            _window.Hide();
            _inTestSettings = true;
            EmitSignal(SignalName.TestSettingsRequested);
        };
        _controls.Changed += () => EmitSignal(SignalName.ControlsChanged);
        GetNode<Button>("%Restart").Pressed += () => EmitSignal(SignalName.RestartRequested);
        GetNode<Button>("%MainMenu").Pressed += () => EmitSignal(SignalName.MainMenuRequested);
        GetNode<Button>("%Quit").Pressed += () =>
        {
            // The same notice as from closing the window, so that the game can save what it has to.
            GetTree().Root.PropagateNotification((int)NotificationWMCloseRequest);
            GetTree().Quit();
        };
        Hide();
    }

    public override void _Input(InputEvent @event)
    {
        // The admin panel closes itself.
        if (_inTestSettings || !@event.IsActionPressed("ui_cancel"))
        {
            return;
        }

        if (Visible)
        {
            GetViewport().SetInputAsHandled();
            Resume();
        }
        else
        {
            GetViewport().SetInputAsHandled();
            Show();
            _resume.GrabFocus();
            EmitSignal(SignalName.Opened);
        }
    }

    /// <summary>Shows the menu again after the admin panel.</summary>
    public void LeaveTestSettings()
    {
        _inTestSettings = false;
        _window.Show();
        _testSettings.GrabFocus();
    }

    /// <summary>Keys that the menu has no use for must not reach the game behind it.</summary>
    public override void _UnhandledInput(InputEvent @event)
    {
        if (Visible)
        {
            GetViewport().SetInputAsHandled();
        }
    }

    private void Resume()
    {
        Hide();
        EmitSignal(SignalName.Resumed);
    }
}
