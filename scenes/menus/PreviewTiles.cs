using System.Collections.Generic;
using MergedCells.Core;

namespace MergedCells;

// The baked wall and tile pictures the shop's previews share for as long as the shop is open. TileTextures.For remembers
// only the last theme and wall style, so previews of several styles would bake the same ones again and again. side: pixels
// per square, as a preview's squares are far smaller than a level's
internal sealed class PreviewTiles(int side)
{
    private readonly Dictionary<(BoardTheme Theme, WallStyle Style), TileTextures> sets = new();

    public TileTextures For(BoardTheme theme, WallStyle style)
    {
        if (!sets.TryGetValue((theme, style), out var tiles))
        {
            tiles = new TileTextures(theme, style, side);
            sets.Add((theme, style), tiles);
        }
        return tiles;
    }
}
