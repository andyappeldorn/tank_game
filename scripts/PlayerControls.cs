using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using TankGame.Core;

namespace TankGame;

/// <summary>
/// The player's own keys, mouse buttons and aiming speeds. Loads and saves them and puts them to use.
/// To let the player change a new action, add it to <see cref="Names"/>.
/// </summary>
public static class PlayerControls
{
    public const int LeastSpeed = 25;
    public const int MostSpeed = 300;
    public const int NormalSpeed = 100;

    /// <summary>In the player's own folder on this computer, outside the game and the repository.</summary>
    private const string SavePath = "user://controls.cfg";
    private const string AdminPanelAction = "admin_panel";
    private const string SpeedSection = "speed_percent";
    private const string MouseSpeedKey = "mouse";
    private const string AimKeySpeedKey = "aim_keys";
    private const string FileSection = "file";
    private const string VersionKey = "version";

    /// <summary>Files without a version are from before <see cref="NewInVersion2"/>.</summary>
    private const int FileVersion = 2;
    private static readonly string[] NewInVersion2 = ["aim_up", "aim_down"];

    /// <summary>The actions that the player can change, in the order shown, with their names.</summary>
    public static IReadOnlyDictionary<string, string> Names { get; } = new Dictionary<string, string>
    {
        ["drive_forward"] = "Drive forward",
        ["drive_reverse"] = "Drive backward",
        ["turn_left"] = "Turn tank left",
        ["turn_right"] = "Turn tank right",
        ["aim_left"] = "Aim left",
        ["aim_right"] = "Aim right",
        ["aim_up"] = "Aim up",
        ["aim_down"] = "Aim down",
        ["fire"] = "Fire",
        ["shell_1"] = "Load shell 1 (heavy)",
        ["shell_2"] = "Load shell 2 (standard)",
        ["shell_3"] = "Load shell 3 (light)",
        ["drop_mine"] = "Drop a mine",
        ["restart"] = "Play again",
        ["next_map"] = "Next map",
    };

    public static KeyMap Keys { get; } = new(Names.Keys.Select(ReadNormal));

    /// <summary>Speed of aiming with the mouse, in percent of normal.</summary>
    public static int MouseSpeed { get; private set => field = ClampSpeed(value); } = NormalSpeed;

    /// <summary>Speed of aiming with the keyboard, in percent of normal.</summary>
    public static int AimKeySpeed { get; private set => field = ClampSpeed(value); } = NormalSpeed;

    /// <summary>Whether the last change was saved. When it was not, it still works until the game is closed.</summary>
    public static bool IsSaved { get; private set; } = true;

    private static bool _loaded;

    /// <summary>The speeds set on the player's scene, before the player's percentages.</summary>
    private static (float Mouse, float MouseVertical, float Keys, float KeysVertical)? _normalSpeeds;

    /// <summary>Loads the saved controls the first time. Keys apply to the whole game, not to one scene.</summary>
    public static void Load()
    {
        if (_loaded)
        {
            return;
        }

        _loaded = true;
        var file = new ConfigFile();
        if (FileAccess.FileExists(SavePath) && file.Load(SavePath) == Error.Ok)
        {
            foreach (string action in Keys.Actions)
            {
                foreach (InputSlot slot in Enum.GetValues<InputSlot>())
                {
                    int code = ReadNumber(file, slot.ToString(), action, -1);
                    if (code == KeyMap.None || CanUse(slot, code))
                    {
                        Keys.Set(action, slot, code);
                    }
                }
            }

            if (ReadNumber(file, FileSection, VersionKey, 1) < 2)
            {
                Keys.GiveWay(NewInVersion2);
            }

            MouseSpeed = ReadNumber(file, SpeedSection, MouseSpeedKey, NormalSpeed);
            AimKeySpeed = ReadNumber(file, SpeedSection, AimKeySpeedKey, NormalSpeed);
        }

        ApplyKeys();
    }

    /// <summary>Loads the controls if needed and gives this tank the player's aiming speeds.</summary>
    public static void ApplyTo(PlayerTank player)
    {
        Load();
        _normalSpeeds ??= (player.MouseDegreesPerPixel, player.MouseVerticalDegreesPerPixel,
            player.AimKeyDegreesPerSecond, player.AimKeyVerticalDegreesPerSecond);
        player.MouseDegreesPerPixel = _normalSpeeds.Value.Mouse * MouseSpeed / NormalSpeed;
        player.MouseVerticalDegreesPerPixel = _normalSpeeds.Value.MouseVertical * MouseSpeed / NormalSpeed;
        player.AimKeyDegreesPerSecond = _normalSpeeds.Value.Keys * AimKeySpeed / NormalSpeed;
        player.AimKeyVerticalDegreesPerSecond = _normalSpeeds.Value.KeysVertical * AimKeySpeed / NormalSpeed;
    }

    public static void SetKey(string action, InputSlot slot, int code)
    {
        Keys.Set(action, slot, code);
        ApplyKeys();
        Save();
    }

    public static void SetSpeeds(int mouse, int aimKeys)
    {
        MouseSpeed = mouse;
        AimKeySpeed = aimKeys;
        Save();
    }

    public static void Reset()
    {
        Keys.Reset();
        MouseSpeed = NormalSpeed;
        AimKeySpeed = NormalSpeed;
        ApplyKeys();
        Save();
    }

    /// <summary>
    /// Escape always leaves menus and releases the mouse. The mouse wheel cannot be held, and the system
    /// keeps the Command and Windows keys for itself.
    /// </summary>
    public static bool CanUse(InputSlot slot, int code) => slot == InputSlot.Keyboard
        ? Enum.IsDefined((Key)code) && (Key)code is not (Key.Escape or Key.Meta or Key.Special or Key.Unknown) && OS.GetKeycodeString((Key)code) != ""
        : (MouseButton)code is MouseButton.Left or MouseButton.Right or MouseButton.Middle
            or MouseButton.Xbutton1 or MouseButton.Xbutton2;

    /// <summary>The name of a key as printed on the player's own keyboard, or of a mouse button.</summary>
    public static string NameOf(InputSlot slot, int code)
    {
        if (code == KeyMap.None)
        {
            return "-";
        }

        if (slot == InputSlot.Keyboard)
        {
            // Without a window there is no keyboard layout to ask.
            Key key = DisplayServer.GetName() == "headless"
                ? (Key)code
                : DisplayServer.KeyboardGetLabelFromPhysical((Key)code);
            return OS.GetKeycodeString(key == Key.None ? (Key)code : key);
        }

        return (MouseButton)code switch
        {
            MouseButton.Left => "Left button",
            MouseButton.Right => "Right button",
            MouseButton.Middle => "Middle button",
            MouseButton.Xbutton1 => "Side button 1",
            _ => "Side button 2",
        };
    }

    /// <summary>The key of an action, or its mouse button when it has no key. Empty when nothing is set.</summary>
    public static string NameOf(string action)
    {
        InputSlot slot = Keys.Get(action, InputSlot.Keyboard) != KeyMap.None ? InputSlot.Keyboard : InputSlot.Mouse;
        return Keys.IsEmpty(action) ? "" : NameOf(slot, Keys.Get(action, slot));
    }

    /// <summary>The key and the mouse button of an action, such as "R or Right button". Empty when neither is set.</summary>
    /// <param name="except">Leaves out what this other action has too.</param>
    public static string Describe(string action, string? except = null) => string.Join(" or ",
        from slot in Enum.GetValues<InputSlot>()
        let code = Keys.Get(action, slot)
        where code != KeyMap.None && (except is null || !Keys.IsShared(action, except, slot))
        select NameOf(slot, code));

    /// <summary>Whether an action has the key that opens the admin panel. A released game has no panel.</summary>
    public static bool OpensAdminPanel(string action) =>
        OS.IsDebugBuild() && InputMap.ActionGetEvents(AdminPanelAction).Any(
            open => InputMap.ActionGetEvents(action).Any(own => own.IsMatch(open)));

    private static int ClampSpeed(int percent) => Math.Clamp(percent, LeastSpeed, MostSpeed);

    /// <summary>The normal keys are the ones in project.godot.</summary>
    private static (string Action, int Key, int Button) ReadNormal(string action)
    {
        InputEvent[] events = [.. ProjectSettings.GetSetting($"input/{action}").AsGodotDictionary()["events"]
            .AsGodotArray<InputEvent>()];
        return (action,
            (int)(events.OfType<InputEventKey>().FirstOrDefault()?.PhysicalKeycode ?? Key.None),
            (int)(events.OfType<InputEventMouseButton>().FirstOrDefault()?.ButtonIndex ?? MouseButton.None));
    }

    private static int ReadNumber(ConfigFile file, string section, string key, int otherwise)
    {
        Variant value = file.GetValue(section, key, otherwise);
        // Without the check, a number that is too large would turn into another one.
        return value.VariantType == Variant.Type.Int && value.AsInt64() is >= int.MinValue and <= int.MaxValue
            ? value.AsInt32() : otherwise;
    }

    /// <summary>Replaces keys and mouse buttons, and leaves other devices as they are.</summary>
    private static void ApplyKeys()
    {
        foreach (string action in Keys.Actions)
        {
            foreach (InputEvent old in InputMap.ActionGetEvents(action))
            {
                if (old is InputEventKey or InputEventMouseButton)
                {
                    InputMap.ActionEraseEvent(action, old);
                }
            }

            int key = Keys.Get(action, InputSlot.Keyboard);
            if (key != KeyMap.None)
            {
                InputMap.ActionAddEvent(action, new InputEventKey { Device = -1, PhysicalKeycode = (Key)key });
            }

            int button = Keys.Get(action, InputSlot.Mouse);
            if (button != KeyMap.None)
            {
                InputMap.ActionAddEvent(action, new InputEventMouseButton { Device = -1, ButtonIndex = (MouseButton)button });
            }
        }
    }

    /// <summary>Saves only what differs from normal. With nothing to save, there is no file.</summary>
    private static void Save()
    {
        var file = new ConfigFile();
        foreach ((string action, InputSlot slot, int code) in Keys.Changes)
        {
            file.SetValue(slot.ToString(), action, code);
        }

        foreach ((string key, int speed) in new[] { (MouseSpeedKey, MouseSpeed), (AimKeySpeedKey, AimKeySpeed) })
        {
            if (speed != NormalSpeed)
            {
                file.SetValue(SpeedSection, key, speed);
            }
        }

        bool hasChanges = file.GetSections().Length > 0;
        file.SetValue(FileSection, VersionKey, FileVersion);
        Error error = hasChanges ? file.Save(SavePath)
            : FileAccess.FileExists(SavePath) ? DirAccess.RemoveAbsolute(SavePath)
            : Error.Ok;
        IsSaved = error == Error.Ok;
        if (!IsSaved)
        {
            GD.PushError($"The controls could not be saved: {error}");
        }
    }
}
