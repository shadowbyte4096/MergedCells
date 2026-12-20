using System.Text.RegularExpressions;

namespace MergedCells.Core;

/// <summary>The config's <c>ads</c> group: AdMob's IDs for the game, and how an ad is fetched and kept.</summary>
public sealed partial record AdsConfig
{
    // Google's own rewarded ad for testing: tapping one's own live ads can get an AdMob account suspended
    public const string TestUnit = "ca-app-pub-3940256099942544/5224354917";

    // Put in Android's manifest by addons/MergedCellsAds
    public required string App { get; init; }

    public required string HintUnit { get; init; }

    // Off while AdMob hasn't approved the account: release builds then offer only coins for a hint
    public required bool Live { get; init; }

    // The most grown-up ads allowed, in Google's letters
    public required string ContentRating { get; init; }

    // How long the player waits for an ad before being told there are none
    public required double WaitSeconds { get; init; }

    // Google's ads expire after an hour
    public required int FreshMinutes { get; init; }

    // The CI's playtest builds are release exports, so only their name gives them away. Null: no ads
    public string? UnitFor(bool isDebug, string build) =>
        isDebug || build.StartsWith("playtest", StringComparison.Ordinal) ? TestUnit : Live ? HintUnit : null;

    public void CheckRanges()
    {
        if (!AppId().IsMatch(App))
        {
            throw new ArgumentOutOfRangeException("ads.app", App, "Must be an AdMob app ID: ca-app-pub-, digits, ~ and digits.");
        }
        if (!UnitId().IsMatch(HintUnit))
        {
            throw new ArgumentOutOfRangeException("ads.hintUnit", HintUnit, "Must be an AdMob ad unit ID: ca-app-pub-, digits, / and digits.");
        }
        if (ContentRating is not ("G" or "PG" or "T" or "MA"))
        {
            throw new ArgumentOutOfRangeException("ads.contentRating", ContentRating, "Must be G, PG, T or MA.");
        }
        if (!(WaitSeconds is > 0 and <= 60))
        {
            throw new ArgumentOutOfRangeException("ads.waitSeconds", WaitSeconds, "Must be above 0, at most 60.");
        }
        if (FreshMinutes is < 1 or > 59)
        {
            throw new ArgumentOutOfRangeException("ads.freshMinutes", FreshMinutes, "Must be 1 to 59.");
        }
    }

    [GeneratedRegex(@"\Aca-app-pub-[0-9]+~[0-9]+\z")]
    private static partial Regex AppId();

    [GeneratedRegex(@"\Aca-app-pub-[0-9]+/[0-9]+\z")]
    private static partial Regex UnitId();
}
