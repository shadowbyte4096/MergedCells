namespace MergedCells.Core;

public enum BackgroundPattern
{
    None,
    Leaves,
    Dots,
    Waves,
    Stripes,
}

/// <summary>A background: a faint pattern round the map on the play screen, in the theme's background and ink.</summary>
public sealed record CosmeticBackground(string Id, string Name, BackgroundPattern Pattern);
