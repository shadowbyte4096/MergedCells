using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using MergedCells.Core;

namespace MergedCells;

// A wall square's look depends only on which neighbours are walls and whether it's cut out, so one texture per pattern,
// baked on first use, covers every wall on a map and the map's edge, which is drawn as a wall in the squares just off it.
// The edge and the walls joined to it are cut out: their middle is the background, left clear so a worn pattern shows.
// Each pattern has an outlined form (inset, rounded) and a flat, zoomed-out one. The plain style is rings from the edge
// colour to the middle; the bought styles (chunk 28b) draw a rim in the edge colour round their own face, and zoomed out
// every style is the plain flat rings.
internal sealed class WallTextures
{
    // Pixels per square: drawing details like BoardView.BlockSize, not style. The outlined side is a level's: it keeps the
    // ring steps sharp at the closest zoom; the flat form is only shown small
    public const int OutlinedSide = 256;
    private const int FlatSide = 64;

    // Pixels per side of the patches a picture is baked in: one that lies in a single flat colour is worked out once
    private const int Patch = 8;

    // Planks' board lines, as a fraction of a square: a drawing detail matched to the mockup
    private const float BoardLineWidth = 0.045f;

    private readonly Dictionary<(WallSides Walls, bool CutOut, bool Outlined), ImageTexture> textures = new();
    private readonly Color[] ringColors;
    private readonly Color wall;
    private readonly Color middle;
    private readonly Color background;
    private readonly WallStyle style;
    private readonly float inset;
    private readonly float corner;
    private readonly int outlinedSide;

    // side: pixels per outlined square, a multiple of Patch
    public WallTextures(BoardTheme theme, WallStyle style, int side)
    {
        outlinedSide = side;
        var rings = Math.Max(theme.WallRings, 1);
        ringColors = new Color[rings];
        for (var ring = 0; ring < rings; ring++)
        {
            ringColors[ring] = rings == 1 ? theme.Wall : theme.Wall.Lerp(theme.WallMiddle, ring / (rings - 1f));
        }
        wall = theme.Wall;
        middle = theme.WallMiddle;
        background = theme.Background;
        this.style = style;
        inset = theme.GapFraction / 2;
        // Rounded to whole board units and capped as the blocks' corners are
        corner = Mathf.Min(Mathf.RoundToInt(theme.CornerFraction * BoardView.CellSize) / BoardView.CellSize, 0.5f - inset);
    }

    // A wall's square, or one just off the map, where the map's edge is drawn
    public Texture2D For(BoardLayout layout, Cell cell, bool outlined)
    {
        var key = KeyOf(layout, cell, outlined);
        if (!textures.TryGetValue(key, out var texture))
        {
            texture = Bake(key.Walls, key.CutOut, outlined);
            textures.Add(key, texture);
        }
        return texture;
    }

    // Bakes the outlined picture ahead of need; false when it's already there
    public bool Warm(BoardLayout layout, Cell cell)
    {
        if (textures.ContainsKey(KeyOf(layout, cell, outlined: true)))
        {
            return false;
        }
        _ = For(layout, cell, outlined: true);
        return true;
    }

    // Whether walls on the border join the map's edge. A bought style's face can't open into it, so those stay apart, until
    // they're zoomed out and plain too
    public static bool JoinsEdge(WallStyle style, bool outlined) => !outlined || style == WallStyle.Rings;

    private (WallSides Walls, bool CutOut, bool Outlined) KeyOf(BoardLayout layout, Cell cell, bool outlined)
    {
        var joinsEdge = JoinsEdge(style, outlined);
        var cutOut = joinsEdge ? layout.IsCutOut(cell) : !layout.Map.Contains(cell);
        return (WallNeighbours.Of(layout.Map, cell, joinsEdge), cutOut, outlined);
    }

    private ImageTexture Bake(WallSides walls, bool cutOut, bool outlined)
    {
        var side = outlined ? outlinedSide : FlatSide;
        var bytes = new byte[side * side * 4];
        // Rows of patches side by side: a level's first frame waits for every picture it shows
        Parallel.For(0, side / Patch, patchRow =>
        {
            for (var patchColumn = 0; patchColumn < side / Patch; patchColumn++)
            {
                var top = patchRow * Patch;
                var left = patchColumn * Patch;
                if (IsOneColour(walls, cutOut, (left + Patch / 2f) / side, (top + Patch / 2f) / side, outlined, side))
                {
                    var pixel = PixelAt(walls, cutOut, top, left, outlined, side);
                    for (var index = 0; index < Patch * Patch; index++)
                    {
                        Put(bytes, side, top + index / Patch, left + index % Patch, pixel);
                    }
                    continue;
                }
                for (var index = 0; index < Patch * Patch; index++)
                {
                    var (row, column) = (top + index / Patch, left + index % Patch);
                    Put(bytes, side, row, column, PixelAt(walls, cutOut, row, column, outlined, side));
                }
            }
        });
        var image = Image.CreateFromData(side, side, false, Image.Format.Rgba8, bytes);
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }

    // Whether no ring's edge can reach into a patch. Each is a distance, so it changes by no more across the patch than the
    // patch's own reach from its middle
    private bool IsOneColour(WallSides walls, bool cutOut, float x, float y, bool outlined, int side)
    {
        if (outlined && style != WallStyle.Rings && !cutOut)
        {
            return false;
        }
        var reach = (Patch * 0.7072f + 1) / side;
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

    private (Color Color, float Alpha) PixelAt(WallSides walls, bool cutOut, int row, int column, bool outlined, int side)
    {
        var ringInset = outlined ? inset : 0;
        var ringCorner = outlined ? corner : 0;
        var x = (column + 0.5f) / side;
        var y = (row + 0.5f) / side;
        // Outside the wall the pixel is clear but keeps the edge colour, so filtering leaves no dark fringe
        var alpha = Coverage(walls, x, y, ringInset, ringCorner, 0, side);
        if (cutOut)
        {
            return CutOut(walls, x, y, ringInset, ringCorner, side, alpha);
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

    // Rings stepping to the background, with the last one, the background itself, clear
    private (Color Color, float Alpha) CutOut(
        WallSides walls, float x, float y, float ringInset, float ringCorner, int side, float alpha)
    {
        var last = ringColors.Length - 1;
        var color = wall;
        for (var ring = 1; ring < last; ring++)
        {
            color = color.Lerp(wall.Lerp(background, ring / (float)last), Coverage(walls, x, y, ringInset, ringCorner, ring, side));
        }
        var inner = last == 0 ? 0 : Coverage(walls, x, y, ringInset, ringCorner, last, side);
        return (color, alpha * (1 - inner));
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
