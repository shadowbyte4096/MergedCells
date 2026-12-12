namespace MergedCells.Core.Tests;

public class PackWordsTests
{
    [Theory]
    [InlineData(1, "1 coin")]
    [InlineData(1500, "1,500 coins")]
    public void Amount_names_the_coins(int coins, string expected)
    {
        Assert.Equal(expected, PackWords.Amount(coins));
    }

    [Theory]
    [InlineData(1, "Added 1 coin.")]
    [InlineData(1500, "Added 1,500 coins.")]
    public void Added_says_how_many(long coins, string expected)
    {
        Assert.Equal(expected, PackWords.Added(coins));
    }

    [Fact]
    public void Buy_shows_google_s_price_as_it_came()
    {
        Assert.Equal("Buy · £1.99", PackWords.Buy("£1.99"));
    }
}
