namespace MergedCells.Core;

/// <summary>One pack of coins sold through Google Play, which sets its price.</summary>
public sealed record CoinPack
{
    // Google's product ID, which can never be changed or used again once it's made there
    public required string Id { get; init; }

    public required int Coins { get; init; }
}

/// <summary>
/// The config's <c>coinPacks</c> group, in the order the shop shows them. Never lower a shipped pack's coins or remove it:
/// someone may have paid for it and not received it yet. A worse pack is a new ID.
/// </summary>
public sealed record CoinPacksConfig
{
    public const int MaxCoins = 1_000_000;

    public required IReadOnlyList<CoinPack> Packs { get; init; }

    public int? CoinsFor(string id) => Packs.FirstOrDefault(pack => pack.Id == id)?.Coins;

    public void CheckRanges()
    {
        if (Packs.Count == 0)
        {
            throw new ArgumentOutOfRangeException("coinPacks.packs", "There must be at least one pack.");
        }
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var pack in Packs)
        {
            var name = $"coinPacks.packs.{pack.Id}";
            if (!IsProductId(pack.Id))
            {
                throw new ArgumentOutOfRangeException(
                    name, pack.Id, "Must be a Google Play product ID: lowercase letters, digits, _ and ., starting with a letter or digit.");
            }
            if (!seen.Add(pack.Id))
            {
                throw new ArgumentOutOfRangeException(name, pack.Id, "Is listed twice.");
            }
            if (pack.Coins is < 1 or > MaxCoins)
            {
                throw new ArgumentOutOfRangeException(name, pack.Coins, $"Must be from 1 to {MaxCoins:N0}.");
            }
        }
    }

    // Google's rules, which also keep the "android.test" names for itself
    private static bool IsProductId(string id) =>
        id.Length > 0
        && id[0] is >= 'a' and <= 'z' or >= '0' and <= '9'
        && id.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '_' or '.')
        && !id.StartsWith("android.test", StringComparison.Ordinal);
}
