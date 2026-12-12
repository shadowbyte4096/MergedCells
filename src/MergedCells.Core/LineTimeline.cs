namespace MergedCells.Core;

/// <summary>The chapter card's lines appearing one after another.</summary>
public sealed class LineTimeline
{
    private readonly FeedbackConfig config;

    public LineTimeline(int lines, FeedbackConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentOutOfRangeException.ThrowIfNegative(lines);
        this.config = config;
        Seconds = lines == 0 ? 0 : (lines - 1) * config.ChapterLineGapSeconds + config.ChapterLineSeconds;
    }

    public double Seconds { get; }

    /// <summary>How far a line has appeared, 0 to 1.</summary>
    public double Shown(int line, double t) =>
        t >= Seconds ? 1 : Easing.Out((t - line * config.ChapterLineGapSeconds) / config.ChapterLineSeconds);
}
