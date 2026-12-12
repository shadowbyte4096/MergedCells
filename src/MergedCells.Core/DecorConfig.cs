namespace MergedCells.Core;

/// <summary>
/// The config's <c>decor</c> group: how faint a background is and how far round the map it keeps clear, how ivy grows on
/// walls, and how long the shop's trail demonstration takes.
/// </summary>
public sealed record DecorConfig
{
    // The background's pattern: the background colour this far toward the ink, in light and dark
    public required int BackgroundLightPercent { get; init; }

    public required int BackgroundDarkPercent { get; init; }

    // Plain background kept round the map, in percent of a square
    public required int BackgroundMarginPercent { get; init; }

    public required int IvySquaresPerClump { get; init; }

    // Leaves every wall square shows at least, so it reads as a wall
    public required int IvyMinLeaves { get; init; }

    // How far ivy may reach past a wall, in percent of a square
    public required int IvySpillPercent { get; init; }

    public required int IvyLeafMinPercent { get; init; }

    public required int IvyLeafMaxPercent { get; init; }

    public required int IvyStemsMin { get; init; }

    public required int IvyStemsMax { get; init; }

    public required double TrailLoopSeconds { get; init; }

    /// <summary>Throws <see cref="ArgumentOutOfRangeException"/> naming the first number out of its range.</summary>
    public void CheckRanges()
    {
        Check(BackgroundLightPercent, 1, 50, "backgroundLightPercent");
        Check(BackgroundDarkPercent, 1, 50, "backgroundDarkPercent");
        Check(BackgroundMarginPercent, 0, 100, "backgroundMarginPercent");
        Check(IvySquaresPerClump, 1, 8, "ivySquaresPerClump");
        Check(IvyMinLeaves, 0, 12, "ivyMinLeaves");
        Check(IvySpillPercent, 0, 50, "ivySpillPercent");
        Check(IvyLeafMinPercent, 5, 40, "ivyLeafMinPercent");
        Check(IvyLeafMaxPercent, 5, 40, "ivyLeafMaxPercent");
        if (IvyLeafMinPercent > IvyLeafMaxPercent)
        {
            throw new ArgumentOutOfRangeException("decor.ivyLeafMinPercent", IvyLeafMinPercent, "Must be at most decor.ivyLeafMaxPercent.");
        }
        Check(IvyStemsMin, 1, 8, "ivyStemsMin");
        Check(IvyStemsMax, 1, 8, "ivyStemsMax");
        if (IvyStemsMin > IvyStemsMax)
        {
            throw new ArgumentOutOfRangeException("decor.ivyStemsMin", IvyStemsMin, "Must be at most decor.ivyStemsMax.");
        }
        if (!double.IsFinite(TrailLoopSeconds) || TrailLoopSeconds < 0.5 || TrailLoopSeconds > 10)
        {
            throw new ArgumentOutOfRangeException("decor.trailLoopSeconds", TrailLoopSeconds, "Must be from 0.5 to 10.");
        }
    }

    private static void Check(int value, int min, int max, string key)
    {
        if (value < min || value > max)
        {
            throw new ArgumentOutOfRangeException("decor." + key, value, $"Must be {min} to {max}.");
        }
    }
}
