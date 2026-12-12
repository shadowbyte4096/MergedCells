namespace MergedCells.Core;

public enum WallStyle
{
    Rings,
    Ivy,
    Bricks,
    Planks,
}

/// <summary>A wall style: how wall squares are drawn, in the theme's wall colours.</summary>
public sealed record CosmeticWalls(string Id, string Name, WallStyle Style);
