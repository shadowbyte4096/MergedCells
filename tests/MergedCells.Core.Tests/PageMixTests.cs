namespace MergedCells.Core.Tests;

public class PageMixTests
{
    private static double[] Shares(double position, int pages) =>
        Enumerable.Range(0, pages).Select(page => PageMix.Share(position, page, pages)).ToArray();

    [Fact]
    public void Resting_page_shows_only_its_board()
    {
        Assert.Equal([0, 1, 0], Shares(1, 3));
    }

    [Fact]
    public void Halfway_shows_both_equally()
    {
        Assert.Equal([0.5, 0.5, 0], Shares(0.5, 3));
    }

    [Fact]
    public void Pulling_past_the_first_page_keeps_it_whole()
    {
        Assert.Equal([1, 0, 0], Shares(-0.25, 3));
    }

    [Fact]
    public void Pulling_past_the_last_page_keeps_it_whole()
    {
        Assert.Equal([0, 0, 1], Shares(2.25, 3));
    }

    // At rest a page has a neighbour on each side, and a pull may turn back, so a small pull one way loses neither
    [Theory]
    [InlineData(0.6)]
    [InlineData(1)]
    [InlineData(1.4)]
    public void Both_neighbours_are_kept_through_a_pull(double position)
    {
        Assert.Equal([true, true, true], Enumerable.Range(0, 3).Select(page => PageMix.Keeps(position, page, 3)));
    }

    [Fact]
    public void Page_two_away_is_dropped()
    {
        Assert.False(PageMix.Keeps(2, 0, 3));
    }
}
