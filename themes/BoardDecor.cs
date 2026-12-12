using Godot;
using MergedCells.Core;

namespace MergedCells;

// The worn wall style and background (chunk 28b), drawn in the board theme's colours, kept apart from BoardTheme so a
// theme only recolours. Null on a board means plain walls and no pattern: the level editor and level pictures never get one
[GlobalClass]
public partial class BoardDecor : Resource
{
    [Export] public WallStyle Walls { get; set; }

    [Export] public BackgroundPattern Background { get; set; }

    // The player's setting: the pattern also shows through the gaps between blocks
    [Export] public bool InGaps { get; set; }
}
