namespace MergedCells.Core;

/// <summary>The map's edge, drawn as a wall in the squares just outside the map.</summary>
public static class MapEdge
{
    /// <summary>The off-map squares beside an area's squares, corners included: every one belongs to a single block.</summary>
    public static IEnumerable<Cell> Around(Map map, CellRange area)
    {
        ArgumentNullException.ThrowIfNull(map);
        var top = area.Top == 0 ? -1 : area.Top;
        var bottom = area.Bottom == map.Rows - 1 ? map.Rows : area.Bottom;
        var left = area.Left == 0 ? -1 : area.Left;
        var right = area.Right == map.Columns - 1 ? map.Columns : area.Right;
        for (var row = top; row <= bottom; row++)
        {
            for (var column = left; column <= right; column++)
            {
                var cell = new Cell(row, column);
                if (!map.Contains(cell))
                {
                    yield return cell;
                }
            }
        }
    }
}
