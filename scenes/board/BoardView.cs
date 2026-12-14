using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Godot;
using MergedCells.Core;

namespace MergedCells;

// Draws the board in blocks of squares, each built once into its own canvas item and reused while the camera moves.
// Godot skips blocks whose drawing is off screen, so only roughly what's visible is sent each frame.
public partial class BoardView : Node2D
{
    // Board units per square. Not tunable: the camera scales the whole board
    public const float CellSize = 64f;

    // How far past the map its edge shows, in squares: backgroundMarginPercent in the config ends at the same place
    private const float EdgeRoom = 0.4f;

    // Points per rounded corner of an irregular region: a drawing detail, not a style
    private const int ArcSegments = 8;

    // Squares per block side, and how long each frame may spend building blocks ahead of need: drawing details, tuned
    // against the phone, not game feel
    private const int BlockSize = 8;
    private const double BuildBudgetMs = 3.0;

    private readonly Stopwatch buildClock = new();
    private BoardTheme theme;
    private Map map;
    private IReadOnlyList<int> colors;
    private int colorCount;
    private StyleBoxFlat[] fillBoxes;
    private StyleBoxFlat dotBox;
    // Round the end in a room its section fills: the gap and the outline the floor has there
    private StyleBoxFlat endGapBox;
    private TileTextures tiles;
    // Blocks keep their old drawing until they're rebuilt, so a replaced theme's tile textures and letters are kept until then
    private readonly List<TileTextures> retiredTileTextures = [];
    private BoardLayout layout;
    // One entry per layout piece; null for rectangles and filled rooms
    private IrregularShape[] irregular;
    private BoardBlocks blocks;
    // Each block twice: with outlines (gaps showing) and zoomed out (flat tints edge to edge)
    // Outlined, walls and other tiles have an item of their own over every block's floor, which reaches under them
    private Rid[] outlinedItems;
    private Rid[] outlinedTileItems;
    private Rid[] flatItems;
    private bool[] outlinedBuilt;
    private bool[] flatBuilt;
    private int unbuilt;
    // The squares in view at the last UpdateView
    private CellRange? onScreen;
    // StyleBoxFlat divides its antialiasing size by the viewport's oversampling (the stretch scale) only inside a
    // node's _Draw, and blocks are built outside one, so the boxes carry that division themselves (see RoundedBox)
    private float boxOversampling = 1;
    // The worn wall style and background (chunk 28b); null draws plain walls and no pattern
    private BoardDecor decor;
    private IvyLayer ivy;
    private Backdrop backdrop;

    public event Action ThemeChanged;

    [Export]
    public BoardTheme Theme
    {
        get => theme;
        set
        {
            theme = value;
            if (theme != null)
            {
                BuildBoxes();
                if (colors == null || theme.Fills.Length != colorCount)
                {
                    Recolor();
                }
            }
            BuildTileTextures();
            BuildIrregularShapes();
            Backdrop.Show(layout, theme, decor);
            MarkUnbuilt();
            ThemeChanged?.Invoke();
        }
    }

    public Map Map
    {
        get => map;
        set
        {
            map = value;
            layout = map == null ? null : new BoardLayout(map);
            onScreen = null;
            Recolor();
            BuildIrregularShapes();
            CreateBlocks();
            Ivy.Reset(map, blocks, GrowsIvy);
            Backdrop.Show(layout, theme, decor);
            ShowVersion();
        }
    }

    // Set before Theme, so a new decor and theme rebuild the blocks once
    public BoardDecor Decor
    {
        get => decor;
        set
        {
            if (value == decor)
            {
                return;
            }
            var regrow = GrowsIvy != (value?.Walls == WallStyle.Ivy);
            decor = value;
            BuildTileTextures();
            if (regrow)
            {
                Ivy.Reset(map, blocks, GrowsIvy);
            }
            Backdrop.Show(layout, theme, decor);
            MarkUnbuilt();
            ShowVersion();
        }
    }

    // Baked pictures several boards in one theme share, set before Theme; null for the latest set in use
    internal TileTextures SharedTiles { get; set; }

    // For a board that isn't showing yet: it's built a little each frame, what's on screen included, so it never holds a
    // frame up
    public bool BuildsUnseen { get; set; }

    // Whether everything on screen is built, in the version showing
    public bool IsBuilt => colors != null && onScreen is { } range
        && blocks.Drawing(range).All(block => (Gap > 0 ? outlinedBuilt : flatBuilt)[block]);

    private bool GrowsIvy => decor?.Walls == WallStyle.Ivy;

    private IvyLayer Ivy => ivy ??= new IvyLayer(GetCanvasItem());

    private Backdrop Backdrop => backdrop ??= new Backdrop(GetCanvasItem());

    // In board units; 0 while the gaps would be too thin to draw
    public float Gap { get; private set; }

    // The map plus its half-gap frame, whether or not the gaps are showing, so a camera fit doesn't jump
    public Rect2 Bounds
    {
        get
        {
            var half = theme.GapFraction * CellSize / 2;
            return new Rect2(-half, -half, map.Columns * CellSize + 2 * half, map.Rows * CellSize + 2 * half);
        }
    }

    // The map and the visible part of its edge, which the camera fits on screen
    public Rect2 EdgeBounds => new Rect2(0, 0, map.Columns * CellSize, map.Rows * CellSize).Grow(EdgeRoom * CellSize);

    public Vector2 CellCentre(Cell cell) => new((cell.Column + 0.5f) * CellSize, (cell.Row + 0.5f) * CellSize);

    /// <summary>The colour index of the block a square is in, the same in every theme; 0 without a map or theme.</summary>
    public int ColorAt(Cell cell)
    {
        if (colors is null)
        {
            return 0;
        }
        var region = map.RegionAt(cell);
        for (var index = 0; index < map.Rectangles.Count; index++)
        {
            if (map.Rectangles[index].Id == region)
            {
                return colors[index];
            }
        }
        return 0;
    }

    public Rect2 CellFillRect(Cell cell) =>
        new(cell.Column * CellSize + Gap / 2, cell.Row * CellSize + Gap / 2, CellSize - Gap, CellSize - Gap);

    public override void _Process(double delta) => UpdateView();

    public override void _Notification(int what)
    {
        if (what == NotificationPredelete)
        {
            FreeBlocks();
            backdrop?.Free();
        }
    }

    // Works out whether gaps show and builds what's on screen. Also called straight after the camera fits a new map,
    // so the first frame of a new level draws the right part of it.
    public void UpdateView()
    {
        if (map == null || theme == null)
        {
            return;
        }

        var oversampling = (float)GetViewport().GetOversampling();
        if (oversampling != boxOversampling)
        {
            boxOversampling = oversampling;
            BuildBoxes();
            MarkUnbuilt();
        }

        var toViewport = GetGlobalTransformWithCanvas();
        var fullGap = theme.GapFraction * CellSize;
        var gap = fullGap * toViewport.Scale.X >= theme.MinGapPixels ? fullGap : 0f;
        var view = toViewport.AffineInverse() * GetViewportRect();
        onScreen = CellRange.Covering(
            view.Position.X / CellSize, view.Position.Y / CellSize, view.End.X / CellSize, view.End.Y / CellSize, map.Rows, map.Columns);

        if (gap != Gap)
        {
            Gap = gap;
            ShowVersion();
            foreach (var child in GetChildren())
            {
                if (child is CanvasItem item)
                {
                    item.QueueRedraw();
                }
            }
        }
        Build();
    }

    // Builds every block drawing on screen in the version being shown, then more, nearest first, within the budget
    private void Build()
    {
        if (blocks == null || colors == null || unbuilt == 0)
        {
            return;
        }
        var outlined = Gap > 0;
        if (BuildsUnseen && tiles?.WarmNext(layout) == true)
        {
            return;
        }
        if (!BuildsUnseen && onScreen is { } range)
        {
            foreach (var block in blocks.Drawing(range))
            {
                BuildIfNeeded(block, outlined);
            }
        }

        buildClock.Restart();
        var order = blocks.BuildOrder(onScreen ?? new CellRange(0, 0, map.Rows - 1, map.Columns - 1));
        foreach (var version in new[] { outlined, !outlined })
        {
            foreach (var block in order)
            {
                if (unbuilt == 0 || buildClock.Elapsed.TotalMilliseconds >= BuildBudgetMs)
                {
                    return;
                }
                BuildIfNeeded(block, version);
            }
        }
    }

    private void BuildIfNeeded(int block, bool outlined)
    {
        var built = outlined ? outlinedBuilt : flatBuilt;
        if (built[block])
        {
            return;
        }
        BuildBlock(block, outlined);
        built[block] = true;
        unbuilt--;
        if (unbuilt == 0)
        {
            retiredTileTextures.Clear();
        }
    }

    private void BuildBlock(int block, bool outlined)
    {
        var item = outlined ? outlinedItems[block] : flatItems[block];
        RenderingServer.CanvasItemClear(item);
        // The outlined version always uses the full gap: it may be built while zoomed out, ahead of need
        var half = outlined ? theme.GapFraction * CellSize / 2 : 0;
        // By ID: an irregular piece's bounding rectangle can start on the end square
        var endRegion = map.RegionAt(map.End);
        foreach (var index in blocks.Pieces(block))
        {
            var piece = layout.Pieces[index];
            var color = colors[piece.Region];
            if (outlined && piece.FillsRoom)
            {
                DrawFilledRoom(item, piece, color, half);
                continue;
            }
            if (irregular?[index] is { } shape && outlined)
            {
                DrawIrregular(item, shape, theme.Fills[color]);
                continue;
            }
            if (!piece.IsRectangle)
            {
                DrawFlatSquares(item, piece, theme.Fills[color]);
                continue;
            }
            var bounds = piece.Bounds;
            var area = new Rect2(
                bounds.TopLeft.Column * CellSize + half,
                bounds.TopLeft.Row * CellSize + half,
                bounds.Columns * CellSize - 2 * half,
                bounds.Rows * CellSize - 2 * half);
            var isEnd = bounds.Id == endRegion;
            if (outlined)
            {
                fillBoxes[color].Draw(item, area);
                if (isEnd)
                {
                    DrawEndDots(item);
                }
            }
            else
            {
                RenderingServer.CanvasItemAddRect(item, area, isEnd ? theme.End : theme.Fills[color]);
            }
        }
        var tileItem = outlined ? outlinedTileItems[block] : item;
        if (outlined)
        {
            RenderingServer.CanvasItemClear(tileItem);
        }
        DrawTiles(tileItem, block, outlined);
        DrawTeleporters(tileItem, block, outlined);
        if (outlined)
        {
            ivy?.Build(block, theme);
        }
    }

    // Teleporter squares hold no tile and are never the start or the end, so a letter never shares a square with a mark
    private void DrawTeleporters(Rid item, int block, bool outlined)
    {
        if (map.Teleporters.Count == 0 || tiles?.Letters is not { } letters)
        {
            return;
        }
        var area = blocks.Area(block);
        for (var index = 0; index < map.Teleporters.Count; index++)
        {
            var pair = map.Teleporters[index];
            foreach (var cell in new[] { pair.First, pair.Second })
            {
                if (cell.Row >= area.Top && cell.Row <= area.Bottom && cell.Column >= area.Left && cell.Column <= area.Right)
                {
                    letters.Draw(item, CellCentre(cell), TeleporterLetters.For(index), outlined);
                }
            }
        }
    }

    // After the block's floor, so a twist is never painted over (a square's piece is in this block or an earlier one).
    // The map's edge is drawn in the squares just off it, like the walls it's made of
    private void DrawTiles(Rid item, int block, bool outlined)
    {
        var area = blocks.Area(block);
        foreach (var cell in MapEdge.Around(map, area))
        {
            DrawTile(item, cell, tiles?.Walls?.For(layout, cell, outlined));
        }
        if (!map.HasTiles)
        {
            return;
        }
        for (var row = area.Top; row <= area.Bottom; row++)
        {
            for (var column = area.Left; column <= area.Right; column++)
            {
                var cell = new Cell(row, column);
                DrawTile(item, cell, map.TileAt(cell) switch
                {
                    Tile.Wall => tiles?.Walls?.For(layout, cell, outlined),
                    Tile.Sticky => tiles?.Sticky?.For(StickyNeighbours.Of(map, cell), outlined),
                    Tile.Trap => tiles?.Traps?.For(outlined),
                    _ => null,
                });
            }
        }
    }

    private static void DrawTile(Rid item, Cell cell, Texture2D texture)
    {
        if (texture != null)
        {
            RenderingServer.CanvasItemAddTextureRect(
                item, Square(cell), texture.GetRid());
        }
    }

    // Floor with one section to show needs no outline of its own, so it runs under the walls and the map's edge, far
    // enough to fill their rounded corners and well short of a cut-out wall's clear middle
    private void DrawFilledRoom(Rid item, FloorPiece piece, int color, float half)
    {
        var fill = theme.Fills[color];
        var under = half + theme.CornerFraction * CellSize / 2;
        float Reach(Cell cell) => !map.Contains(cell) || map.TileAt(cell) == Tile.Wall ? under : 0;
        foreach (var cell in piece.Cells)
        {
            RenderingServer.CanvasItemAddRect(item, Square(cell).GrowIndividual(
                Reach(cell.Step(Direction.Left)), Reach(cell.Step(Direction.Up)),
                Reach(cell.Step(Direction.Right)), Reach(cell.Step(Direction.Down))), fill);
        }
        if (!WallTextures.JoinsEdge(decor?.Walls ?? WallStyle.Rings, outlined: true))
        {
            float Past(Cell cell) => map.Contains(cell) ? 0 : under;
            foreach (var cell in piece.BorderWalls)
            {
                RenderingServer.CanvasItemAddRect(item, Square(cell).GrowIndividual(
                    Past(cell.Step(Direction.Left)), Past(cell.Step(Direction.Up)),
                    Past(cell.Step(Direction.Right)), Past(cell.Step(Direction.Down))), fill);
            }
        }
        if (piece.HoldsEnd)
        {
            // Drawn again over the gap, as the end's own block may have been drawn first
            endGapBox.Draw(item, Square(map.End).Grow(half + endGapBox.BorderWidthLeft));
            fillBoxes[ColorAt(map.End)].Draw(item, Square(map.End).Grow(-half));
            DrawEndDots(item);
        }
    }

    private static Rect2 Square(Cell cell) => new(cell.Column * CellSize, cell.Row * CellSize, CellSize, CellSize);

    private void DrawIrregular(Rid item, IrregularShape shape, Color fill)
    {
        for (var loop = 0; loop < shape.Loops.Length; loop++)
        {
            if (!shape.Holes[loop])
            {
                RenderingServer.CanvasItemAddPolygon(item, shape.Loops[loop], new[] { fill });
            }
        }
        // A hole shows the background, and whatever lies inside it is drawn later
        for (var loop = 0; loop < shape.Loops.Length; loop++)
        {
            if (shape.Holes[loop])
            {
                RenderingServer.CanvasItemAddPolygon(item, shape.Loops[loop], new[] { theme.Background });
            }
        }
        foreach (var outline in shape.Closed)
        {
            RenderingServer.CanvasItemAddPolyline(item, outline, new[] { theme.Outline }, shape.OutlineWidth, true);
        }
    }

    // Zoomed out: flat squares edge to edge, like the flat rectangles
    private static void DrawFlatSquares(Rid item, FloorPiece piece, Color fill)
    {
        foreach (var cell in piece.Cells)
        {
            RenderingServer.CanvasItemAddRect(item, Square(cell), fill);
        }
    }

    private void DrawEndDots(Rid item)
    {
        var centre = CellCentre(map.End);
        var side = theme.EndDotFraction * CellSize;
        var spacing = theme.EndDotSpacing * CellSize;
        for (var row = -1; row <= 1; row++)
        {
            for (var column = -1; column <= 1; column++)
            {
                var dotCentre = centre + new Vector2(column * spacing, row * spacing);
                dotBox.Draw(item, new Rect2(dotCentre - new Vector2(side, side) / 2, side, side));
            }
        }
    }

    // Three canvas items per block, drawn behind this node's own drawing, so under the start marker, trail and player
    private void CreateBlocks()
    {
        FreeBlocks();
        if (map == null)
        {
            return;
        }
        blocks = new BoardBlocks(layout, BlockSize);
        outlinedItems = new Rid[blocks.Count];
        outlinedTileItems = new Rid[blocks.Count];
        flatItems = new Rid[blocks.Count];
        for (var block = 0; block < blocks.Count; block++)
        {
            outlinedItems[block] = CreateItem(block);
            outlinedTileItems[block] = CreateItem(blocks.Count + block);
            flatItems[block] = CreateItem(block);
        }
        outlinedBuilt = new bool[blocks.Count];
        flatBuilt = new bool[blocks.Count];
        unbuilt = 2 * blocks.Count;
        ShowVersion();
    }

    // Blocks keep reading order, so a ring is drawn before the pieces inside it (BoardBlocks places them so)
    private Rid CreateItem(int drawIndex)
    {
        var item = RenderingServer.CanvasItemCreate();
        RenderingServer.CanvasItemSetParent(item, GetCanvasItem());
        RenderingServer.CanvasItemSetDrawBehindParent(item, true);
        RenderingServer.CanvasItemSetDrawIndex(item, drawIndex);
        // For the tile textures; nothing else in a block is textured
        RenderingServer.CanvasItemSetDefaultTextureFilter(item, RenderingServer.CanvasItemTextureFilter.LinearWithMipmaps);
        return item;
    }

    private void ShowVersion()
    {
        if (blocks == null)
        {
            return;
        }
        for (var block = 0; block < blocks.Count; block++)
        {
            RenderingServer.CanvasItemSetVisible(outlinedItems[block], Gap > 0);
            RenderingServer.CanvasItemSetVisible(outlinedTileItems[block], Gap > 0);
            RenderingServer.CanvasItemSetVisible(flatItems[block], Gap == 0);
        }
        // Decorations drop out zoomed out, as outlines do
        ivy?.SetVisible(Gap > 0);
        backdrop?.SetVisible(Gap > 0);
    }

    // A new theme: every block is rebuilt, the ones on screen in the next UpdateView. Until then they keep their old
    // drawing rather than showing nothing
    private void MarkUnbuilt()
    {
        if (blocks == null)
        {
            return;
        }
        Array.Fill(outlinedBuilt, false);
        Array.Fill(flatBuilt, false);
        unbuilt = 2 * blocks.Count;
        // A theme with too few fills has no colouring (Recolor logged why), so it draws no regions
        if (colors == null)
        {
            foreach (var item in outlinedItems.Concat(outlinedTileItems).Concat(flatItems))
            {
                RenderingServer.CanvasItemClear(item);
            }
            ivy?.Clear();
            retiredTileTextures.Clear();
        }
    }

    private void FreeBlocks()
    {
        if (blocks == null)
        {
            return;
        }
        foreach (var item in outlinedItems.Concat(outlinedTileItems).Concat(flatItems))
        {
            RenderingServer.FreeRid(item);
        }
        blocks = null;
        outlinedItems = null;
        outlinedTileItems = null;
        flatItems = null;
        ivy?.Free();
    }

    // The outline's centre line serves as the fill's edge too, so the fill's unsmoothed edge sits under the antialiased
    // outline. The band runs from half a gap to half a gap plus the outline width in from the grid line, and its outer
    // corner radius matches the StyleBoxFlat rectangles, whose sizes are rounded the same way (see BuildBoxes).
    private void BuildIrregularShapes()
    {
        irregular = null;
        if (map == null || theme == null)
        {
            return;
        }
        var gapHalf = theme.GapFraction / 2;
        var outline = Mathf.RoundToInt(theme.OutlineFraction * CellSize) / CellSize;
        var corner = Mathf.Min(Mathf.RoundToInt(theme.CornerFraction * CellSize) / CellSize, 0.5f - gapHalf);
        irregular = new IrregularShape[layout.Pieces.Count];
        for (var index = 0; index < irregular.Length; index++)
        {
            var piece = layout.Pieces[index];
            if (piece.IsRectangle || piece.FillsRoom)
            {
                continue;
            }
            var loops = RegionOutline.Trace(piece);
            var points = loops
                .Select(loop => RegionOutline.Inset(loop, gapHalf + outline / 2, Mathf.Max(0, corner - outline / 2), ArcSegments)
                    .Select(point => new Vector2(point.X, point.Y) * CellSize)
                    .ToArray())
                .ToArray();
            irregular[index] = new IrregularShape(
                points,
                loops.Select(loop => loop.IsHole).ToArray(),
                points.Select(loop => loop.Append(loop[0]).ToArray()).ToArray(),
                outline * CellSize);
        }
    }

    private sealed record IrregularShape(Vector2[][] Loops, bool[] Holes, Vector2[][] Closed, float OutlineWidth);

    // StyleBoxFlat takes whole-number borders and corners, in board units
    private void BuildBoxes()
    {
        var border = Mathf.RoundToInt(theme.OutlineFraction * CellSize);
        var corner = Mathf.RoundToInt(theme.CornerFraction * CellSize);
        fillBoxes = new StyleBoxFlat[theme.Fills.Length];
        for (var i = 0; i < fillBoxes.Length; i++)
        {
            fillBoxes[i] = RoundedBox(theme.Fills[i], corner);
            fillBoxes[i].BorderColor = theme.Outline;
            fillBoxes[i].SetBorderWidthAll(border);
        }
        endGapBox = RoundedBox(theme.Background, border + Mathf.RoundToInt(theme.GapFraction * CellSize / 2));
        endGapBox.BorderColor = theme.Outline;
        endGapBox.SetBorderWidthAll(border);
        dotBox = RoundedBox(theme.End, Mathf.RoundToInt(theme.EndDotCornerFraction * theme.EndDotFraction * CellSize));
    }

    private void BuildTileTextures()
    {
        if (tiles != null)
        {
            retiredTileTextures.Add(tiles);
        }
        tiles = theme == null ? null : SharedTiles ?? TileTextures.For(theme, decor?.Walls ?? WallStyle.Rings);
    }

    private StyleBoxFlat RoundedBox(Color fill, int corner)
    {
        var box = new StyleBoxFlat { BgColor = fill, AntiAliasing = true };
        box.AntiAliasingSize /= boxOversampling;
        box.SetCornerRadiusAll(corner);
        return box;
    }

    private void Recolor()
    {
        colors = null;
        if (map == null || theme == null)
        {
            return;
        }
        colorCount = theme.Fills.Length;
        if (colorCount < RectangleColoring.MinimumColors)
        {
            GD.PushError($"The board theme has {colorCount} fills; it needs at least {RectangleColoring.MinimumColors}.");
            return;
        }
        colors = RectangleColoring.Assign(map, colorCount);
    }
}
