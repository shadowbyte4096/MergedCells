namespace MergedCells.Core.Tests;

public class ShopBoardsTests
{
    [Fact]
    public void Preview_shows_one_of_each_twist()
    {
        var map = ShopBoards.Preview;
        var cells = Enumerable.Range(0, map.Rows).SelectMany(row => Enumerable.Range(0, map.Columns).Select(column => new Cell(row, column)));

        Assert.Equal(
            (1, 1, 1),
            (cells.Count(cell => map.TileAt(cell) == Tile.Wall), cells.Count(cell => map.TileAt(cell) == Tile.Trap), map.Teleporters.Count));
    }

    [Fact]
    public void Preview_is_six_by_six_from_corner_to_corner()
    {
        var map = ShopBoards.Preview;

        Assert.Equal((6, 6, new Cell(0, 0), new Cell(5, 5)), (map.Rows, map.Columns, map.Start, map.End));
    }

    [Fact]
    public void Preview_player_is_on_a_plain_square_off_the_start()
    {
        var map = ShopBoards.Preview;
        var player = ShopBoards.PreviewPlayer;

        Assert.Equal((Tile.None, false, false), (map.TileAt(player), player == map.Start, map.Teleporters.Any(pair => pair.First == player || pair.Second == player)));
    }

    [Fact]
    public void Trail_strip_middle_row_is_one_region_end_to_end()
    {
        var map = ShopBoards.TrailStrip;
        var (from, to) = (ShopBoards.TrailStripFrom, ShopBoards.TrailStripTo);

        Assert.Equal(
            (from.Row, 0, map.Columns - 1, 1),
            (to.Row, from.Column, to.Column, Enumerable.Range(0, map.Columns).Select(column => map.RegionAt(new Cell(from.Row, column))).Distinct().Count()));
    }

    [Fact]
    public void Walls_close_up_has_three_joined_walls_and_fits_four_across()
    {
        var map = ShopBoards.WallsCloseUp;
        var walls = Squares(map).Where(cell => map.TileAt(cell) == Tile.Wall).ToArray();

        Assert.Equal(
            (3, true, true),
            (walls.Length, map.Columns <= 4,
                walls.All(wall => walls.Any(other => Math.Abs(other.Row - wall.Row) + Math.Abs(other.Column - wall.Column) == 1))));
    }

    [Fact]
    public void Walls_board_has_a_trap_beside_a_wall()
    {
        var map = ShopBoards.Walls;

        Assert.Contains(
            Squares(map).Where(cell => map.TileAt(cell) == Tile.Trap),
            trap => Squares(map).Any(cell => map.TileAt(cell) == Tile.Wall && Math.Abs(cell.Row - trap.Row) + Math.Abs(cell.Column - trap.Column) == 1));
    }

    [Fact]
    public void Walls_board_solves()
    {
        Assert.NotNull(Solver.Solve(ShopBoards.Walls).Par);
    }

    [Theory]
    [MemberData(nameof(PlayersOffWalls))]
    public void Players_stand_on_plain_squares(Map map, Cell player)
    {
        Assert.Equal(Tile.None, map.TileAt(player));
    }

    public static TheoryData<Map, Cell> PlayersOffWalls() => new()
    {
        { ShopBoards.WallsCloseUp, ShopBoards.WallsCloseUpPlayer },
        { ShopBoards.Walls, ShopBoards.WallsPlayer },
    };

    private static IEnumerable<Cell> Squares(Map map) =>
        Enumerable.Range(0, map.Rows).SelectMany(row => Enumerable.Range(0, map.Columns).Select(column => new Cell(row, column)));

    [Fact]
    public void Close_up_is_plain_with_the_player_in_the_middle()
    {
        var map = ShopBoards.CloseUp;

        Assert.Equal((3, 3, false, 0, new Cell(1, 1)), (map.Rows, map.Columns, map.HasTiles, map.Teleporters.Count, ShopBoards.CloseUpPlayer));
    }
}
