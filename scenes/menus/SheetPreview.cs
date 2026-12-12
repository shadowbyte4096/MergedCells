using Godot;
using MergedCells.Core;

namespace MergedCells;

// What a BoardPreview shows: a board in a theme, look and decor, with room round it (in squares) for a background, and
// optionally a trail along a strip, drawn still or played on a loop
public sealed record SheetPreview(
    Map Map,
    Cell Player,
    BoardTheme Board,
    PlayerLook Look,
    BoardDecor Decor,
    float Padding = 0,
    (Cell From, Cell To)? Trail = null,
    bool LoopTrail = false);
