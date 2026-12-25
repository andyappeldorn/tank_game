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
    [Export(PropertyHint.File, "*.txt")] public string NormalMap { get; set; } = MapOrder.First;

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

    /// <summary>One button for each map with enemies that can be read, in the order they are played.
    /// Maps without enemies are for practice and are chosen in the admin panel.</summary>
    private void ListMaps()
    {
        var list = GetNode<Container>("%Maps");
        var group = new ButtonGroup();
        string chosen = BattleChoice.MapPath ?? NormalMap;
        string[] others = [.. DirAccess.GetFilesAt(MapFolder)
            .Where(file => file.EndsWith(".txt"))
            .Select(file => $"{MapFolder}/{file}")
            .Except(MapOrder.All)
            .Order(StringComparer.Ordinal)];
        foreach (string path in MapOrder.All.Concat(others))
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
            var button = new Button
            {
                Name = name,
                Text = $"{name.Capitalize()}  ({map.NormalEnemies} {(map.NormalEnemies == 1 ? "enemy" : "enemies")})",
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

    /// <summary>Reads the values from the tank itself, so that they are always the ones in the game.</summary>
    private void ShowTank()
    {
        var tank = TankScene.Instantiate<PlayerTank>();
        GetNode<Label>("%Health").Text = $"{tank.HitPoints} hits";
        GetNode<Label>("%Speed").Text = $"{tank.Speed} m/s";
        GetNode<Label>("%Ammunition").Text = string.Join("\n", tank.ShellTypes.Select(type => $"{type.StartAmount} {type.DisplayName}"));
        tank.Free();
    }
}
