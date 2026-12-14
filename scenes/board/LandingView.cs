using System.Collections.Generic;
using Godot;
using MergedCells.Core;

namespace MergedCells;

// A tutorial level's landing squares: the player's shape, as faint as a hint's ghost, on each square a swipe would end on.
// Under the start marker, trail and player
public partial class LandingView : Node2D
{
    private PlayerLook look;
    private Map map;
    private Cell from;
    private IReadOnlyList<Cell> squares = [];
    private readonly StyleBoxFlat box = new();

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

    public override void _Draw()
    {
        if (look == null)
        {
            return;
        }
        var board = GetParent<BoardView>();
        foreach (var square in squares)
        {
            PlayerShape.Draw(this, look, board.CellCentre(square), BoardView.CellSize, board.Gap == 0, look.HintAlpha, box);
        }
    }
}
