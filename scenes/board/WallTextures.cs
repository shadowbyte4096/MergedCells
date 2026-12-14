using System;
using System.Collections.Generic;
using Godot;
using MergedCells.Core;

namespace MergedCells;

// A wall square's look depends only on which neighbours are walls, so one texture per neighbour pattern, baked on first
// use, covers every wall on a map. Each pattern has an outlined form (inset, rounded) and a flat, zoomed-out one. The
// plain style is rings from the edge colour to the middle; the bought styles (chunk 28b) draw a rim in the edge colour
// round their own face, and zoomed out every style is the plain flat rings.
internal sealed class WallTextures
{
    // Pixels per square: drawing details like BoardView.BlockSize, not style. The outlined side keeps the ring steps
    // sharp at the closest zoom; the flat form is only shown small
    private const int OutlinedSide = 256;
    private const int FlatSide = 64;

    // Planks' board lines, as a fraction of a square: a drawing detail matched to the mockup
    private const float BoardLineWidth = 0.045f;

    private readonly Dictionary<(WallSides Walls, bool Outlined), ImageTexture> textures = new();
    private readonly Color[] ringColors;
    private readonly Color wall;
    private readonly Color middle;
    private readonly WallStyle style;
    private readonly float inset;
    private readonly float corner;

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
        this.style = style;
        inset = theme.GapFraction / 2;
        // Rounded to whole board units and capped as the blocks' corners are
        corner = Mathf.Min(Mathf.RoundToInt(theme.CornerFraction * BoardView.CellSize) / BoardView.CellSize, 0.5f - inset);
    }

    public Texture2D For(WallSides walls, bool outlined)
    {
        if (!textures.TryGetValue((walls, outlined), out var texture))
        {
            texture = Bake(walls, outlined);
            textures.Add((walls, outlined), texture);
        }
        return texture;
    }

    // Bakes the outlined picture ahead of need; false when it's already there
    public bool Warm(WallSides walls)
    {
        if (textures.ContainsKey((walls, true)))
        {
            return false;
        }
        _ = For(walls, outlined: true);
        return true;
    }

    private ImageTexture Bake(WallSides walls, bool outlined)
    {
        var side = outlined ? OutlinedSide : FlatSide;
        var ringInset = outlined ? inset : 0;
        var ringCorner = outlined ? corner : 0;
        var edge = ringColors[0];
        var bytes = new byte[side * side * 4];
        for (var row = 0; row < side; row++)
        {
            for (var column = 0; column < side; column++)
            {
                var x = (column + 0.5f) / side;
                var y = (row + 0.5f) / side;
                // Outside the wall the pixel is clear but keeps the edge colour, so filtering leaves no dark fringe
                var alpha = Coverage(walls, x, y, ringInset, ringCorner, 0, side);
                var color = outlined && style != WallStyle.Rings && alpha > 0
                    ? Styled(walls, x, y, side)
                    : Rings(walls, x, y, ringInset, ringCorner, side, alpha, edge);
                var index = (row * side + column) * 4;
                bytes[index] = (byte)color.R8;
                bytes[index + 1] = (byte)color.G8;
                bytes[index + 2] = (byte)color.B8;
                bytes[index + 3] = (byte)Mathf.RoundToInt(alpha * 255);
            }
        }
        var image = Image.CreateFromData(side, side, false, Image.Format.Rgba8, bytes);
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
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
