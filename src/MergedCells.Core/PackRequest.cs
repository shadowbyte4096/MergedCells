namespace MergedCells.Core;

/// <summary>Something for Google Play to do, decided by <see cref="PackStore"/>.</summary>
public abstract record PackRequest
{
    public sealed record Connect : PackRequest;

    public sealed record ReadPrices(IReadOnlyList<string> Ids) : PackRequest;

    public sealed record ReadPurchases : PackRequest;

    public sealed record Buy(string Id) : PackRequest;

    // Tells Google the pack was delivered, which also lets it be bought again
    public sealed record Consume(string Token) : PackRequest;
}
