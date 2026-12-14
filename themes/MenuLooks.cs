using System.Collections.Generic;
using System.Linq;
using Godot;
using MergedCells.Core;

namespace MergedCells;

// The moving boards behind the menus (chunk 36): a board theme with every colour already mixed into the background, so
// nothing is see-through, and the one set of tile pictures its boards share. Both are kept for the run
internal static class MenuLooks
{
    private static readonly Dictionary<BoardTheme, (BoardTheme Faded, TileTextures Tiles)> Made = new();

    public static (BoardTheme Faded, TileTextures Tiles) For(BoardTheme theme)
    {
        if (!Made.TryGetValue(theme, out var made))
        {
            var faded = Fade(theme, GameConfigFile.Current.MenuBoard.StrengthPercent);
            made = (faded, new TileTextures(faded, WallStyle.Rings));
            Made[theme] = made;
        }
        return made;
    }

    private static BoardTheme Fade(BoardTheme theme, int strengthPercent)
    {
        var background = ToRgb(theme.Background);
        Color Mix(Color colour) => ToColor(ToRgb(colour).Mix(background, strengthPercent));
        var faded = (BoardTheme)theme.Duplicate();
        faded.Outline = Mix(theme.Outline);
        faded.Fills = theme.Fills.Select(Mix).ToArray();
        faded.End = Mix(theme.End);
        faded.Wall = Mix(theme.Wall);
        faded.WallMiddle = Mix(theme.WallMiddle);
        faded.Sticky = Mix(theme.Sticky);
        faded.StickyTint = Mix(theme.StickyTint);
        faded.Trap = Mix(theme.Trap);
        faded.Teleporter = Mix(theme.Teleporter);
        return faded;
    }

    private static Rgb ToRgb(Color colour) => new((byte)colour.R8, (byte)colour.G8, (byte)colour.B8);

    private static Color ToColor(Rgb colour) => Color.Color8(colour.R, colour.G, colour.B);
}
