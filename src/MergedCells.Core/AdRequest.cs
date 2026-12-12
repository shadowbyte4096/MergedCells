namespace MergedCells.Core;

/// <summary>Something for Google's ads library to do, decided by <see cref="RewardedAds"/>.</summary>
public abstract record AdRequest
{
    // Asks whether consent is needed, for a player under the age of consent
    public sealed record CheckConsent : AdRequest;

    public sealed record Start : AdRequest;

    // Tagged as for a player under the age of consent, like every ad
    public sealed record Load(string Unit, string ContentRating) : AdRequest;

    public sealed record Show : AdRequest;

    public sealed record Drop : AdRequest;
}

/// <summary>Google's answers on consent, in its own numbers.</summary>
public enum AdConsentStatus
{
    Unknown = 0,
    NotRequired = 1,
    Required = 2,
    Obtained = 3,
}

public enum AdState
{
    Idle,
    Fetching,
    Ready,
    Showing,
    Offline,
    None,
}

public enum AdOutcome
{
    Earned,
    ClosedEarly,
    Failed,
}
