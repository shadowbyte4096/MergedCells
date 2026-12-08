using System.Collections.Generic;
using System.Globalization;
using Godot;
using MergedCells.Core;

namespace MergedCells;

// The par route's move numbers: each stop's number in a disc at its top right, in the player's colour with the digits
// in the board's background. The digits use a distance-field copy of the board's teleporter font, so zooming keeps them sharp
public partial class RouteNumbers : Node2D
{
    private readonly List<(Cell Cell, int Number)> numbers = [];
    private PlayerLook look;
    private BoardTheme board;
    private FontFile digits;
    // From the digits' ink centre to their baseline, at the size drawn
    private float inkOffset;
    private int inkSize;

    [Export]
    public PlayerLook Look
    {
        get => look;
        set
        {
            look = value;
            QueueRedraw();
        }
    }

    [Export]
    public BoardTheme Board
    {
        get => board;
        set
        {
            board = value;
            digits = null;
            QueueRedraw();
        }
    }

    public void Add(Cell cell, int number)
    {
        numbers.Add((cell, number));
        QueueRedraw();
    }

    public void Clear()
    {
        numbers.Clear();
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (look == null || board == null || numbers.Count == 0)
        {
            return;
        }
        var cell = BoardView.CellSize;
        var size = Mathf.RoundToInt(look.RouteNumberFraction * cell);
        if (digits == null || inkSize != size)
        {
            digits = (FontFile)board.TeleporterFont.Duplicate();
            digits.MultichannelSignedDistanceField = true;
            inkOffset = InkOffset(board.TeleporterFont, size);
            inkSize = size;
        }
        var parent = GetParent<BoardView>();
        var corner = new Vector2(look.RouteOffsetFraction, -look.RouteOffsetFraction) * cell;
        foreach (var (at, number) in numbers)
        {
            var centre = parent.CellCentre(at) + corner;
            DrawCircle(centre, look.RouteDiscFraction * cell, look.Color, antialiased: true);
            var text = number.ToString(CultureInfo.InvariantCulture);
            var width = digits.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;
            DrawString(digits, centre + new Vector2(-width / 2, inkOffset), text, HorizontalAlignment.Left, -1, size, board.Background);
        }
    }

    // Measured on the original font's outline of a 0, as every digit stands on the baseline at the same height
    private static float InkOffset(Font font, int size)
    {
        var server = TextServerManager.GetPrimaryInterface();
        var rid = font.GetRids()[0];
        var glyph = server.FontGetGlyphIndex(rid, size, '0', 0);
        var points = server.FontGetGlyphContours(rid, size, glyph)["points"].AsVector3Array();
        var top = float.MaxValue;
        var bottom = float.MinValue;
        foreach (var point in points)
        {
            top = Mathf.Min(top, point.Y);
            bottom = Mathf.Max(bottom, point.Y);
        }
        return -(top + bottom) / 2;
    }
}
