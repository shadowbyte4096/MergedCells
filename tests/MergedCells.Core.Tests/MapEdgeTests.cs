namespace MergedCells.Core.Tests;

public class MapEdgeTests
{
    private const float Fade = 0.25f;

    private static Map Plain(int rows, int columns)
    {
        var regions = new int[rows, columns];
        for (var row = 0; row < rows; row++)
        {
            for (var column = 0; column < columns; column++)
            {
                regions[row, column] = row * columns + column;
            }
        }
        return Map.Create(regions, new(0, 0), new(rows - 1, columns - 1));
    }

    [Theory]
    [InlineData(3, 4, 8)]
    [InlineData(8, 8, 8)]
    [InlineData(9, 20, 8)]
    [InlineData(1, 5, 2)]
    public void Every_square_round_the_map_belongs_to_one_block(int rows, int columns, int blockSize)
    {
        var map = Plain(rows, columns);
        var blocks = new BoardBlocks(map, blockSize);
        var expected =
            from row in Enumerable.Range(-1, rows + 2)
            from column in Enumerable.Range(-1, columns + 2)
            let cell = new Cell(row, column)
            where !map.Contains(cell)
            select cell;

        var drawn = Enumerable.Range(0, blocks.Count).SelectMany(block => MapEdge.Around(map, blocks.Area(block)));

        Assert.Equal(expected, drawn.OrderBy(cell => cell.Row).ThenBy(cell => cell.Column));
    }

    [Theory]
    [InlineData(1, 1, WallSides.None, false)]
    [InlineData(0, 1, WallSides.Up, false)]
    [InlineData(2, 2, WallSides.Down | WallSides.Right, false)]
    [InlineData(-1, 1, WallSides.Down, true)]
    [InlineData(1, 3, WallSides.Left, true)]
    [InlineData(-1, -1, WallSides.DownRight, true)]
    [InlineData(-1, 3, WallSides.DownLeft, true)]
    [InlineData(3, 3, WallSides.UpLeft, true)]
    [InlineData(3, -1, WallSides.UpRight, true)]
    public void Place_names_the_borders_beside_a_square(int row, int column, WallSides borders, bool outside)
    {
        Assert.Equal(new EdgePlace(borders, outside), MapEdge.Place(Plain(3, 3), new(row, column)));
    }

    [Fact]
    public void Square_of_a_one_row_map_has_a_border_above_and_below()
    {
        Assert.Equal(new EdgePlace(WallSides.Up | WallSides.Down, false), MapEdge.Place(Plain(1, 3), new(0, 1)));
    }

    [Fact]
    public void Square_away_from_the_border_is_all_middle()
    {
        Assert.Equal(1, MapEdge.MiddleShare(default, 0, 0, Fade));
    }

    [Theory]
    [InlineData(WallSides.Up, 0.5f, 0)]
    [InlineData(WallSides.Right, 1, 0.5f)]
    [InlineData(WallSides.Down, 0.5f, 1)]
    [InlineData(WallSides.Left, 0, 0.5f)]
    public void Middle_is_half_shown_on_the_border(WallSides border, float x, float y)
    {
        Assert.Equal(0.5f, MapEdge.MiddleShare(new(border, false), x, y, Fade));
    }

    [Theory]
    [InlineData(WallSides.Up, 0.5f, Fade)]
    [InlineData(WallSides.Right, 1 - Fade, 0.5f)]
    [InlineData(WallSides.Down, 0.5f, 1 - Fade)]
    [InlineData(WallSides.Left, Fade, 0.5f)]
    public void Middle_is_full_the_fade_inside_the_border(WallSides border, float x, float y)
    {
        Assert.Equal(1, MapEdge.MiddleShare(new(border, false), x, y, Fade));
    }

    [Theory]
    [InlineData(WallSides.Up, 0.5f, Fade)]
    [InlineData(WallSides.Right, 1 - Fade, 0.5f)]
    [InlineData(WallSides.Down, 0.5f, 1 - Fade)]
    [InlineData(WallSides.Left, Fade, 0.5f)]
    [InlineData(WallSides.UpLeft, Fade, 0)]
    [InlineData(WallSides.UpRight, 1 - Fade, 0)]
    [InlineData(WallSides.DownRight, 1 - Fade, 1)]
    [InlineData(WallSides.DownLeft, Fade, 1)]
    public void Middle_is_gone_the_fade_outside_the_border(WallSides border, float x, float y)
    {
        Assert.Equal(0, MapEdge.MiddleShare(new(border, true), x, y, Fade));
    }

    [Theory]
    [InlineData(WallSides.UpLeft, 0, 0)]
    [InlineData(WallSides.UpRight, 1, 0)]
    [InlineData(WallSides.DownRight, 1, 1)]
    [InlineData(WallSides.DownLeft, 0, 1)]
    public void Outside_corner_square_is_half_middle_at_the_maps_corner(WallSides border, float x, float y)
    {
        Assert.Equal(0.5f, MapEdge.MiddleShare(new(border, true), x, y, Fade));
    }

    [Theory]
    [InlineData(0.05f)]
    [InlineData(0.2f)]
    [InlineData(0.6f)]
    public void Outside_squares_agree_along_the_line_they_share(float up)
    {
        var corner = MapEdge.MiddleShare(new(WallSides.DownRight, true), 1, 1 - up, Fade);
        var beside = MapEdge.MiddleShare(new(WallSides.Down, true), 0, 1 - up, Fade);

        Assert.Equal(corner, beside, tolerance: 1e-5f);
    }

    [Theory]
    [InlineData(0.05f)]
    [InlineData(0.2f)]
    [InlineData(0.6f)]
    public void Border_squares_agree_along_the_line_they_share(float down)
    {
        var corner = MapEdge.MiddleShare(new(WallSides.Up | WallSides.Left, false), 1, down, Fade);
        var beside = MapEdge.MiddleShare(new(WallSides.Up, false), 0, down, Fade);

        Assert.Equal(corner, beside, tolerance: 1e-5f);
    }
}
