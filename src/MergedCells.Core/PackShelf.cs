namespace MergedCells.Core;

public enum PackShelfState
{
    // Nothing to sell here: no Google Play on the device, or it sells nothing to this build
    Hidden,
    Loading,
    Offline,
    Ready,
}

public enum PackOfferState
{
    ForSale,
    Buying,
    // Bought, with the payment still to go through
    Waiting,
}

/// <summary>One pack in the shop. The price is Google's own text, already in the player's currency.</summary>
public sealed record PackOffer(string Id, int Coins, string Price, PackOfferState State);

/// <summary>
/// What the shop's coins section shows. <paramref name="Notice"/> is the line under its heading, and
/// <paramref name="Problem"/> the one in an open pack's sheet.
/// </summary>
public sealed record PackShelf(PackShelfState State, IReadOnlyList<PackOffer> Offers, bool IsBuying, string? Notice, string? Problem);
