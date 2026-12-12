namespace MergedCells.Core;

/// <summary>The words for getting another hint, in one place so they can be translated later.</summary>
public static class HintWords
{
    public const string Title = "Out of free hints";

    public const string Why = "This chapter's free hints are used up.";

    public const string Watch = "Watch an ad · 1 hint";

    public const string Fetching = "Getting an ad…";

    public const string AboutAds = "Ads come from Google and aren't personalised.";

    public const string Offline = "You need to be online to watch an ad.";

    public const string NoAds = "No ads available right now.";

    public const string ClosedEarly = "The ad was closed early, so there's no hint.";

    public const string Failed = "The ad couldn't be shown.";

    public static string Buy(long price) => $"{PackWords.Amount(price)} · 1 hint";
}
