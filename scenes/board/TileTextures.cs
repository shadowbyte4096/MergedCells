using System.Linq;
using Godot;
using MergedCells.Core;

namespace MergedCells;

// The baked pictures of one theme and wall style's tiles and map edge, and its teleporter letters. Boards share them,
// because baking them is the slow part of a board's first drawing: through For, or the menus' boards and the shop's previews their own sets. One
// whose sizes can't be drawn is null, with an error in the log
internal sealed class TileTextures
{
    private readonly BoardTheme letterTheme;
    private TeleporterGlyphs letters;

    // The set the last board used, kept so the next level in the same theme and wall style bakes only what's new to it. Only
    // one, so trying themes on in the shop doesn't pile pictures up
    private static (BoardTheme Theme, WallStyle Style, TileTextures Tiles) latest;

    public static TileTextures For(BoardTheme theme, WallStyle style)
    {
        if (latest.Theme != theme || latest.Style != style)
        {
            latest = (theme, style, new TileTextures(theme, style));
        }
        return latest.Tiles;
    }

    // wallSide: pixels per wall square, smaller for boards only ever shown small
    public TileTextures(BoardTheme theme, WallStyle style, int wallSide = WallTextures.OutlinedSide)
    {
        if (theme.WallRings < 1)
        {
            GD.PushError($"The board theme has {theme.WallRings} wall rings; it needs at least 1.");
        }
        else
        {
            Walls = new WallTextures(theme, style, wallSide);
        }
        if (theme.StickyStripes < 1)
        {
            GD.PushError($"The board theme has {theme.StickyStripes} sticky stripes; it needs at least 1.");
        }
        else
        {
            Sticky = new StickyTextures(theme);
        }
        if (!AllPositive(theme.TrapSizeFraction, theme.TrapStrokeFraction, theme.TrapFlatSizeFraction, theme.TrapFlatStrokeFraction))
        {
            GD.PushError(
                $"The board theme's trap sizes ({theme.TrapSizeFraction}, {theme.TrapFlatSizeFraction}) and strokes "
                + $"({theme.TrapStrokeFraction}, {theme.TrapFlatStrokeFraction}) must all be positive and finite.");
        }
        else
        {
            Traps = new TrapTextures(theme);
        }
        if (theme.TeleporterFont is not FontFile)
        {
            GD.PushError("The board theme's teleporter font must be set to a font file.");
        }
        else if (!AllPositive(theme.TeleporterLetterFraction, theme.TeleporterFlatLetterFraction))
        {
            GD.PushError(
                $"The board theme's teleporter letter sizes ({theme.TeleporterLetterFraction}, {theme.TeleporterFlatLetterFraction}) "
                + "must be positive and finite.");
        }
        else
        {
            letterTheme = theme;
        }
    }

    public WallTextures Walls { get; }

    public StickyTextures Sticky { get; }

    public TrapTextures Traps { get; }

    // Made when a letter is first drawn: it copies the font, which takes longer than everything else here
    public TeleporterGlyphs Letters => letters ??= letterTheme is null ? null : new TeleporterGlyphs(letterTheme);

    // Makes one thing the map needs and this doesn't have, the letters or an outlined edge, wall or trap picture; false
    // once it has them all
    public bool WarmNext(BoardLayout layout)
    {
        var map = layout.Map;
        if (map.Teleporters.Count > 0 && letters is null && Letters is not null)
        {
            return true;
        }
        foreach (var cell in MapEdge.Around(map, new CellRange(0, 0, map.Rows - 1, map.Columns - 1)))
        {
            if (Walls?.Warm(layout, cell) ?? false)
            {
                return true;
            }
        }
        if (!map.HasTiles)
        {
            return false;
        }
        for (var row = 0; row < map.Rows; row++)
        {
            for (var column = 0; column < map.Columns; column++)
            {
                var cell = new Cell(row, column);
                var baked = map.TileAt(cell) switch
                {
                    Tile.Wall => Walls?.Warm(layout, cell) ?? false,
                    Tile.Trap => Traps?.Warm() ?? false,
                    _ => false,
                };
                if (baked)
                {
                    return true;
                }
            }
        }
        return false;
    }

    private static bool AllPositive(params float[] values) => values.All(value => float.IsFinite(value) && value > 0);
}
