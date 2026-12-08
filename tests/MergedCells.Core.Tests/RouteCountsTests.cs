namespace MergedCells.Core.Tests;

public class RouteCountsTests
{
    [Theory]
    [InlineData(0, "0")]
    [InlineData(999, "999")]
    [InlineData(1000, "999+")]
    [InlineData(long.MaxValue, "999+")]
    public void Text_shows_counts_up_to_999_and_999_plus_above(long count, string text)
    {
        Assert.Equal(text, RouteCounts.Text(count));
    }
}
