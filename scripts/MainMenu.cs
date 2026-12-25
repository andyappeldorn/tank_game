using System;
using System.Linq;
using Godot;
using TankGame.Core;

namespace TankGame;

/// <summary>The first screen: choose a map, see the tank, change the controls and start the battle.</summary>
public partial class MainMenu : Control
{
    private const string MapFolder = "res://maps";

    [Export(PropertyHint.File, "*.tscn")] public string GamePath { get; set; } = "res://scenes/Main.tscn";
    [Export(PropertyHint.File, "*.txt")] public string NormalMap { get; set; } = "res://maps/basic.txt";

    /// <summary>The tank whose values are shown.</summary>
    [Export] public PackedScene TankScene { get; set; } = null!;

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
        ShowTank();
        play.GrabFocus();
    }

    private void Play()
    {
        // The map chosen here wins over one left in the test settings.
        AdminPanel.Settings.MapPath = null;
        GetTree().ChangeSceneToFile(GamePath);
    }

    /// <summary>One button for each map that can be read, with the normal map first.</summary>
    private void ListMaps()
    {
        var list = GetNode<Container>("%Maps");
        var group = new ButtonGroup();
        string chosen = BattleChoice.MapPath ?? NormalMap;
        string[] paths = [.. DirAccess.GetFilesAt(MapFolder)
            .Where(file => file.EndsWith(".txt"))
            .Select(file => $"{MapFolder}/{file}")
            .OrderBy(path => path != NormalMap)
            .ThenBy(path => path, StringComparer.Ordinal)];
        foreach (string path in paths)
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

            string name = path.GetFile().GetBaseName();
            var button = new Button
            {
                Name = name,
                Text = $"{name.Capitalize()}  ({Describe(map)})",
                ToggleMode = true,
                ButtonGroup = group,
                ButtonPressed = path == chosen,
                Alignment = HorizontalAlignment.Left,
            };
            foreach (string state in new[] { "font_pressed_color", "font_hover_pressed_color" })
            {
                button.AddThemeColorOverride(state, ChosenColor);
            }

            button.Pressed += () => BattleChoice.MapPath = path;
            list.AddChild(button);
        }
    }

    private static string Describe(MapData map) => map.Enemies.Count switch
    {
        0 => "practice, no enemies",
        1 => "1 enemy",
        int count => $"{count} enemies",
    };

    /// <summary>Reads the values from the tank itself, so that they are always the ones in the game.</summary>
    private void ShowTank()
    {
        var tank = TankScene.Instantiate<Tank>();
        GetNode<Label>("%Health").Text = $"{tank.HitPoints} hits";
        GetNode<Label>("%Speed").Text = $"{tank.Speed} m/s";
        tank.Free();
    }
}
