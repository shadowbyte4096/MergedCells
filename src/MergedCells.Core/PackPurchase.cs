namespace MergedCells.Core;

public enum PackPaymentState
{
    // Google gave a state this build doesn't know
    Unknown,
    Paid,
    // Started and not paid yet: cash at a shop, or a slow card
    Pending,
}

/// <summary>
/// One purchase as Google Play reports it. The token is Google's receipt code: one purchase keeps one token for good, so
/// it's what says a pack has already been added.
/// </summary>
public sealed record PackPurchase(string Token, IReadOnlyList<string> Products, PackPaymentState State, int Quantity);

/// <summary>The answers from Google's billing library that the rules tell apart. Any other code is a plain failure.</summary>
public static class BillingCode
{
    public const int NotSupported = -2;
    public const int Disconnected = -1;
    public const int Ok = 0;
    public const int Cancelled = 1;
    public const int Unavailable = 3;
    public const int DeveloperError = 5;
    public const int AlreadyOwned = 7;
}
