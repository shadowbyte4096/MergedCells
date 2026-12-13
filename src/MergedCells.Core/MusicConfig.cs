namespace MergedCells.Core;

/// <summary>The config's <c>music</c> group: how loud the music is and how long it rests between phrases.</summary>
public sealed record MusicConfig
{
    public required int VolumePercent { get; init; }

    // From the intro's end to the first phrase
    public required double FirstSeconds { get; init; }

    public required double MinSilenceSeconds { get; init; }

    public required double MaxSilenceSeconds { get; init; }

    // When the player turns it off mid-phrase
    public required double FadeOutSeconds { get; init; }

    public void CheckRanges()
    {
        const double MostSilence = 300;
        Check(VolumePercent is >= 0 and <= 100, VolumePercent, "volumePercent", "Must be 0 to 100.");
        Check(FirstSeconds is >= 0 and <= 60, FirstSeconds, "firstSeconds", "Must be 0 to 60.");
        Check(MinSilenceSeconds is >= 0 and <= MostSilence, MinSilenceSeconds, "minSilenceSeconds", $"Must be 0 to {MostSilence}.");
        Check(MaxSilenceSeconds >= MinSilenceSeconds && MaxSilenceSeconds <= MostSilence, MaxSilenceSeconds, "maxSilenceSeconds", $"Must be minSilenceSeconds to {MostSilence}.");
        Check(FadeOutSeconds is > 0 and <= 5, FadeOutSeconds, "fadeOutSeconds", "Must be above 0 and at most 5.");
    }

    private static void Check(bool met, double value, string name, string rule)
    {
        if (!met)
        {
            throw new ArgumentOutOfRangeException("music." + name, value, rule);
        }
    }
}
