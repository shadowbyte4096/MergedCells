namespace MergedCells.Core;

public enum OfferState
{
    // The free default, while something else is worn
    Free,
    ForSale,
    // Bought and not worn
    Owned,
    InUse,
}

/// <summary>One row of the shop: an item, its price (null for a free default) and what the player can do with it.</summary>
public sealed record ShopOffer(string Id, string Name, int? Price, OfferState State);

/// <summary>The shop's rows, worked out from the catalogue, the prices and the save, so the screen holds no rules.</summary>
public static class ShopOffers
{
    /// <summary>The shop's sections, in the order it shows them.</summary>
    public static IReadOnlyList<CosmeticKind> Kinds { get; } =
        [CosmeticKind.Theme, CosmeticKind.Look, CosmeticKind.Trail, CosmeticKind.Walls, CosmeticKind.Background];

    /// <summary>A kind's rows in catalogue order. A worn ID this build doesn't have shows the kind's default in use.</summary>
    public static IReadOnlyList<ShopOffer> For(CosmeticKind kind, Cosmetics cosmetics, ShopConfig shop, SaveGame save)
    {
        ArgumentNullException.ThrowIfNull(cosmetics);
        ArgumentNullException.ThrowIfNull(save);
        var worn = cosmetics.WornId(kind, save.Chosen(kind));
        return cosmetics.Items(kind).Select(item => Offer(item.Id, item.Name, worn, cosmetics, shop, save)).ToArray();
    }

    /// <summary>The kind's offer in use, which <see cref="For"/> always gives one of.</summary>
    public static ShopOffer Worn(IReadOnlyList<ShopOffer> offers) => offers.Single(offer => offer.State == OfferState.InUse);

    /// <summary>How many more coins an item for sale needs, or 0 when it's affordable or not for sale.</summary>
    public static long ShortBy(ShopOffer offer, long balance)
    {
        ArgumentNullException.ThrowIfNull(offer);
        return offer is { State: OfferState.ForSale, Price: { } price } ? Math.Max(0, price - balance) : 0;
    }

    private static ShopOffer Offer(string id, string name, string worn, Cosmetics cosmetics, ShopConfig shop, SaveGame save)
    {
        ArgumentNullException.ThrowIfNull(shop);
        var free = cosmetics.IsFree(id);
        var state = id == worn ? OfferState.InUse
            : free ? OfferState.Free
            : save.Owned.Contains(id) ? OfferState.Owned
            : OfferState.ForSale;
        return new ShopOffer(id, name, free ? null : shop.PriceOf(id), state);
    }
}
