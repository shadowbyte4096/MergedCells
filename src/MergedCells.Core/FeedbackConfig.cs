namespace MergedCells.Core;

/// <summary>The config's <c>feedback</c> group: sound, vibration, and how the results and chapter cards animate.</summary>
public sealed record FeedbackConfig
{
    public required int VolumePercent { get; init; }

    // The results card sliding up; the first star lands as it ends
    public required double CardSeconds { get; init; }

    public required double StarGapSeconds { get; init; }

    public required double StarPopSeconds { get; init; }

    // From the last star (or the card, without stars) to the coins and new bests
    public required double RewardDelaySeconds { get; init; }

    public required double RewardSeconds { get; init; }

    public required double ChapterLineGapSeconds { get; init; }

    public required double ChapterLineSeconds { get; init; }

    // How quickly a celebration cut short goes quiet
    public required double FadeOutSeconds { get; init; }

    public required VibrationConfig Vibration { get; init; }

    public void CheckRanges()
    {
        CheckWhole(VolumePercent, 0, 100, "volumePercent");
        CheckSeconds(CardSeconds, 1, "cardSeconds");
        CheckSeconds(StarGapSeconds, 1, "starGapSeconds");
        CheckSeconds(StarPopSeconds, 1, "starPopSeconds");
        if (!double.IsFinite(RewardDelaySeconds) || RewardDelaySeconds is < 0 or > 1)
        {
            throw new ArgumentOutOfRangeException("feedback.rewardDelaySeconds", RewardDelaySeconds, "Must be 0 to 1.");
        }
        CheckSeconds(RewardSeconds, 2, "rewardSeconds");
        CheckSeconds(ChapterLineGapSeconds, 1, "chapterLineGapSeconds");
        CheckSeconds(ChapterLineSeconds, 1, "chapterLineSeconds");
        CheckSeconds(FadeOutSeconds, 1, "fadeOutSeconds");
        CheckPulse(Vibration.Stop, "stop");
        CheckPulse(Vibration.Star, "star");
        CheckPulse(Vibration.Trap, "trap");
        CheckPulse(Vibration.Win, "win");
    }

    private static void CheckPulse(VibrationPulse pulse, string name)
    {
        CheckWhole(pulse.Milliseconds, 0, 200, $"vibration.{name}.milliseconds");
        CheckWhole(pulse.Percent, 1, 100, $"vibration.{name}.percent");
    }

    private static void CheckWhole(int value, int least, int most, string name)
    {
        if (value < least || value > most)
        {
            throw new ArgumentOutOfRangeException("feedback." + name, value, $"Must be {least} to {most}.");
        }
    }

    private static void CheckSeconds(double seconds, double most, string name)
    {
        if (!double.IsFinite(seconds) || seconds <= 0 || seconds > most)
        {
            throw new ArgumentOutOfRangeException("feedback." + name, seconds, $"Must be above 0 and at most {most}.");
        }
    }
}

public sealed record VibrationConfig
{
    public required VibrationPulse Stop { get; init; }

    public required VibrationPulse Star { get; init; }

    public required VibrationPulse Trap { get; init; }

    public required VibrationPulse Win { get; init; }
}

// 0 milliseconds is off. Percent is of the phone's strongest
public sealed record VibrationPulse
{
    public required int Milliseconds { get; init; }

    public required int Percent { get; init; }
}
