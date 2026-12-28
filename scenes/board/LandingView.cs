using System.Collections.Generic;
using Godot;
using MergedCells.Core;

namespace MergedCells;

// The player's shape as a ghost, as a hint draws it, on squares that need marking: a tutorial level's landing squares, each
// where a swipe would end, or with reduced motion, larger, the trap that caught the player. Under the start marker, trail and player
public partial class LandingView : Node2D
{
    private PlayerLook look;
    private Map map;
    private Cell from;
    private IReadOnlyList<Cell> squares = [];
    private readonly StyleBoxFlat box = new();

    // Around a trap, clear of its own mark
    private const float AroundScale = 1.25f;
    private float scale = 1;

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

    // Cheap to call every frame: it works the squares out again only for another map or square
    public void ShowFrom(Map shownMap, Cell square)
    {
        if (ReferenceEquals(map, shownMap) && from == square)
        {
            return;
        }
        map = shownMap;
        from = square;
        squares = LandingSquares.From(map, from);
        QueueRedraw();
    }

    public void ShowAround(Cell square)
    {
        scale = AroundScale;
        map = null;
        squares = [square];
        QueueRedraw();
        Show();
    }

    public override void _Draw()
    {
        if (look == null)
        {
            return;
        }
        var board = GetParent<BoardView>();
        foreach (var square in squares)
        {
            PlayerShape.DrawGhost(this, look, board.CellCentre(square), BoardView.CellSize * scale, board.Gap == 0, look.HintAlpha, 1, box);
        }
    }
}
