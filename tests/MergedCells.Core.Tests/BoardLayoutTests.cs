using static MergedCells.Core.Tests.TestMaps;

namespace MergedCells.Core.Tests;

public class BoardLayoutTests
{
    // '#' is a wall, in the region of the same square in the region grid. The end is the region Z's square
    private static BoardLayout Layout(string[] regions, string[] tiles, Cell start, Cell end)
    {
        var walls =
            from row in Enumerable.Range(0, tiles.Length)
            from column in Enumerable.Range(0, tiles[0].Length)
            where tiles[row][column] == '#'
            select (row, column);
        return new BoardLayout(Map.Create(Grid(regions), start, end, Walls(tiles.Length, tiles[0].Length, [.. walls])));
    }

    // A one-section room on the left and a two-section room with the end on the right
    private static BoardLayout TwoRooms() => Layout(
        ["AAABBZ", "AAABBC", "AAABBC"],
        ["..#...", "..#...", "..#..."],
        new(0, 0),
        new(0, 5));

    // One section all round the end, with a wall against the top border and a pillar
    private static BoardLayout OneFloor() => Layout(
        ["AAAAA", "AAAAA", "AAAAA", "AAAAZ"],
        ["..#..", "..#..", "#....", "..#.."],
        new(0, 0),
        new(3, 4));

    private static FloorPiece PieceWith(BoardLayout layout, Cell cell) => layout.Pieces.Single(piece => piece.Cells.Contains(cell));

    [Fact]
    public void Map_without_walls_has_its_regions_as_pieces()
    {
        var map = Sketch();

        Assert.Equal(map.Rectangles, new BoardLayout(map).Pieces.Select(piece => piece.Bounds));
    }

    [Fact]
    public void Every_open_square_is_in_one_piece()
    {
        var layout = TwoRooms();
        var open =
            from row in Enumerable.Range(0, layout.Map.Rows)
            from column in Enumerable.Range(0, layout.Map.Columns)
            let cell = new Cell(row, column)
            where layout.Map.TileAt(cell) != Tile.Wall
            select cell;

        Assert.Equal(open, layout.Pieces.SelectMany(piece => piece.Cells).OrderBy(cell => cell.Row).ThenBy(cell => cell.Column));
    }

    [Fact]
    public void Region_cut_in_two_by_a_wall_is_two_pieces()
    {
        var layout = Layout(["AAAB", "CCCZ"], [".#..", "...."], new(0, 0), new(1, 3));

        Assert.Equal(2, layout.Pieces.Count(piece => piece.Region == 0));
    }

    [Fact]
    public void Wall_in_a_regions_corner_leaves_a_piece_that_is_not_a_rectangle()
    {
        var layout = Layout(["AAB", "AAZ"], ["...", "#.."], new(0, 0), new(1, 2));

        Assert.False(PieceWith(layout, new(0, 0)).IsRectangle);
    }

    [Fact]
    public void Room_of_one_section_is_filled()
    {
        Assert.True(PieceWith(TwoRooms(), new(1, 1)).FillsRoom);
    }

    [Fact]
    public void Room_of_several_sections_is_not_filled()
    {
        Assert.False(PieceWith(TwoRooms(), new(1, 3)).FillsRoom);
    }

    [Fact]
    public void End_does_not_count_as_a_section()
    {
        Assert.True(PieceWith(OneFloor(), new(0, 0)).FillsRoom);
    }

    [Fact]
    public void End_is_a_piece_of_its_own()
    {
        Assert.Equal([new Cell(3, 4)], PieceWith(OneFloor(), new(3, 4)).Cells);
    }

    [Fact]
    public void Filled_room_with_the_end_in_it_holds_the_end()
    {
        Assert.True(PieceWith(OneFloor(), new(0, 0)).HoldsEnd);
    }

    [Fact]
    public void Filled_room_away_from_the_end_does_not_hold_it()
    {
        Assert.False(PieceWith(TwoRooms(), new(0, 0)).HoldsEnd);
    }

    [Fact]
    public void Room_of_nothing_but_the_end_is_not_filled()
    {
        var layout = Layout(["AAAB", "AAAZ"], ["...#", "..#."], new(0, 0), new(1, 3));

        Assert.False(PieceWith(layout, new(1, 3)).FillsRoom);
    }

    // Walls that meet only at a corner leave a gap there, which a filled floor would spill through into the other room
    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    public void Rooms_of_two_sections_that_touch_at_a_corner_are_not_filled(int row, int column)
    {
        var layout = Layout(["AAB", "BBB", "BBZ"], [".#.", "#..", "..."], new(0, 0), new(2, 2));

        Assert.False(PieceWith(layout, new(row, column)).FillsRoom);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    public void Rooms_of_one_section_that_touch_at_a_corner_are_filled(int row, int column)
    {
        var layout = Layout(["AAA", "AAA", "AAZ"], [".#.", "#..", "..."], new(0, 0), new(2, 2));

        Assert.True(PieceWith(layout, new(row, column)).FillsRoom);
    }

    [Fact]
    public void Room_that_touches_the_end_only_at_a_corner_is_not_filled()
    {
        var layout = Layout(["AAA", "AZA", "AAA"], [".#.", "#..", "..."], new(0, 0), new(1, 1));

        Assert.False(PieceWith(layout, new(0, 0)).FillsRoom);
    }

    [Fact]
    public void Room_round_walls_that_touch_at_a_corner_is_filled()
    {
        var layout = Layout(["AAAA", "AAAA", "AAAA", "AAAZ"], ["....", ".#..", "..#.", "...."], new(0, 0), new(3, 3));

        Assert.True(PieceWith(layout, new(0, 0)).FillsRoom);
    }

    [Fact]
    public void Filled_room_lists_the_border_walls_that_run_on_from_it()
    {
        Assert.Equal([new Cell(0, 2), new Cell(2, 0), new Cell(3, 2)], PieceWith(OneFloor(), new(0, 0)).BorderWalls.OrderBy(cell => cell.Row));
    }

    [Fact]
    public void Border_walls_are_followed_past_the_ones_beside_the_room()
    {
        var layout = Layout(["AAAA", "AAAA", "AAAZ"], [".###", ".###", "...."], new(0, 0), new(2, 3));

        Assert.Contains(new Cell(0, 2), PieceWith(layout, new(0, 0)).BorderWalls);
    }

    [Fact]
    public void Room_that_is_not_filled_lists_no_border_walls()
    {
        var layout = Layout(["AAAB", "AAAZ"], [".##.", "...."], new(0, 0), new(1, 3));

        Assert.Empty(PieceWith(layout, new(0, 0)).BorderWalls);
    }

    [Theory]
    [InlineData(0, 2)]
    [InlineData(1, 2)]
    [InlineData(2, 0)]
    [InlineData(-1, 1)]
    public void Border_walls_those_joined_to_them_and_the_outside_are_cut_out(int row, int column)
    {
        Assert.True(OneFloor().IsCutOut(new(row, column)));
    }

    [Fact]
    public void Wall_away_from_the_border_is_not_cut_out()
    {
        var layout = Layout(["AAA", "AAA", "AAZ"], ["...", ".#.", "..."], new(0, 0), new(2, 2));

        Assert.False(layout.IsCutOut(new(1, 1)));
    }

    [Fact]
    public void Wall_touching_a_border_wall_only_at_a_corner_is_not_cut_out()
    {
        var layout = Layout(["AAAA", "AAAA", "AAAA", "AAAZ"], ["..#.", ".#..", "....", "...."], new(0, 0), new(3, 3));

        Assert.False(layout.IsCutOut(new(1, 1)));
    }

    [Fact]
    public void Open_border_square_is_not_cut_out()
    {
        Assert.False(OneFloor().IsCutOut(new(0, 0)));
    }
}
