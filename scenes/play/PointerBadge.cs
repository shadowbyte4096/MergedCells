using Godot;

namespace MergedCells;

// One off-screen pointer: a disc showing the player or the end, with a tip toward it. Its parent places and fades it,
// so a fade only changes Modulate and never redraws
public partial class PointerBadge : Node2D
{
    private float angle;
    private BoardTheme board;
    private float shape;
    private StyleBoxFlat dot;

    public bool IsEnd { get; init; }

    public BoardTheme Board
    {
        get => board;
        set
        {
            board = value;
            BuildDot();
        }
    }

    public PlayerLook Look { get; set; }

    public float Radius { get; set; }

    public float Outline { get; set; }

    public float Tip { get; set; }

    // Radians either side of the pointing line, from the disc's centre to the tip's base
    public float TipHalfAngle { get; set; }

    // The side of the square the player's shape or the end's dots are drawn in
    public float Shape
    {
        get => shape;
        set
        {
            shape = value;
            BuildDot();
        }
    }

    public float Angle
    {
        set
        {
            if (value != angle)
            {
                angle = value;
                QueueRedraw();
            }
        }
    }

    public override void _Draw()
    {
        if (board is null || Look is null)
        {
            return;
        }

        var toward = Vector2.FromAngle(angle);
        DrawColoredPolygon(
            [toward * (Radius + Tip), toward.Rotated(TipHalfAngle) * Radius, toward.Rotated(-TipHalfAngle) * Radius],
            board.Outline);
        DrawCircle(Vector2.Zero, Radius, board.Fills[0], true, -1, true);
        DrawArc(Vector2.Zero, Radius - Outline / 2, 0, Mathf.Tau, 64, board.Outline, Outline, true);

        if (!IsEnd)
        {
            PlayerShape.Draw(this, Look, Vector2.Zero, shape, false);
            return;
        }
        var side = board.EndDotFraction * shape;
        var spacing = board.EndDotSpacing * shape;
        for (var row = -1; row <= 1; row++)
        {
            for (var column = -1; column <= 1; column++)
            {
                var centre = new Vector2(column * spacing, row * spacing);
                DrawStyleBox(dot, new Rect2(centre - new Vector2(side, side) / 2, side, side));
            }
        }
    }

    // The end's dot is built when its colours or size change, not on every redraw as the camera moves
    private void BuildDot()
    {
        QueueRedraw();
        if (!IsEnd || board is null)
        {
            return;
        }
        dot = new StyleBoxFlat { BgColor = board.End, AntiAliasing = true };
        dot.SetCornerRadiusAll(Mathf.RoundToInt(board.EndDotCornerFraction * board.EndDotFraction * shape));
    }
}
