using AutoFixture.Xunit3;

namespace MergedCells.Core.Tests;

public class HintOfferTests
{
    private const int Price = 200;

    private static HintOffer Offer(AdState? ads = null, AdOutcome? outcome = null, long balance = Price, bool paid = false) =>
        HintOffer.Of(ads, outcome, balance, Price, paid);

    [Fact]
    public void Without_ads_there_is_no_ad_part()
    {
        Assert.Equal((null, null, false), (Offer().AdButton, Offer().AdLine, Offer().CanWatch));
    }

    [Theory]
    [InlineData(AdState.Idle, "Getting an ad…", "Ads come from Google and aren't personalised.", false)]
    [InlineData(AdState.Fetching, "Getting an ad…", "Ads come from Google and aren't personalised.", false)]
    [InlineData(AdState.Ready, "Watch an ad · 1 hint", "Ads come from Google and aren't personalised.", true)]
    [InlineData(AdState.Showing, "Watch an ad · 1 hint", "Ads come from Google and aren't personalised.", false)]
    [InlineData(AdState.Offline, null, "You need to be online to watch an ad.", false)]
    [InlineData(AdState.None, null, "No ads available right now.", false)]
    public void Ad_part_follows_the_ad(AdState ads, string? button, string line, bool canWatch)
    {
        var offer = Offer(ads);

        Assert.Equal((button, line, canWatch), (offer.AdButton, offer.AdLine, offer.CanWatch));
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData(AdOutcome.Earned, null)]
    [InlineData(AdOutcome.ClosedEarly, "The ad was closed early, so there's no hint.")]
    [InlineData(AdOutcome.Failed, "The ad couldn't be shown.")]
    public void Problem_says_how_the_last_ad_went(AdOutcome? outcome, string? problem)
    {
        Assert.Equal(problem, Offer(AdState.Fetching, outcome).Problem);
    }

    [Fact]
    public void Coins_button_names_the_price()
    {
        Assert.Equal("200 coins · 1 hint", Offer().CoinsButton);
    }

    [Theory]
    [InlineData(Price, "You have 200 coins")]
    [InlineData(1240, "You have 1,240 coins")]
    public void Enough_coins_can_buy_and_shows_the_balance(long balance, string line)
    {
        Assert.Equal((true, line), (Offer(balance: balance).CanBuy, Offer(balance: balance).CoinsLine));
    }

    [Theory]
    [InlineData(180, "You need 20 more coins")]
    [InlineData(Price - 1, "You need 1 more coin")]
    public void Too_few_coins_cannot_buy_and_says_how_many_more(long balance, string line)
    {
        Assert.Equal((false, line), (Offer(balance: balance).CanBuy, Offer(balance: balance).CoinsLine));
    }

    [Fact]
    public void Nothing_can_be_bought_under_a_shown_ad()
    {
        Assert.False(Offer(AdState.Showing).CanBuy);
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData(AdState.Idle, true)]
    [InlineData(AdState.Showing, false)]
    public void Paid_waits_until_the_ad_has_closed(AdState? ads, bool expected)
    {
        Assert.Equal(expected, Offer(ads, paid: true).Paid);
    }

    [Theory]
    [AutoData]
    public void Same_state_gives_an_equal_offer(long balance)
    {
        Assert.Equal(Offer(AdState.Ready, balance: balance), Offer(AdState.Ready, balance: balance));
    }
}
