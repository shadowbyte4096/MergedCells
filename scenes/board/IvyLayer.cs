using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Godot;
using MergedCells.Core;

namespace MergedCells;

// The Ivy wall style's ivy (chunk 28b): grown once per map by Core's IvyGrowth, then drawn per block into canvas items of
// its own, after every block's floor and tiles so spilled leaves lie over the neighbouring blocks, and behind BoardView's own drawing so the
// start marker, trail and player stay on top. Each block's item holds what grows from that block's squares. Shown only
// with the outlined blocks: zoomed out, walls are plain.
internal sealed class IvyLayer
{
    // Pixels across the baked leaf, and stem widths as fractions of a square: drawing details matched to the mockup
    private const int LeafSide = 128;
    private const float MainStemWidth = 0.045f;
    private const float BranchWidth = 0.032f;

    private static ImageTexture leafTexture;

    private readonly Rid parent;
    private Rid[] items = [];
    private List<IvyStem>[] stems = [];
    private List<IvyLeafSpot>[] leaves = [];

    public IvyLayer(Rid parent) => this.parent = parent;

    // A white leaf, tinted per tone when drawn; the same for every theme, so it's made once
    private static ImageTexture Leaf => leafTexture ??= BakeLeaf();

    // New items for a new map's blocks, and the ivy grown for it when it's wanted
    public void Reset(Map map, BoardBlocks blocks, bool grow)
    {
        Free();
        if (map is null || blocks is null || !grow)
        {
            return;
        }
        items = new Rid[blocks.Count];
        stems = new List<IvyStem>[blocks.Count];
        leaves = new List<IvyLeafSpot>[blocks.Count];
        for (var block = 0; block < blocks.Count; block++)
        {
            var item = RenderingServer.CanvasItemCreate();
            RenderingServer.CanvasItemSetParent(item, parent);
            RenderingServer.CanvasItemSetDrawBehindParent(item, true);
            RenderingServer.CanvasItemSetDrawIndex(item, 2 * blocks.Count + block);
            RenderingServer.CanvasItemSetDefaultTextureFilter(item, RenderingServer.CanvasItemTextureFilter.LinearWithMipmaps);
            items[block] = item;
            stems[block] = [];
            leaves[block] = [];
        }
        var clock = Stopwatch.StartNew();
        var plan = IvyGrowth.Grow(map, GameConfigFile.Current.Decor);
        int BlockOf(Cell cell) => cell.Row / blocks.Size * blocks.Columns + cell.Column / blocks.Size;
        foreach (var stem in plan.Stems)
        {
            stems[BlockOf(stem.From)].Add(stem);
        }
        foreach (var leaf in plan.Leaves)
        {
            leaves[BlockOf(leaf.From)].Add(leaf);
        }
        if (plan.Leaves.Count > 0)
        {
            GD.Print($"Ivy: {plan.Leaves.Count} leaves in {clock.Elapsed.TotalMilliseconds:0.0} ms");
        }
    }

    public void Build(int block, BoardTheme theme)
    {
        if (block >= items.Length)
        {
            return;
        }
        var item = items[block];
        RenderingServer.CanvasItemClear(item);
        if (stems[block].Count == 0 && leaves[block].Count == 0)
        {
            return;
        }
        var size = BoardView.CellSize;
        foreach (var stem in stems[block])
        {
            var points = stem.Points.Select(point => new Vector2((float)point.Column, (float)point.Row) * size).ToArray();
            RenderingServer.CanvasItemAddPolyline(item, points, new[] { theme.Wall }, (stem.Main ? MainStemWidth : BranchWidth) * size, true);
        }
        Color[] tones = [theme.Wall, theme.Wall.Lerp(theme.WallMiddle, 0.3f), theme.Wall.Lerp(theme.WallMiddle, 0.55f)];
        var texture = Leaf.GetRid();
        foreach (var leaf in leaves[block])
        {
            var length = (float)leaf.Size * size;
            var at = new Vector2((float)leaf.Base.Column, (float)leaf.Base.Row) * size;
            RenderingServer.CanvasItemAddSetTransform(item, new Transform2D((float)leaf.Angle, new Vector2(length, length), 0, at));
            RenderingServer.CanvasItemAddTextureRect(item, new Rect2(0, -0.5f, 1, 1), texture, false, tones[leaf.Tone]);
        }
        RenderingServer.CanvasItemAddSetTransform(item, Transform2D.Identity);
    }

    public void Clear()
    {
        foreach (var item in items)
        {
            RenderingServer.CanvasItemClear(item);
        }
    }

    public void SetVisible(bool visible)
    {
        foreach (var item in items)
        {
            RenderingServer.CanvasItemSetVisible(item, visible);
        }
    }

    public void Free()
    {
        foreach (var item in items)
        {
            RenderingServer.FreeRid(item);
        }
        items = [];
        stems = [];
        leaves = [];
    }

    // Clear pixels stay white, so filtering leaves no dark fringe round a leaf
    private static ImageTexture BakeLeaf()
    {
        var bytes = new byte[LeafSide * LeafSide * 4];
        for (var row = 0; row < LeafSide; row++)
        {
            for (var column = 0; column < LeafSide; column++)
            {
                var distance = IvyLeaf.Distance((column + 0.5f) / LeafSide, (row + 0.5f) / LeafSide);
                var index = (row * LeafSide + column) * 4;
                bytes[index] = 255;
                bytes[index + 1] = 255;
                bytes[index + 2] = 255;
                bytes[index + 3] = (byte)Mathf.RoundToInt(Mathf.Clamp(0.5f - distance * LeafSide, 0, 1) * 255);
            }
        }
        var image = Image.CreateFromData(LeafSide, LeafSide, false, Image.Format.Rgba8, bytes);
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }
}
