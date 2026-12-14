namespace MergedCells.Core.Tests;

public class MenuBoardShapeTests
{
    private static readonly MenuBoardConfig Config = MenuBoardConfigs.With();

    [Fact]
    public void Shape_fills_a_phones_width()
    {
        var shape = MenuBoardShape.For(720, 1616, Config);

        Assert.Equal((10, 72.0), (shape.Columns, shape.SquareSize(720)));
    }

    // The player's place may be at the very top or bottom, so there's a screen's height of board on both sides of it
    [Theory]
    [InlineData(720, 1280)]
    [InlineData(720, 1616)]
    [InlineData(2276, 1280)]
    [InlineData(720, 4000)]
    [InlineData(20000, 1280)]
    public void Shape_covers_the_screen_from_either_players_place(double width, double height)
    {
        var shape = MenuBoardShape.For(width, height, Config);

        Assert.True(shape.LeadRows * shape.SquareSize(width) >= height);
    }

    [Fact]
    public void Very_wide_screen_never_has_more_columns_than_rows()
    {
        var shape = MenuBoardShape.For(20000, 1280, Config);

        Assert.True(shape.Columns <= shape.Rows);
    }
}
