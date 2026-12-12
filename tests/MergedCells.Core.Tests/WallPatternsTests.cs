namespace MergedCells.Core.Tests;

public class WallPatternsTests
{
    [Theory]
    [InlineData(0.125f)]
    [InlineData(0.375f)]
    [InlineData(0.7f)]
    public void Mortar_is_continuous_across_squares(float y)
    {
        Assert.Equal(WallPatterns.Mortar(0f, y), WallPatterns.Mortar(1f, y), 4);
    }

    [Theory]
    [InlineData(0.1f)]
    [InlineData(0.3f)]
    [InlineData(0.8f)]
    public void Mortar_is_continuous_down_squares(float x)
    {
        Assert.Equal(WallPatterns.Mortar(x, 0f), WallPatterns.Mortar(x, 1f), 4);
    }

    [Theory]
    [InlineData(0.25f)]
    [InlineData(0.5f)]
    [InlineData(0.75f)]
    public void Mortar_runs_along_every_course_line(float y)
    {
        Assert.True(WallPatterns.Mortar(0.4f, y) < 0);
    }

    [Fact]
    public void A_brick_s_middle_is_inside_it()
    {
        Assert.True(WallPatterns.Mortar(0.25f, 0.125f) > 0);
    }

    [Fact]
    public void Odd_courses_are_offset_a_quarter()
    {
        Assert.Equal((true, true), (WallPatterns.Mortar(0.25f, 0.375f) < 0, WallPatterns.Mortar(0.25f, 0.125f) > 0));
    }

    [Theory]
    [InlineData(WallSides.Left)]
    [InlineData(WallSides.Right)]
    [InlineData(WallSides.Left | WallSides.Up)]
    public void Boards_run_across_beside_a_side_wall(WallSides walls)
    {
        Assert.True(WallPatterns.AcrossBoards(walls));
    }

    [Theory]
    [InlineData(WallSides.Up)]
    [InlineData(WallSides.Down)]
    public void Boards_run_down_beside_a_wall_above_or_below(WallSides walls)
    {
        Assert.False(WallPatterns.AcrossBoards(walls));
    }

    [Fact]
    public void A_lone_wall_has_across_boards()
    {
        Assert.True(WallPatterns.AcrossBoards(WallSides.None));
    }

    [Theory]
    [InlineData(1f / 3)]
    [InlineData(2f / 3)]
    public void Board_lines_fall_at_thirds(float across)
    {
        Assert.Equal(0f, WallPatterns.BoardLine(WallSides.Left, 0.4f, across), 4);
    }

    [Fact]
    public void Down_boards_turn_the_lines()
    {
        Assert.Equal(0f, WallPatterns.BoardLine(WallSides.Up, 1f / 3, 0.4f), 4);
    }

    [Fact]
    public void Each_board_has_one_end()
    {
        Assert.Equal((0f, true), (WallPatterns.BoardLine(WallSides.Left, 0.2f, 1f / 6), WallPatterns.BoardLine(WallSides.Left, 0.6f, 1f / 6) > 0.05f));
    }

    [Theory]
    [InlineData(WallSides.None, 0.5f, 0.3f)]
    [InlineData(WallSides.Left, 0.05f, 0.5f)]
    [InlineData(WallSides.Up | WallSides.Right, 0.9f, 0.9f)]
    public void Rim_is_ring_zero_of_one(WallSides walls, float x, float y)
    {
        Assert.Equal(WallRings.Distance(walls, x, y, 0.08f, 0.2f, 0, 1), WallPatterns.Rim(walls, x, y, 0.08f, 0.2f));
    }
}
