using System;
using System.Collections.Generic;
using System.Linq;

namespace TankGame.Core;

public enum InputSlot
{
    Keyboard,
    Mouse,
}

/// <summary>
/// The key and the mouse button of each action. Both work at the same time, and either can be empty.
/// Keys and buttons are Godot's own numbers, and zero means none.
/// </summary>
public sealed class KeyMap
{
    public const int None = 0;

    private static readonly InputSlot[] Slots = Enum.GetValues<InputSlot>();

    private readonly Dictionary<(string Action, InputSlot Slot), int> _normal = [];
    private readonly Dictionary<(string Action, InputSlot Slot), int> _current;

    public KeyMap(IEnumerable<(string Action, int Key, int Button)> normal)
    {
        var actions = new List<string>();
        foreach ((string action, int key, int button) in normal)
        {
            actions.Add(action);
            _normal[(action, InputSlot.Keyboard)] = key;
            _normal[(action, InputSlot.Mouse)] = button;
        }

        Actions = actions;
        _current = new(_normal);
    }

    public IReadOnlyList<string> Actions { get; }

    /// <summary>What differs from the normal keys. Only this is saved, so that new normal keys reach old players.</summary>
    public IEnumerable<(string Action, InputSlot Slot, int Code)> Changes =>
        from action in Actions
        from slot in Slots
        where _current[(action, slot)] != _normal[(action, slot)]
        select (action, slot, _current[(action, slot)]);

    public int Get(string action, InputSlot slot) => _current.GetValueOrDefault((action, slot));

    /// <summary>Ignores an action that is not in the map, such as one saved by another version of the game.</summary>
    public void Set(string action, InputSlot slot, int code)
    {
        if (_current.ContainsKey((action, slot)))
        {
            _current[(action, slot)] = code;
        }
    }

    /// <summary>
    /// For keys that were saved before these actions existed: a normal key that the player already uses for
    /// something else stays with that, and the new action starts without it.
    /// </summary>
    public void GiveWay(IEnumerable<string> newActions)
    {
        foreach (string action in newActions)
        {
            foreach (InputSlot slot in Slots)
            {
                if (Get(action, slot) == _normal.GetValueOrDefault((action, slot))
                    && Actions.Any(other => other != action && IsShared(action, other, slot)))
                {
                    Set(action, slot, None);
                }
            }
        }
    }

    public void Reset()
    {
        foreach (((string, InputSlot) place, int code) in _normal)
        {
            _current[place] = code;
        }
    }

    /// <summary>Whether neither a key nor a mouse button is set, so the player cannot use the action.</summary>
    public bool IsEmpty(string action) => Slots.All(slot => Get(action, slot) == None);

    /// <summary>The other actions with the same key or the same mouse button.</summary>
    public IEnumerable<string> SharedWith(string action) => Actions.Where(other =>
        other != action && Slots.Any(slot => IsShared(action, other, slot)));

    /// <summary>Whether both actions have the same key, or the same mouse button.</summary>
    public bool IsShared(string action, string other, InputSlot slot) =>
        Get(action, slot) != None && Get(action, slot) == Get(other, slot);
}
