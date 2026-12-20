namespace MergedCells.Core;

/// <summary>
/// Floor drawn as one shape: what a region's walls leave of it or, when <paramref name="FillsRoom"/> is set, the whole of a
/// room with one section in it, which is drawn right up to the walls and the map's edge.
/// </summary>
/// <param name="Region">The region's index in <see cref="Map.Rectangles"/>.</param>
/// <param name="Bounds">The smallest rectangle round the piece, with the region's ID.</param>
/// <param name="Cells">The piece's squares. The end is never among a filled room's.</param>
/// <param name="FillsRoom">Whether the piece is the only section in its room, the end aside.</param>
/// <param name="HoldsEnd">Whether a filled room has the end in it.</param>
/// <param name="BorderWalls">
/// The walls on the map's border that run on from a filled room. Walls drawn apart from the map's edge leave a gap along
/// it, which the floor shows through.
/// </param>
public sealed record FloorPiece(
    int Region, Rectangle Bounds, IReadOnlyList<Cell> Cells, bool FillsRoom, bool HoldsEnd, IReadOnlyList<Cell> BorderWalls)
{
    public bool IsRectangle => Cells.Count == Bounds.Rows * Bounds.Columns;
}

/// <summary>
/// How a map's floor and walls are drawn, worked out once per map. The region a wall square belongs to makes no
/// difference in play, so it makes none here: walls are left out of the floor, and each room, a stretch of floor closed
/// in by walls and the map's border, is drawn by how many sections it has. Rooms that touch at a corner count together, as
/// the walls there leave a gap that one's floor would show through into the other.
/// </summary>
public sealed class BoardLayout
{
    private static readonly Direction[] Directions = Enum.GetValues<Direction>();

    private readonly bool[] cutOut;

    public BoardLayout(Map map)
    {
        ArgumentNullException.ThrowIfNull(map);
        Map = map;
        cutOut = new bool[map.Rows * map.Columns];
        foreach (var wall in Flood(Squares().Where(IsBorderWall), IsWall))
        {
            cutOut[IndexOf(wall)] = true;
        }
        Pieces = FindPieces();
    }

    public Map Map { get; }

    /// <summary>
    /// In reading order of each piece's first square, so a ring comes before whatever lies inside it. Without walls they
    /// are <see cref="Map.Rectangles"/>, unless the whole map is one section.
    /// </summary>
    public IReadOnlyList<FloorPiece> Pieces { get; }

    /// <summary>
    /// Whether a square is part of the map's surroundings: off the map, or a wall joined to the border by walls.
    /// </summary>
    public bool IsCutOut(Cell cell) => !Map.Contains(cell) || cutOut[IndexOf(cell)];

    private IReadOnlyList<FloorPiece> FindPieces()
    {
        var indices = new Dictionary<int, int>();
        for (var index = 0; index < Map.Rectangles.Count; index++)
        {
            indices[Map.Rectangles[index].Id] = index;
        }
        var pieces = new List<FloorPiece>();
        var placed = new bool[cutOut.Length];
        var filled = new Dictionary<Cell, bool>();
        // Its gap and outline are drawn only over the room it's in, so a floor mustn't reach it from another
        var endRoom = Flood([Map.End], cell => !IsWall(cell)).ToHashSet();
        var endIsCornered = Corners(Map.End).Any(cell => !IsWall(cell) && !endRoom.Contains(cell));
        foreach (var first in Squares().Where(cell => !IsWall(cell)))
        {
            if (placed[IndexOf(first)])
            {
                continue;
            }
            if (!filled.ContainsKey(first))
            {
                var found = Flood([first], cell => !IsWall(cell), cell => Beside(cell).Concat(Corners(cell)));
                var isFilled = found.Where(cell => cell != Map.End).Select(Map.RegionAt).Distinct().Count() == 1
                    && !(endIsCornered && found.Contains(Map.End));
                foreach (var cell in found)
                {
                    filled[cell] = isFilled;
                }
            }
            var region = Map.RegionAt(first);
            var fillsRoom = filled[first] && first != Map.End;
            var cells = Flood([first], cell => !IsWall(cell) && (fillsRoom || Map.RegionAt(cell) == region));
            var holdsEnd = fillsRoom && cells.Remove(Map.End);
            foreach (var cell in cells)
            {
                placed[IndexOf(cell)] = true;
            }
            var borderWalls = fillsRoom
                ? Flood(cells.SelectMany(Beside).Where(IsBorderWall), IsBorderWall)
                : [];
            pieces.Add(new FloorPiece(indices[region], Around(region, cells), cells, fillsRoom, holdsEnd, borderWalls));
        }
        return pieces.AsReadOnly();
    }

    // The squares reached from the given ones by steps (to the sides unless given) through squares that pass, the given ones
    // included
    private List<Cell> Flood(IEnumerable<Cell> from, Func<Cell, bool> passes, Func<Cell, IEnumerable<Cell>>? steps = null)
    {
        steps ??= Beside;
        var found = new List<Cell>();
        var seen = new HashSet<Cell>();
        void Add(Cell cell)
        {
            if (seen.Add(cell))
            {
                found.Add(cell);
            }
        }
        foreach (var cell in from)
        {
            Add(cell);
        }
        for (var next = 0; next < found.Count; next++)
        {
            foreach (var cell in steps(found[next]).Where(passes))
            {
                Add(cell);
            }
        }
        return found;
    }

    private IEnumerable<Cell> Beside(Cell cell) => Directions.Select(cell.Step).Where(Map.Contains);

    private IEnumerable<Cell> Corners(Cell cell) =>
        from rows in new[] { Direction.Up, Direction.Down }
        from columns in new[] { Direction.Left, Direction.Right }
        let corner = cell.Step(rows).Step(columns)
        where Map.Contains(corner)
        select corner;

    private IEnumerable<Cell> Squares() =>
        from row in Enumerable.Range(0, Map.Rows)
        from column in Enumerable.Range(0, Map.Columns)
        select new Cell(row, column);

    private static Rectangle Around(int region, List<Cell> cells)
    {
        var top = cells.Min(cell => cell.Row);
        var left = cells.Min(cell => cell.Column);
        return new Rectangle(region, new(top, left), cells.Max(cell => cell.Row) - top + 1, cells.Max(cell => cell.Column) - left + 1);
    }

    private bool IsWall(Cell cell) => Map.TileAt(cell) == Tile.Wall;

    private bool IsBorderWall(Cell cell) =>
        IsWall(cell) && (cell.Row == 0 || cell.Column == 0 || cell.Row == Map.Rows - 1 || cell.Column == Map.Columns - 1);

    private int IndexOf(Cell cell) => cell.Row * Map.Columns + cell.Column;
}
