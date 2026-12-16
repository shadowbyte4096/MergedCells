using AutoFixture.Xunit3;

namespace MergedCells.Core.Tests;

public class HintGhostTests
{
    private const double Tolerance = 1e-9;

    // 3 squares at 15 a second: 0.2 s
    private static readonly MoveTimeline Timeline = new(
        new PlayerSlide(Direction.Right, [new SlideRun(new(0, 0), new(0, 3))], new(0, 3), false),
        new SlideConfig
        {
            SquaresPerSecond = 15,
            MaxSeconds = 0.4,
            TrapShrinkSeconds = 0.2,
            TrapPauseSeconds = 0.1,
            TrapGrowSeconds = 0.2,
            TeleportShrinkSeconds = 0.12,
            TeleportGrowSeconds = 0.12,
        });

    private static void AssertAt(MoveFrame frame, double alpha, (MoveFrame Frame, double Alpha) actual)
    {
        Assert.Equal((frame.From, frame.To, frame.Sliding), (actual.Frame.From, actual.Frame.To, actual.Frame.Sliding));
        Assert.Equal(frame.Progress, actual.Frame.Progress, Tolerance);
        Assert.Equal(alpha, actual.Alpha, Tolerance);
    }

    [Theory]
    [AutoData]
    public void Fades_in_at_the_move_s_start(double fade, double hold)
    {
        AssertAt(Timeline.At(0), 0.5, new HintGhost(Timeline, fade, hold).At(fade / 2));
    }

    [Theory]
    [AutoData]
    public void Plays_the_move_at_full_alpha(double fade, double hold)
    {
        AssertAt(Timeline.At(Timeline.Seconds / 2), 1, new HintGhost(Timeline, fade, hold).At(fade + Timeline.Seconds / 2));
    }

    [Theory]
    [AutoData]
    public void Holds_on_the_stop(double fade, double hold)
    {
        AssertAt(Timeline.At(Timeline.Seconds), 1, new HintGhost(Timeline, fade, hold).At(fade + Timeline.Seconds + hold / 2));
    }

    [Theory]
    [AutoData]
    public void Fades_out_on_the_stop(double fade, double hold)
    {
        AssertAt(Timeline.At(Timeline.Seconds), 0.5, new HintGhost(Timeline, fade, hold).At(fade + Timeline.Seconds + hold + fade / 2));
    }

    [Theory]
    [AutoData]
    public void Wraps_each_cycle(double fade, double hold)
    {
        var ghost = new HintGhost(Timeline, fade, hold);
        var during = fade + Timeline.Seconds / 2;

        var first = ghost.At(during);
        AssertAt(first.Frame, first.Alpha, ghost.At(during + ghost.Cycle));
    }

    // Reduced motion: the ghost shown still, on its stop at full strength
    [Theory]
    [AutoData]
    public void Still_is_the_ghost_on_its_stop_at_full_strength(double fade, double hold)
    {
        var ghost = new HintGhost(Timeline, fade, hold);

        AssertAt(Timeline.At(Timeline.Seconds), 1, ghost.Still);
    }
}
