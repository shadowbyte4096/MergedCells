using Godot;
using MergedCells.Core;

namespace MergedCells;

// A worn background's pattern (chunk 28b): one canvas item before every block, with backdrop.gdshader on a rect round the
// map, so it costs one quad whatever the map's size. Shown only with the outlined blocks: zoomed out it drops out, as
// outlines do.
internal sealed class Backdrop
{
    private const string ShaderPath = "res://scenes/board/backdrop.gdshader";

    // Squares of pattern on each side of the map: more than a two-row map zoomed right in leaves on screen; fragments off
    // screen cost nothing
    private const float Reach = 64;

    private readonly Rid parent;
    private Rid item;
    private ShaderMaterial material;
    private bool wanted;

    public Backdrop(Rid parent) => this.parent = parent;

    public void Show(BoardLayout layout, BoardTheme theme, BoardDecor decor)
    {
        wanted = layout is not null && theme is not null && decor is { Background: not BackgroundPattern.None };
        if (!wanted)
        {
            if (item.IsValid)
            {
                RenderingServer.CanvasItemClear(item);
                RenderingServer.CanvasItemSetVisible(item, false);
            }
            return;
        }
        if (!item.IsValid)
        {
            material = new ShaderMaterial { Shader = GD.Load<Shader>(ShaderPath) };
            item = RenderingServer.CanvasItemCreate();
            RenderingServer.CanvasItemSetParent(item, parent);
            RenderingServer.CanvasItemSetDrawBehindParent(item, true);
            RenderingServer.CanvasItemSetDrawIndex(item, -1);
            RenderingServer.CanvasItemSetMaterial(item, material.GetRid());
        }
        var map = layout.Map;
        var size = BoardView.CellSize;
        RenderingServer.CanvasItemClear(item);
        RenderingServer.CanvasItemAddRect(
            item,
            new Rect2(-Reach * size, -Reach * size, (map.Columns + 2 * Reach) * size, (map.Rows + 2 * Reach) * size),
            Colors.White);
        var decorConfig = GameConfigFile.Current.Decor;
        var percent = theme.Background.Luminance > 0.5f ? decorConfig.BackgroundLightPercent : decorConfig.BackgroundDarkPercent;
        material.SetShaderParameter("pattern", (int)decor.Background);
        material.SetShaderParameter("colour", theme.Background.Lerp(theme.Outline, percent / 100f));
        material.SetShaderParameter("map_size", new Vector2(map.Columns, map.Rows));
        material.SetShaderParameter("square", size);
        material.SetShaderParameter("margin", decorConfig.BackgroundMarginPercent / 100f);
        material.SetShaderParameter("in_gaps", decor.InGaps);
        material.SetShaderParameter("cut_out", CutOuts(layout, WallTextures.JoinsEdge(decor.Walls, outlined: true)));
    }

    private static ImageTexture CutOuts(BoardLayout layout, bool wallsJoinEdge)
    {
        var image = Image.CreateEmpty(layout.Map.Columns, layout.Map.Rows, false, Image.Format.L8);
        for (var row = 0; wallsJoinEdge && row < layout.Map.Rows; row++)
        {
            for (var column = 0; column < layout.Map.Columns; column++)
            {
                if (layout.IsCutOut(new Cell(row, column)))
                {
                    image.SetPixel(column, row, Colors.White);
                }
            }
        }
        return ImageTexture.CreateFromImage(image);
    }

    public void SetVisible(bool outlined)
    {
        if (item.IsValid)
        {
            RenderingServer.CanvasItemSetVisible(item, outlined && wanted);
        }
    }

    public void Free()
    {
        if (item.IsValid)
        {
            RenderingServer.FreeRid(item);
            item = default;
        }
    }
}
