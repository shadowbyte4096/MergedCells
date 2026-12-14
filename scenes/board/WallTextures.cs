using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using MergedCells.Core;

namespace MergedCells;

// A wall square's look depends only on which neighbours are walls and, beside the map's border, on where the border is, so
// one texture per pattern, baked on first use, covers every wall on a map and the map's edge, which is drawn as a wall in
// the squares just off it. Each pattern has an outlined form (inset, rounded) and a flat, zoomed-out one. The plain style
// is rings from the edge colour to the middle; the bought styles (chunk 28b) draw a rim in the edge colour round their own
// face, and zoomed out every style is the plain flat rings.
internal sealed class WallTextures
{
    // Pixels per square: drawing details like BoardView.BlockSize, not style. The outlined side keeps the ring steps
    // sharp at the closest zoom; the flat form is only shown small
    private const int OutlinedSide = 256;
    private const int FlatSide = 64;

    // Pixels per side of the patches a picture is baked in: one that lies in a single flat colour is worked out once
    private const int Patch = 8;

    // Planks' board lines, as a fraction of a square: a drawing detail matched to the mockup
    private const float BoardLineWidth = 0.045f;

    private readonly Dictionary<(WallSides Walls, EdgePlace Place, bool Outlined), ImageTexture> textures = new();
    private readonly Color[] ringColors;
    private readonly Color wall;
    private readonly Color middle;
    private readonly Color background;
    private readonly WallStyle style;
    private readonly float inset;
    private readonly float corner;
    private readonly float edgeFade;

    public WallTextures(BoardTheme theme, WallStyle style)
    {
        var rings = Math.Max(theme.WallRings, 1);
        ringColors = new Color[rings];
        for (var ring = 0; ring < rings; ring++)
        {
            ringColors[ring] = rings == 1 ? theme.Wall : theme.Wall.Lerp(theme.WallMiddle, ring / (rings - 1f));
        }
        wall = theme.Wall;
        middle = theme.WallMiddle;
        background = theme.Background;
        edgeFade = theme.EdgeFadeFraction;
        this.style = style;
        inset = theme.GapFraction / 2;
        // Rounded to whole board units and capped as the blocks' corners are
        corner = Mathf.Min(Mathf.RoundToInt(theme.CornerFraction * BoardView.CellSize) / BoardView.CellSize, 0.5f - inset);
    }

    // A wall's square, or one just off the map, where the map's edge is drawn
    public Texture2D For(Map map, Cell cell, bool outlined)
    {
        var key = KeyOf(map, cell, outlined);
        if (!textures.TryGetValue(key, out var texture))
        {
            texture = Bake(key.Walls, key.Place, outlined);
            textures.Add(key, texture);
        }
        return texture;
    }

    // Bakes the outlined picture ahead of need; false when it's already there
    public bool Warm(Map map, Cell cell)
    {
        if (textures.ContainsKey(KeyOf(map, cell, outlined: true)))
        {
            return false;
        }
        _ = For(map, cell, outlined: true);
        return true;
    }

    // Plain walls on the border join the edge. A bought style's face can't fade into it, so those stay apart, until
    // they're zoomed out and plain too
    private (WallSides Walls, EdgePlace Place, bool Outlined) KeyOf(Map map, Cell cell, bool outlined)
    {
        var joinsEdge = !outlined || style == WallStyle.Rings;
        var place = joinsEdge || !map.Contains(cell) ? MapEdge.Place(map, cell) : default;
        return (WallNeighbours.Of(map, cell, joinsEdge), place, outlined);
    }

    private ImageTexture Bake(WallSides walls, EdgePlace place, bool outlined)
    {
        var side = outlined ? OutlinedSide : FlatSide;
        var bytes = new byte[side * side * 4];
        // Rows of patches side by side: a level's first frame waits for every picture it shows
        Parallel.For(0, side / Patch, patchRow =>
        {
            for (var patchColumn = 0; patchColumn < side / Patch; patchColumn++)
            {
                var top = patchRow * Patch;
                var left = patchColumn * Patch;
                if (IsOneColour(walls, place, (left + Patch / 2f) / side, (top + Patch / 2f) / side, outlined, side))
                {
                    var pixel = PixelAt(walls, place, top, left, outlined, side);
                    for (var index = 0; index < Patch * Patch; index++)
                    {
                        Put(bytes, side, top + index / Patch, left + index % Patch, pixel);
                    }
                    continue;
                }
                for (var index = 0; index < Patch * Patch; index++)
                {
                    var (row, column) = (top + index / Patch, left + index % Patch);
                    Put(bytes, side, row, column, PixelAt(walls, place, row, column, outlined, side));
                }
            }
        });
        var image = Image.CreateFromData(side, side, false, Image.Format.Rgba8, bytes);
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }

    // Whether no ring's edge and none of the border's fade can reach into a patch. Both are distances, so neither changes
    // by more across the patch than the patch's own reach from its middle
    private bool IsOneColour(WallSides walls, EdgePlace place, float x, float y, bool outlined, int side)
    {
        if (outlined && style != WallStyle.Rings && !place.Outside)
        {
            return false;
        }
        var reach = (Patch * 0.7072f + 1) / side;
        if (place != default && MapEdge.MiddleShare(place, x, y, edgeFade + reach) is not (0 or 1))
        {
            return false;
        }
        for (var ring = 0; ring < ringColors.Length; ring++)
        {
            var distance = WallRings.Distance(walls, x, y, outlined ? inset : 0, outlined ? corner : 0, ring, ringColors.Length);
            if (Mathf.Abs(distance) < reach)
            {
                return false;
            }
        }
        return true;
    }

    private (Color Color, float Alpha) PixelAt(WallSides walls, EdgePlace place, int row, int column, bool outlined, int side)
    {
        var ringInset = outlined ? inset : 0;
        var ringCorner = outlined ? corner : 0;
        var x = (column + 0.5f) / side;
        var y = (row + 0.5f) / side;
        // Outside the wall the pixel is clear but keeps the edge colour, so filtering leaves no dark fringe
        var alpha = Coverage(walls, x, y, ringInset, ringCorner, 0, side);
        if (place != default)
        {
            return Edged(walls, place, x, y, ringInset, ringCorner, side, alpha);
        }
        return outlined && style != WallStyle.Rings && alpha > 0
            ? (Styled(walls, x, y, side), alpha)
            : (Rings(walls, x, y, ringInset, ringCorner, side, alpha, ringColors[0]), alpha);
    }

    private static void Put(byte[] bytes, int side, int row, int column, (Color Color, float Alpha) pixel)
    {
        var index = (row * side + column) * 4;
        bytes[index] = (byte)pixel.Color.R8;
        bytes[index + 1] = (byte)pixel.Color.G8;
        bytes[index + 2] = (byte)pixel.Color.B8;
        bytes[index + 3] = (byte)Mathf.RoundToInt(pixel.Alpha * 255);
    }

    private Color Rings(WallSides walls, float x, float y, float ringInset, float ringCorner, int side, float alpha, Color edge)
    {
        var color = edge;
        for (var ring = 1; ring < ringColors.Length && alpha > 0; ring++)
        {
            var coverage = Coverage(walls, x, y, ringInset, ringCorner, ring, side);
            if (coverage <= 0)
            {
                break;
            }
            color = color.Lerp(ringColors[ring], coverage);
        }
        return color;
    }

    // The rings on the map's border, whose middle fades into the background. Off the map the background's share is clear
    // rather than painted, so a worn pattern shows up to the rings
    private (Color Color, float Alpha) Edged(
        WallSides walls, EdgePlace place, float x, float y, float ringInset, float ringCorner, int side, float alpha)
    {
        if (alpha <= 0)
        {
            return (wall, 0);
        }
        var last = ringColors.Length - 1;
        var inner = last == 0 ? 0 : Coverage(walls, x, y, ringInset, ringCorner, last, side);
        var share = MapEdge.MiddleShare(place, x, y, edgeFade);
        var faded = background.Lerp(middle, share);
        var color = wall;
        // Nothing of the outer rings shows where the middle covers the pixel
        for (var ring = 1; ring < last && inner < 1; ring++)
        {
            color = color.Lerp(wall.Lerp(faded, ring / (float)last), Coverage(walls, x, y, ringInset, ringCorner, ring, side));
        }
        if (!place.Outside)
        {
            return (color.Lerp(faded, inner), alpha);
        }
        var shown = 1 - inner * (1 - share);
        return (shown > 0 ? color.Lerp(middle, inner * share / shown) : middle, alpha * shown);
    }

    // A rim in the edge colour, then the style's face: flat for ivy (the ivy is drawn over it), bricks, or boards
    private Color Styled(WallSides walls, float x, float y, int side)
    {
        var face = style switch
        {
            WallStyle.Bricks => wall.Lerp(middle, Blend(WallPatterns.Mortar(x, y), side)),
            WallStyle.Planks => middle.Lerp(middle.Lerp(wall, 0.6f), Blend(BoardLineWidth / 2 - WallPatterns.BoardLine(walls, x, y), side)),
            _ => middle,
        };
        return wall.Lerp(face, Blend(WallPatterns.Rim(walls, x, y, inset, corner) - WallPatterns.RimWidth, side));
    }

    // How much of the pixel lies inside the ring: the ring's edge blends over one pixel
    private float Coverage(WallSides walls, float x, float y, float ringInset, float ringCorner, int ring, int side) =>
        Mathf.Clamp(WallRings.Distance(walls, x, y, ringInset, ringCorner, ring, ringColors.Length) * side + 0.5f, 0, 1);

    // A signed distance to a pixel's coverage, blending over one pixel
    private static float Blend(float distance, int side) => Mathf.Clamp(distance * side + 0.5f, 0, 1);
}
