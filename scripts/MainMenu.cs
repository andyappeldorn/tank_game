using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using TankGame.Core;

namespace TankGame;

/// <summary>The first screen: choose a map and a tank, change the controls and start the battle.</summary>
public partial class MainMenu : Control
{
    private const string MapFolder = "res://maps";

    [Export(PropertyHint.File, "*.tscn")] public string GamePath { get; set; } = "res://scenes/Main.tscn";

    /// <summary>The tanks to choose from. The first is the normal one.</summary>
    [Export] public Godot.Collections.Array<PackedScene> TankScenes { get; set; } = [];

    [Export] public Color ChosenColor { get; set; } = new(1f, 0.8f, 0.3f);

    private Control _window = null!;
    private ControlsPage _controls = null!;
    private Button _openControls = null!;

    public override void _Ready()
    {
        // Both belong to the game that was left, and outlast it.
        GetTree().Paused = false;
        Input.MouseMode = Input.MouseModeEnum.Visible;

        _window = GetNode<Control>("%Window");
        _controls = GetNode<ControlsPage>("%ControlsPage");
        _openControls = GetNode<Button>("%Controls");
        var play = GetNode<Button>("%Play");
        play.Pressed += Play;
        _openControls.Pressed += () =>
        {
            _window.Hide();
            _controls.Show();
        };
        _controls.Closed += () =>
        {
            _controls.Hide();
            _window.Show();
            _openControls.GrabFocus();
        };
        GetNode<Button>("%Quit").Pressed += () => GetTree().Quit();

        ListMaps();
        ListTanks();
        play.GrabFocus();
    }

    private void Play()
    {
        // The map chosen here wins over one left in the test settings.
        AdminPanel.Settings.MapPath = null;
        GetTree().ChangeSceneToFile(GamePath);
    }

    /// <summary>One button for each map with enemies that can be read, in the order they are played. Maps outside that order come last.
    /// Maps without enemies are for practice and are chosen in the admin panel.</summary>
    private void ListMaps()
    {
        var list = GetNode<Container>("%Maps");
        var group = new ButtonGroup();
        string chosen = BattleChoice.MapPath ?? MapOrder.First;
        IEnumerable<string> others = DirAccess.GetFilesAt(MapFolder)
            .Where(file => file.EndsWith(".txt"))
            .Select(file => $"{MapFolder}/{file}")
            .Order(StringComparer.Ordinal);
        foreach (string path in MapOrder.All.Union(others))
        {
            MapData map;
            try
            {
                map = MapParser.Parse(FileAccess.GetFileAsString(path));
            }
            catch (FormatException)
            {
                continue;
            }

            if (map.NormalEnemies == 0)
            {
                continue;
            }

            string name = path.GetFile().GetBaseName();
            AddChoice(list, group, name, $"{name.Capitalize()}  ({map.NormalEnemies} {(map.NormalEnemies == 1 ? "enemy" : "enemies")})", path == chosen,
                () => BattleChoice.MapPath = path);
        }
    }

    /// <summary>One button for each tank. The values come from the tank itself, so they are always the ones in the game.</summary>
    private void ListTanks()
    {
        var list = GetNode<Container>("%Tanks");
        var group = new ButtonGroup();
        string chosen = BattleChoice.TankPath ?? TankScenes[0].ResourcePath;
        foreach (PackedScene scene in TankScenes)
        {
            string path = scene.ResourcePath;
            var tank = scene.Instantiate<PlayerTank>();
            string name = tank.DisplayName;
            int hitPoints = tank.HitPoints;
            float speed = tank.Speed;
            string ammunition = string.Join("\n", tank.ShellTypes.Select(type => $"{type.StartAmount} {type.DisplayName}"));
            tank.Free();

            void ShowValues()
            {
                GetNode<Label>("%Health").Text = $"{hitPoints} hits";
                GetNode<Label>("%Speed").Text = $"{speed} m/s";
                GetNode<Label>("%Ammunition").Text = ammunition;
            }

            AddChoice(list, group, name, name, path == chosen, () =>
            {
                BattleChoice.TankPath = path;
                ShowValues();
            });
            if (path == chosen)
            {
                ShowValues();
            }
        }
    }

    /// <summary>A button that stays pressed while it is the chosen one of its group.</summary>
    private void AddChoice(Container list, ButtonGroup group, string name, string text, bool isChosen, Action choose)
    {
        var button = new Button
        {
            Name = name,
            Text = text,
            ToggleMode = true,
            ButtonGroup = group,
            ButtonPressed = isChosen,
            Alignment = HorizontalAlignment.Left,
        };
        foreach (string state in new[] { "font_pressed_color", "font_hover_pressed_color" })
        {
            button.AddThemeColorOverride(state, ChosenColor);
        }

        button.Pressed += choose;
        list.AddChild(button);
    }
}
