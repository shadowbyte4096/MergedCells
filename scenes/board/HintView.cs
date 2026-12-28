using Godot;
using MergedCells.Core;

namespace MergedCells;

// A hint's ghost slide: the move's track, faint, and the player's shape playing the move over it on a loop. Under the
// start marker, trail and player
public partial class HintView : Node2D
{
    private PlayerLook look;
    // Built when the look changes, not every frame
    private StyleBoxFlat track;
    private readonly StyleBoxFlat ghostBox = new();
    private HintGhost ghost;
    private PlayerSlide slide;
    private double elapsed;

    // Reduced motion when the hint was shown: the ghost sits still on its stop over the track
    private bool still;

    [Export]
    public PlayerLook Look
    {
        get => look;
        set
        {
            look = value;
            track = null;
            QueueRedraw();
        }
    }

    public bool Showing => ghost is not null;

    public override void _Ready() => SetProcess(false);

    public void ShowMove(PlayerSlide move)
    {
        var config = GameConfigFile.Current;
        ghost = new HintGhost(new MoveTimeline(move, config.Slide), config.Hints.FadeSeconds, config.Hints.HoldSeconds);
        slide = move;
        elapsed = 0;
        still = Motion.Reduced;
        SetProcess(!still);
        QueueRedraw();
    }

    public void Clear()
    {
        ghost = null;
        SetProcess(false);
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        elapsed += delta;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (look == null || ghost is null)
        {
            return;
        }
        var board = GetParent<BoardView>();
        var half = look.SideFraction * BoardView.CellSize / 2;
        if (track == null)
        {
            track = new StyleBoxFlat { BgColor = new Color(look.Color, look.HintTrackAlpha), AntiAliasing = true };
            track.SetCornerRadiusAll(Mathf.RoundToInt(Mathf.Min(look.CornerFraction * BoardView.CellSize, half)));
        }
        foreach (var run in slide.Runs)
        {
            DrawStyleBox(track, new Rect2(board.CellCentre(run.From), Vector2.Zero).Expand(board.CellCentre(run.To)).Grow(half));
        }
        var (frame, alpha) = still ? ghost.Still : ghost.At(elapsed);
        if (frame.Scale <= 0)
        {
            return;
        }
        var centre = board.CellCentre(frame.From).Lerp(board.CellCentre(frame.To), (float)frame.Progress);
        PlayerShape.DrawGhost(this, look, centre, BoardView.CellSize * (float)frame.Scale, board.Gap == 0, look.HintAlpha, (float)alpha, ghostBox);
    }
}
