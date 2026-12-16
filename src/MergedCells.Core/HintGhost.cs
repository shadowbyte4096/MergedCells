namespace MergedCells.Core;

/// <summary>
/// The hint's ghost slide, looping: it fades in at the move's start, plays the move, holds on the stop, then fades out.
/// </summary>
public sealed class HintGhost
{
    private readonly MoveTimeline timeline;
    private readonly double fadeSeconds;
    private readonly double holdSeconds;

    public HintGhost(MoveTimeline timeline, double fadeSeconds, double holdSeconds)
    {
        ArgumentNullException.ThrowIfNull(timeline);
        this.timeline = timeline;
        this.fadeSeconds = fadeSeconds;
        this.holdSeconds = holdSeconds;
    }

    public double Cycle => fadeSeconds + timeline.Seconds + holdSeconds + fadeSeconds;

    // The ghost on its stop at full strength: what reduced motion shows, still
    public (MoveFrame Frame, double Alpha) Still => (timeline.At(timeline.Seconds), 1);

    public (MoveFrame Frame, double Alpha) At(double elapsed)
    {
        var time = elapsed % Cycle;
        if (time < 0)
        {
            time += Cycle;
        }
        if (time < fadeSeconds)
        {
            return (timeline.At(0), time / fadeSeconds);
        }
        time -= fadeSeconds;
        if (time < timeline.Seconds)
        {
            return (timeline.At(time), 1);
        }
        time -= timeline.Seconds;
        var stop = timeline.At(timeline.Seconds);
        return time < holdSeconds ? (stop, 1) : (stop, 1 - (time - holdSeconds) / fadeSeconds);
    }
}
