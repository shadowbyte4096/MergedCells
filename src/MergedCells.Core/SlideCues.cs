namespace MergedCells.Core;

public enum SlideCueKind
{
    TeleportIn,
    TeleportOut,
    Trap,
    Stop,
}

/// <summary>A moment of a slide that sounds or vibrates: what, on which square (whose block gives the note), and when.</summary>
public readonly record struct SlideCue(SlideCueKind Kind, Cell Cell, double At);

public static class SlideCues
{
    /// <summary>A slide that happens at once (reduced motion) sounds only how it ended: its stop or its trap.</summary>
    public static IReadOnlyList<SlideCue> Outcome(IReadOnlyList<SlideCue> cues)
    {
        ArgumentNullException.ThrowIfNull(cues);
        return cues.Where(cue => cue.Kind is SlideCueKind.Stop or SlideCueKind.Trap).ToArray();
    }

    /// <summary>
    /// A move's cues in time order, given the camera waits set so far: in and out of each teleporter, then the trap or the
    /// stop. A wait set later moves the cues after it but never their number or order. The way out is as the player starts
    /// to grow, which <see cref="MoveTimeline.Events"/> has no event for.
    /// </summary>
    public static IReadOnlyList<SlideCue> Of(MoveTimeline timeline, SlideConfig config)
    {
        ArgumentNullException.ThrowIfNull(timeline);
        ArgumentNullException.ThrowIfNull(config);
        var slide = timeline.Slide;
        var cues = new List<SlideCue>();
        for (var jump = 0; jump < timeline.Jumps; jump++)
        {
            cues.Add(new SlideCue(SlideCueKind.TeleportIn, slide.Runs[jump].To, timeline.RunEnd(jump)));
            cues.Add(new SlideCue(SlideCueKind.TeleportOut, slide.Runs[jump + 1].From, timeline.RunStart(jump + 1) - config.TeleportGrowSeconds));
        }
        cues.Add(slide.Trapped
            ? new SlideCue(SlideCueKind.Trap, slide.Reached, timeline.RunEnd(timeline.Jumps))
            : new SlideCue(SlideCueKind.Stop, slide.To, timeline.Seconds));
        return cues.AsReadOnly();
    }
}
