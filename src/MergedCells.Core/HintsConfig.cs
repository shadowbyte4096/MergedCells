namespace MergedCells.Core;

/// <summary>The config's <c>hints</c> group: free campaign hints, the price of another, and how the hint's ghost slide is timed.</summary>
public sealed record HintsConfig
{
    // A chapter gives ceil(Free × its levels ÷ PerLevels) free hints
    public required int Free { get; init; }

    public required int PerLevels { get; init; }

    // What one more costs once they are used up
    public required int Coins { get; init; }

    public required double FadeSeconds { get; init; }

    public required double HoldSeconds { get; init; }

    public void CheckRanges()
    {
        if (Free is < 0 or > 1000)
        {
            throw new ArgumentOutOfRangeException("hints.free", Free, "Must be 0 to 1000.");
        }
        if (PerLevels is < 1 or > 1000)
        {
            throw new ArgumentOutOfRangeException("hints.perLevels", PerLevels, "Must be 1 to 1000.");
        }
        if (Coins is < 1 or > 1_000_000)
        {
            throw new ArgumentOutOfRangeException("hints.coins", Coins, "Must be 1 to 1,000,000.");
        }
        ConfigSeconds.Check(FadeSeconds, "hints.fadeSeconds");
        ConfigSeconds.Check(HoldSeconds, "hints.holdSeconds");
    }
}
