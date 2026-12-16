using Godot;
using MergedCells.Core;

namespace MergedCells;

// The real board drawing in a box: an instance of the board scene (blocks, twists, the start and the player) scaled to
// fit, on the theme's background, so the shop shows an item exactly as a level would. Clipped to its box, since a
// background's pattern runs past the board. A trail can be shown still or played on a loop along a strip (chunk 28b)
public partial class BoardPreview : Control
{
    private const string BoardScene = "res://scenes/board/board.tscn";

    // Squares kept free round the map, so its edge isn't clipped
    private const float EdgeRoom = 0.4f;

    private BoardView board;
    private SheetPreview shown;
    private double loopClock;
    private bool sliding;
    // Reduced motion: the looped trail shown still, as the rows show a trail, until the switch goes off
    private bool heldStill;

    // Set before the first ShowBoard
    internal PreviewTiles Tiles { get; set; }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        ClipContents = true;
        board = GD.Load<PackedScene>(BoardScene).Instantiate<BoardView>();
        AddChild(board);
        board.SetProcess(IsVisibleInTree());
        SetProcess(false);
        Resized += Fit;
    }

    // The board works out its view every frame; inside a closed sheet there's nothing to work out
    public override void _Notification(int what)
    {
        if (what == NotificationVisibilityChanged && board is not null)
        {
            board.SetProcess(IsVisibleInTree());
            SetProcess(IsVisibleInTree() && shown is { LoopTrail: true });
        }
    }

    public void ShowBoard(SheetPreview preview)
    {
        shown = preview;
        board.SharedTiles = Tiles.For(preview.Board, preview.Decor?.Walls ?? WallStyle.Rings);
        // Decor before the theme, so the blocks are rebuilt once
        board.Decor = preview.Decor;
        board.Theme = preview.Board;
        board.Map = preview.Map;
        board.GetNode<StartMarker>("StartMarker").Look = preview.Look;
        board.GetNode<StartMarker>("StartMarker").Cell = preview.Map.Start;
        var trail = board.GetNode<TrailView>("Trail");
        trail.Look = preview.Look;
        trail.Clear();
        if (preview is { Trail: { } still, LoopTrail: false })
        {
            trail.ShowStill(board.CellCentre(still.From), board.CellCentre(still.To));
        }
        var view = board.GetNode<PlayerView>("Player");
        view.Look = preview.Look;
        view.Cell = preview.Player;
        heldStill = false;
        loopClock = 0;
        sliding = false;
        SetProcess(IsVisibleInTree() && preview.LoopTrail);
        QueueRedraw();
        Fit();
    }

    // A slide along the strip at the game's slide speed, then a rest until the loop starts again
    public override void _Process(double delta)
    {
        if (shown is not { LoopTrail: true, Trail: { } run })
        {
            return;
        }
        var config = GameConfigFile.Current;
        var squares = Mathf.Abs(run.To.Row - run.From.Row) + Mathf.Abs(run.To.Column - run.From.Column);
        var slideSeconds = Mathf.Min(squares / config.Slide.SquaresPerSecond, config.Slide.MaxSeconds);
        loopClock += delta;
        if (loopClock >= config.Decor.TrailLoopSeconds)
        {
            loopClock -= config.Decor.TrailLoopSeconds;
            sliding = false;
        }
        var player = board.GetNode<PlayerView>("Player");
        var trail = board.GetNode<TrailView>("Trail");
        var start = board.CellCentre(run.From);
        var end = board.CellCentre(run.To);
        if (Motion.Reduced)
        {
            if (!heldStill)
            {
                heldStill = true;
                sliding = false;
                trail.Clear();
                trail.ShowStill(start, end);
                player.Position = end;
            }
            return;
        }
        if (heldStill)
        {
            heldStill = false;
            trail.Clear();
            loopClock = 0;
        }
        if (loopClock < slideSeconds)
        {
            if (!sliding)
            {
                sliding = true;
                trail.Begin(start);
            }
            var at = start.Lerp(end, (float)(loopClock / slideSeconds));
            player.Position = at;
            trail.Stretch(at);
        }
        else
        {
            if (sliding)
            {
                sliding = false;
                trail.Stretch(end);
                trail.Release();
            }
            player.Position = end;
        }
    }

    public override void _Draw()
    {
        if (board?.Theme is { } theme)
        {
            DrawRect(new Rect2(Vector2.Zero, Size), theme.Background);
        }
    }

    // Scaled to fit with the padding round it, and centred; then the board builds what's on screen now, since a theme
    // set late in a frame would otherwise show one frame of nothing (chunk 9's note)
    private void Fit()
    {
        if (shown is null)
        {
            return;
        }
        var bounds = board.Bounds.Grow(Mathf.Max(shown.Padding, EdgeRoom) * BoardView.CellSize);
        var scale = Mathf.Min(Size.X / bounds.Size.X, Size.Y / bounds.Size.Y);
        board.Scale = new Vector2(scale, scale);
        board.Position = (Size - bounds.Size * scale) / 2 - bounds.Position * scale;
        board.UpdateView();
        if (!shown.LoopTrail)
        {
            board.GetNode<PlayerView>("Player").Cell = shown.Player;
        }
    }
}
