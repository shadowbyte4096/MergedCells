namespace MergedCells.Core;

/// <summary>The words for buying coins, in one place so they can be translated later.</summary>
public static class PackWords
{
    public const string Section = "Coins";

    public const string Checking = "Checking prices…";

    public const string CannotReach = "Can't reach Google Play right now.";

    public const string Restore = "Restore purchases";

    public const string NothingToRestore = "Nothing to restore. Packs you've bought have already been added.";

    public const string Waiting = "Waiting for payment";

    public const string WaitingNotice = "The coins arrive once your payment goes through.";

    public const string Failed = "Google Play couldn't finish the purchase.";

    public const string NotSaved = "The coins couldn't be saved. They'll be added next time the game can save.";

    public const string Terms =
        "Paid through Google Play. Coins are kept on this device only: uninstalling the game loses them. "
        + "If you're under 18, check with whoever pays.";

    public static string Amount(long coins) => coins == 1 ? "1 coin" : $"{CoinWords.Balance(coins)} coins";

    public static string Added(long coins) => $"Added {Amount(coins)}.";

    public static string Buy(string price) => $"Buy · {price}";
}
