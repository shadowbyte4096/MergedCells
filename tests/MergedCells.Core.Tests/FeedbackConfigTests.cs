namespace MergedCells.Core.Tests;

public class FeedbackConfigTests
{
    internal static FeedbackConfig Config(string? key = null, double value = 0)
    {
        double Number(string name, double otherwise) => name == key ? value : otherwise;
        VibrationPulse Pulse(string name) =>
            new()
            {
                Milliseconds = (int)Number($"vibration.{name}.milliseconds", 20),
                Percent = (int)Number($"vibration.{name}.percent", 50),
            };
        return new FeedbackConfig
        {
            VolumePercent = (int)Number("volumePercent", 100),
            CardSeconds = Number("cardSeconds", 0.25),
            StarGapSeconds = Number("starGapSeconds", 0.15),
            StarPopSeconds = Number("starPopSeconds", 0.25),
            RewardDelaySeconds = Number("rewardDelaySeconds", 0.2),
            RewardSeconds = Number("rewardSeconds", 0.35),
            ChapterLineGapSeconds = Number("chapterLineGapSeconds", 0.12),
            ChapterLineSeconds = Number("chapterLineSeconds", 0.3),
            FadeOutSeconds = Number("fadeOutSeconds", 0.08),
            Vibration = new VibrationConfig { Stop = Pulse("stop"), Star = Pulse("star"), Trap = Pulse("trap"), Win = Pulse("win") },
        };
    }

    public static TheoryData<string, double> OutOfRange()
    {
        var data = new TheoryData<string, double> { { "volumePercent", -1 }, { "volumePercent", 101 }, { "rewardDelaySeconds", -0.1 }, { "rewardDelaySeconds", 1.1 } };
        foreach (var key in new[] { "cardSeconds", "starGapSeconds", "starPopSeconds", "chapterLineGapSeconds", "chapterLineSeconds", "fadeOutSeconds" })
        {
            data.Add(key, 0);
            data.Add(key, 1.1);
            data.Add(key, double.NaN);
        }
        data.Add("rewardSeconds", 0);
        data.Add("rewardSeconds", 2.1);
        foreach (var pulse in new[] { "stop", "star", "trap", "win" })
        {
            data.Add($"vibration.{pulse}.milliseconds", -1);
            data.Add($"vibration.{pulse}.milliseconds", 201);
            data.Add($"vibration.{pulse}.percent", 0);
            data.Add($"vibration.{pulse}.percent", 101);
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(OutOfRange))]
    public void Feedback_config_out_of_range_is_refused(string key, double value)
    {
        Assert.Equal("feedback." + key, Assert.Throws<ArgumentOutOfRangeException>(Config(key, value).CheckRanges).ParamName);
    }

    [Theory]
    [InlineData("volumePercent", 0)]
    [InlineData("rewardDelaySeconds", 0)]
    [InlineData("vibration.stop.milliseconds", 0)]
    public void Feedback_config_at_the_edge_of_its_range_passes(string key, double value)
    {
        Config(key, value).CheckRanges();
    }
}
