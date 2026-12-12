namespace MergedCells.Core;

/// <summary>
/// The shop's small boards: <see cref="Preview"/>, which shows a theme on every board piece (a wall, a trap, a
/// teleporter pair, the end and the start), <see cref="CloseUp"/>, a plain 3×3 that shows a look up close, and the
/// boards for trails and wall styles (chunk 28b).
/// </summary>
public static class ShopBoards
{
    public static Map Preview { get; } = Map.Create(
        new[,]
        {
            { 1, 1, 1, 2, 3, 3 },
            { 4, 5, 5, 2, 3, 3 },
            { 4, 5, 5, 2, 6, 7 },
            { 4, 8, 8, 8, 6, 7 },
            { 9, 9, 10, 10, 6, 7 },
            { 11, 11, 10, 10, 12, 13 },
        },
        new Cell(0, 0),
        new Cell(5, 5),
        Tiles(6, (new Cell(0, 1), Tile.Wall), (new Cell(2, 2), Tile.Trap)),
        [new TeleporterPair(new Cell(1, 4), new Cell(4, 1))]);

    public static Cell PreviewPlayer { get; } = new(3, 3);

    public static Map CloseUp { get; } = Map.Create(
        new[,]
        {
            { 1, 1, 2 },
            { 3, 4, 2 },
            { 3, 5, 6 },
        },
        new Cell(0, 0),
        new Cell(2, 2));

    public static Cell CloseUpPlayer { get; } = new(1, 1);

    /// <summary>A trail's board (chunk 28b): a middle row that's one strip, slid along from end to end.</summary>
    public static Map TrailStrip { get; } = Map.Create(
        new[,]
        {
            { 1, 1, 2, 2 },
            { 3, 3, 3, 3 },
            { 4, 5, 5, 6 },
        },
        new Cell(0, 0),
        new Cell(2, 3));

    public static Cell TrailStripFrom { get; } = new(1, 0);

    public static Cell TrailStripTo { get; } = new(1, 3);

    /// <summary>A wall style's row: an L of three walls, four squares across so its gaps still show at row size.</summary>
    public static Map WallsCloseUp { get; } = Map.Create(
        new[,]
        {
            { 1, 1, 1, 2 },
            { 3, 4, 4, 2 },
            { 3, 5, 6, 7 },
            { 8, 8, 9, 10 },
        },
        new Cell(0, 0),
        new Cell(3, 3),
        Tiles(4, (new Cell(1, 1), Tile.Wall), (new Cell(1, 2), Tile.Wall), (new Cell(2, 2), Tile.Wall)));

    public static Cell WallsCloseUpPlayer { get; } = new(3, 1);

    /// <summary>A wall style's sheet: an L, a 2×2 block, a lone wall and a trap beside the L, on the preview's regions.</summary>
    public static Map Walls { get; } = Map.Create(
        new[,]
        {
            { 1, 1, 1, 2, 3, 3 },
            { 4, 5, 5, 2, 3, 3 },
            { 4, 5, 5, 2, 6, 7 },
            { 4, 8, 8, 8, 6, 7 },
            { 9, 9, 10, 10, 6, 7 },
            { 11, 11, 10, 10, 12, 13 },
        },
        new Cell(0, 0),
        new Cell(5, 5),
        Tiles(
            6,
            (new Cell(1, 0), Tile.Wall), (new Cell(1, 1), Tile.Wall), (new Cell(1, 2), Tile.Wall), (new Cell(2, 2), Tile.Wall),
            (new Cell(3, 4), Tile.Wall), (new Cell(3, 5), Tile.Wall), (new Cell(4, 4), Tile.Wall), (new Cell(4, 5), Tile.Wall),
            (new Cell(5, 1), Tile.Wall), (new Cell(2, 1), Tile.Trap)));

    public static Cell WallsPlayer { get; } = new(3, 2);

    private static Tile[,] Tiles(int side, params (Cell Cell, Tile Tile)[] placed)
    {
        var tiles = new Tile[side, side];
        foreach (var (cell, tile) in placed)
        {
            tiles[cell.Row, cell.Column] = tile;
        }
        return tiles;
    }
}
