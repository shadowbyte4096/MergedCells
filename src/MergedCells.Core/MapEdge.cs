namespace MergedCells.Core;

/// <summary>
/// Where a square lies against the map's border: the sides the border runs along, and whether the square is off the map.
/// An off-map square at a corner has the one diagonal that points at the map. The default is a square away from it.
/// </summary>
public readonly record struct EdgePlace(WallSides Borders, bool Outside);

/// <summary>
/// The map's edge, drawn as a wall in the squares just outside the map. The edge's middle is the background and a wall's
/// is not, so where they join one fades into the other across the border.
/// </summary>
public static class MapEdge
{
    public static EdgePlace Place(Map map, Cell cell)
    {
        ArgumentNullException.ThrowIfNull(map);
        if (map.Contains(cell))
        {
            var borders = WallSides.None;
            borders |= cell.Row == 0 ? WallSides.Up : WallSides.None;
            borders |= cell.Column == map.Columns - 1 ? WallSides.Right : WallSides.None;
            borders |= cell.Row == map.Rows - 1 ? WallSides.Down : WallSides.None;
            borders |= cell.Column == 0 ? WallSides.Left : WallSides.None;
            return new EdgePlace(borders, false);
        }
        var above = cell.Row < 0;
        var below = cell.Row >= map.Rows;
        var before = cell.Column < 0;
        var after = cell.Column >= map.Columns;
        var towardsMap = (above, below, before, after) switch
        {
            (true, _, true, _) => WallSides.DownRight,
            (true, _, _, true) => WallSides.DownLeft,
            (_, true, true, _) => WallSides.UpRight,
            (_, true, _, true) => WallSides.UpLeft,
            (true, _, _, _) => WallSides.Down,
            (_, true, _, _) => WallSides.Up,
            (_, _, true, _) => WallSides.Right,
            _ => WallSides.Left,
        };
        return new EdgePlace(towardsMap, true);
    }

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

    /// <summary>
    /// How much of a wall's own middle colour shows at a point, measured from the square's top-left corner in square
    /// units: all of it <paramref name="fade"/> inside the border, half on it, none <paramref name="fade"/> outside.
    /// </summary>
    public static float MiddleShare(EdgePlace place, float x, float y, float fade)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(fade);
        if (place.Borders == WallSides.None)
        {
            return 1;
        }
        var distance = Distance(place.Borders, x, y);
        return Math.Clamp(((place.Outside ? -distance : distance) / fade + 1) / 2, 0, 1);
    }

    private static float Distance(WallSides borders, float x, float y)
    {
        var distance = float.PositiveInfinity;
        if ((borders & WallSides.Up) != 0)
        {
            distance = MathF.Min(distance, y);
        }
        if ((borders & WallSides.Right) != 0)
        {
            distance = MathF.Min(distance, 1 - x);
        }
        if ((borders & WallSides.Down) != 0)
        {
            distance = MathF.Min(distance, 1 - y);
        }
        if ((borders & WallSides.Left) != 0)
        {
            distance = MathF.Min(distance, x);
        }
        return borders switch
        {
            WallSides.UpLeft => ToCorner(x, y),
            WallSides.UpRight => ToCorner(1 - x, y),
            WallSides.DownRight => ToCorner(1 - x, 1 - y),
            WallSides.DownLeft => ToCorner(x, 1 - y),
            _ => distance,
        };
    }

    private static float ToCorner(float across, float down) => MathF.Sqrt(across * across + down * down);
}
