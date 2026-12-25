using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using TankGame.Core;

namespace TankGame;

/// <summary>
/// The page where the player changes keys, mouse buttons and aiming speeds. Every change is used and saved
/// at once. It works with only a keyboard or only a mouse. The menu that shows it listens to
/// <see cref="Closed"/>, and to <see cref="Changed"/> to call PlayerControls.ApplyTo.
/// </summary>
public partial class ControlsPage : Control
{
    /// <summary>Emitted when the player wants to leave the page.</summary>
    [Signal] public delegate void ClosedEventHandler();

    /// <summary>Emitted after every change.</summary>
    [Signal] public delegate void ChangedEventHandler();

    [Export] public Color WarningColor { get; set; } = new(1f, 0.8f, 0.3f);

    private const string NormalHint = "Choose a box to change it. The keyboard and the mouse work at the same time.";

    private const string KeptHint = "The old one was kept.";
    private const string NotSavedHint = "Your changes work now, but they could not be saved. They will be lost when you close the game.";

    /// <summary>Show the current controls, one for each control on the page.</summary>
    private readonly List<Action> _refreshers = [];

    private Label _hint = null!;
    private Button _firstSlot = null!;
    private bool _refreshing;

    /// <summary>The last wait ended without a choice.</summary>
    private bool _wasKept;

    /// <summary>The slot that waits for a key or a mouse button.</summary>
    private (string Action, InputSlot Slot)? _waiting;

    public override void _Ready()
    {
        PlayerControls.Load();
        _hint = GetNode<Label>("%Hint");
        var rows = GetNode<Container>("%Rows");
        foreach ((string action, string name) in PlayerControls.Names)
        {
            AddRow(rows, action, name);
        }

        var speeds = GetNode<Container>("%Speeds");
        AddSpeed(speeds, "Mouse aiming speed", () => PlayerControls.MouseSpeed,
            percent => PlayerControls.SetSpeeds(percent, PlayerControls.AimKeySpeed));
        AddSpeed(speeds, "Keyboard aiming speed", () => PlayerControls.AimKeySpeed,
            percent => PlayerControls.SetSpeeds(PlayerControls.MouseSpeed, percent));

        GetNode<Button>("%Reset").Pressed += () => Change(PlayerControls.Reset);
        var back = GetNode<Button>("%Back");
        back.Pressed += () => EmitSignal(SignalName.Closed);
        // Run on its own, there is no menu to go back to.
        back.Visible = GetTree().CurrentScene != this;

        VisibilityChanged += OnVisibilityChanged;
        Refresh();
        OnVisibilityChanged();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationApplicationFocusOut && IsNodeReady())
        {
            StopWaiting();
        }
    }

    public override void _Input(InputEvent @event)
    {
        if (!IsVisibleInTree())
        {
            return;
        }

        if (_waiting is not { } waiting)
        {
            if (@event.IsActionPressed("ui_cancel"))
            {
                GetViewport().SetInputAsHandled();
                EmitSignal(SignalName.Closed);
            }

            return;
        }

        if (@event is InputEventKey key)
        {
            // The key that chose the box may still be held, and must not become the choice.
            GetViewport().SetInputAsHandled();
            if (!key.Pressed || key.Echo)
            {
                return;
            }

            if (key.PhysicalKeycode == Key.Escape || key.Keycode == Key.Escape)
            {
                StopWaiting();
            }
            else if (waiting.Slot == InputSlot.Keyboard)
            {
                Choose(waiting, (int)key.PhysicalKeycode);
            }
        }
        else if (@event is InputEventMouseButton { Pressed: true } click)
        {
            // Nothing else on the page may change, or the hint would no longer be about this box.
            GetViewport().SetInputAsHandled();
            if (waiting.Slot == InputSlot.Mouse)
            {
                Choose(waiting, (int)click.ButtonIndex);
            }
            else if (click.ButtonIndex is not (MouseButton.WheelUp or MouseButton.WheelDown
                or MouseButton.WheelLeft or MouseButton.WheelRight))
            {
                StopWaiting();
            }
        }
    }

    private void OnVisibilityChanged()
    {
        if (IsVisibleInTree())
        {
            // The keyboard needs a place to start from.
            _firstSlot.GrabFocus();
        }
        else
        {
            StopWaiting();
            _wasKept = false;
            Refresh();
        }
    }

    private void Choose((string Action, InputSlot Slot) place, int code)
    {
        if (!PlayerControls.CanUse(place.Slot, code))
        {
            _hint.Text = "That one cannot be used. Try another, or press Esc to keep the old one.";
            return;
        }

        _waiting = null;
        Change(() => PlayerControls.SetKey(place.Action, place.Slot, code));
    }

    private void StartWaiting(string action, InputSlot slot)
    {
        _waiting = (action, slot);
        _wasKept = false;
        Refresh();
    }

    private void StopWaiting()
    {
        if (_waiting is not null)
        {
            _waiting = null;
            _wasKept = true;
            Refresh();
        }
    }

    private void AddRow(Container rows, string action, string name)
    {
        rows.AddChild(new Label { Text = name, CustomMinimumSize = new Vector2(170f, 0f) });
        foreach (InputSlot slot in Enum.GetValues<InputSlot>())
        {
            AddSlot(rows, action, slot);
        }

        var warning = new Label { CustomMinimumSize = new Vector2(330f, 0f), Modulate = WarningColor };
        rows.AddChild(warning);
        _refreshers.Add(() => warning.Text = WarningFor(action));
    }

    private void AddSlot(Container rows, string action, InputSlot slot)
    {
        var choose = new Button
        {
            Name = $"{action}_{slot}",
            CustomMinimumSize = new Vector2(150f, 0f),
            ClipText = true,
        };
        choose.Pressed += () => StartWaiting(action, slot);
        _firstSlot ??= choose;

        var clear = new Button { Name = $"{action}_{slot}_clear", Text = "×", TooltipText = "Clear" };
        clear.Pressed += () =>
        {
            choose.GrabFocus();
            Change(() => PlayerControls.SetKey(action, slot, KeyMap.None));
        };

        var pair = new HBoxContainer();
        pair.AddChild(choose);
        pair.AddChild(clear);
        rows.AddChild(pair);
        _refreshers.Add(() =>
        {
            int code = PlayerControls.Keys.Get(action, slot);
            choose.Text = _waiting != (action, slot) ? PlayerControls.NameOf(slot, code)
                : slot == InputSlot.Keyboard ? "Press a key" : "Click a button";
            clear.Disabled = code == KeyMap.None;
        });
    }

    private void AddSpeed(Container rows, string name, Func<int> read, Action<int> write)
    {
        var slider = new HSlider
        {
            MinValue = PlayerControls.LeastSpeed,
            MaxValue = PlayerControls.MostSpeed,
            Step = 5,
            CustomMinimumSize = new Vector2(330f, 0f),
            SizeFlagsVertical = SizeFlags.Fill,
        };
        var value = new Label { CustomMinimumSize = new Vector2(60f, 0f), HorizontalAlignment = HorizontalAlignment.Right };
        slider.ValueChanged += percent => Change(() => write((int)percent));
        rows.AddChild(new Label { Text = name, CustomMinimumSize = new Vector2(170f, 0f) });
        rows.AddChild(slider);
        rows.AddChild(value);
        _refreshers.Add(() =>
        {
            slider.Value = read();
            value.Text = $"{read()}%";
        });
    }

    private static string WarningFor(string action)
    {
        if (PlayerControls.Keys.IsEmpty(action))
        {
            return "Nothing is set";
        }

        string[] others = [.. PlayerControls.Keys.SharedWith(action).Select(other => PlayerControls.Names[other])];
        if (PlayerControls.OpensAdminPanel(action))
        {
            others = [.. others, "Admin panel"];
        }

        return others.Length == 0 ? "" : $"Also used for: {string.Join(", ", others)}";
    }

    private void Change(Action write)
    {
        // Showing a value in its slider must not write it back.
        if (_refreshing)
        {
            return;
        }

        write();
        _wasKept = false;
        Refresh();
        EmitSignal(SignalName.Changed);
    }

    private void Refresh()
    {
        _refreshing = true;
        foreach (Action refresh in _refreshers)
        {
            refresh();
        }

        _hint.Text = _waiting is not null ? "Press Esc to keep the old one."
            : _wasKept ? KeptHint
            : PlayerControls.IsSaved ? NormalHint : NotSavedHint;
        _hint.Modulate = _hint.Text == NotSavedHint ? WarningColor : Colors.White;
        _refreshing = false;
    }
}
