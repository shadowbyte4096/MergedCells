namespace MergedCells.Core;

public enum TrailShape
{
    Strip,
    Line,
    Dots,
    Comet,
    Rails,
    Wave,
}

/// <summary>
/// A trail: the shape left behind a sliding player, drawn in the theme's player colour at <paramref name="Alpha"/> where
/// the player is, fading behind it. <paramref name="Width"/> is a fraction of a square: a line's thickness, or the
/// largest dot's diameter; null for the strip and the comet, which take the player look's side.
/// </summary>
public sealed record CosmeticTrail(string Id, string Name, TrailShape Shape, double? Width, double Alpha);
