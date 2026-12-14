namespace MergedCells.Core;

/// <summary>Which twists a chapter's levels use, each when any of its levels has it, so its menu board can show the same.</summary>
public sealed record ChapterTwists(bool Irregular, bool Walls, bool Traps, bool Teleporters)
{
    public static ChapterTwists Of(IEnumerable<Level> levels)
    {
        ArgumentNullException.ThrowIfNull(levels);
        var maps = levels.Select(level => level.Map).ToArray();
        return new ChapterTwists(
            maps.Any(map => map.Rectangles.Any(region => !map.IsRectangle(region.Id))),
            maps.Any(map => Has(map, Tile.Wall)),
            maps.Any(map => Has(map, Tile.Trap)),
            maps.Any(map => map.Teleporters.Count > 0));
    }

    private static bool Has(Map map, Tile tile)
    {
        for (var row = 0; row < map.Rows; row++)
        {
            for (var column = 0; column < map.Columns; column++)
            {
                if (map.TileAt(new Cell(row, column)) == tile)
                {
                    return true;
                }
            }
        }
        return false;
    }
}
