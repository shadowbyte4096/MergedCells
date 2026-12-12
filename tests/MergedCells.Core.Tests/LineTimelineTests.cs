namespace MergedCells.Core.Tests;

public class LineTimelineTests
{
    private static readonly FeedbackConfig Config = FeedbackConfigTests.Config();

    private static readonly int Lines = Random.Shared.Next(2, 8);

    private static readonly LineTimeline Timeline = new(Lines, Config);

    [Fact]
    public void Every_line_is_hidden_at_0()
    {
        Assert.All(Enumerable.Range(0, Lines), line => Assert.Equal(0, Timeline.Shown(line, 0)));
    }

    [Fact]
    public void Line_waits_for_its_turn()
    {
        Assert.Equal(0, Timeline.Shown(1, Config.ChapterLineGapSeconds));
    }

    [Fact]
    public void Line_starts_a_gap_after_the_one_before()
    {
        Assert.Equal(Timeline.Shown(0, Config.ChapterLineSeconds / 2), Timeline.Shown(1, Config.ChapterLineGapSeconds + Config.ChapterLineSeconds / 2), 9);
    }

    [Fact]
    public void Every_line_is_shown_at_the_end()
    {
        Assert.All(Enumerable.Range(0, Lines), line => Assert.Equal(1, Timeline.Shown(line, Timeline.Seconds)));
    }

    [Fact]
    public void No_lines_take_no_time()
    {
        Assert.Equal(0, new LineTimeline(0, Config).Seconds);
    }
}
