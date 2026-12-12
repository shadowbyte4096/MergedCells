namespace MergedCells.Core;

/// <summary>What the sheet offering another hint shows, worked out afresh each time it's asked.</summary>
/// <param name="AdButton">Null when <paramref name="AdLine"/> stands in the button's place.</param>
/// <param name="AdLine">Null when this device has no ads, and so no ad part.</param>
/// <param name="Paid">A hint was paid for and can be shown now.</param>
public sealed record HintOffer(
    string? AdButton, string? AdLine, bool CanWatch, string? Problem, string CoinsButton, string CoinsLine, bool CanBuy, bool Paid)
{
    // ads is null when this device has none
    public static HintOffer Of(AdState? ads, AdOutcome? outcome, long balance, int price, bool paid)
    {
        var (button, line) = ads switch
        {
            null => (null, null),
            AdState.Offline => (null, HintWords.Offline),
            AdState.None => (null, HintWords.NoAds),
            AdState.Ready or AdState.Showing => (HintWords.Watch, HintWords.AboutAds),
            _ => ((string?)HintWords.Fetching, (string?)HintWords.AboutAds),
        };
        var problem = outcome switch
        {
            AdOutcome.ClosedEarly => HintWords.ClosedEarly,
            AdOutcome.Failed => HintWords.Failed,
            _ => null,
        };
        var enough = balance >= price;
        return new HintOffer(
            button,
            line,
            ads == AdState.Ready,
            problem,
            HintWords.Buy(price),
            enough ? ShopWords.Balance(balance) : ShopWords.Short(price - balance),
            enough && ads != AdState.Showing,
            paid && ads != AdState.Showing);
    }
}
