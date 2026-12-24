using Godot;
using TankGame.Core;

namespace TankGame;

/// <summary>
/// Shows the player's hit points, the enemies left and the result. It keeps running while the
/// finished round is frozen, so it also listens for the restart key.
/// </summary>
public partial class Hud : CanvasLayer
{
    /// <summary>Emitted once, when the player asks for a new round after the result is shown.</summary>
    [Signal] public delegate void RestartRequestedEventHandler();

    [Export] public Vector2 SegmentSize { get; set; } = new(34f, 16f);
    [Export] public Color FullColor { get; set; } = new(0.35f, 0.95f, 0.3f);
    [Export] public Color LowColor { get; set; } = new(0.95f, 0.25f, 0.15f);
    [Export] public Color LostColor { get; set; } = new(1f, 1f, 1f, 0.15f);

    private HBoxContainer _segments = null!;
    private Label _enemies = null!;
    private Control _result = null!;
    private Label _resultTitle = null!;

    public override void _Ready()
    {
        _segments = GetNode<HBoxContainer>("%Segments");
        _enemies = GetNode<Label>("%Enemies");
        _result = GetNode<Control>("%Result");
        _resultTitle = GetNode<Label>("%ResultTitle");
        _result.Hide();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (_result.Visible && @event.IsActionPressed("restart"))
        {
            _result.Hide();
            EmitSignal(SignalName.RestartRequested);
        }
    }

    /// <summary>One segment per hit point, turning from green to red as they are lost.</summary>
    public void ShowHitPoints(int current, int full)
    {
        while (_segments.GetChildCount() < full)
        {
            _segments.AddChild(new ColorRect
            {
                CustomMinimumSize = SegmentSize,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            });
        }

        Color color = LowColor.Lerp(FullColor, full > 1 ? (current - 1f) / (full - 1f) : 1f);
        for (int i = 0; i < full; i++)
        {
            _segments.GetChild<ColorRect>(i).Color = i < current ? color : LostColor;
        }
    }

    public void ShowEnemiesLeft(int count) => _enemies.Text = $"Enemies left: {count}";

    /// <summary>For maps without enemies, such as the practice range.</summary>
    public void HideEnemies() => _enemies.GetParent<Control>().Hide();

    public void ShowResult(RoundState state)
    {
        _resultTitle.Text = state == RoundState.Won ? "You won" : "You lost";
        _result.Show();
    }
}
