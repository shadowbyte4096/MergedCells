using AutoFixture;

namespace MergedCells.Core.Tests;

public class SlideCuesTests
{
    private const double Tolerance = 1e-9;

    private static readonly SlideConfig Config = new()
    {
        SquaresPerSecond = 15,
        MaxSeconds = 0.4,
        TrapShrinkSeconds = 0.2,
        TrapPauseSeconds = 0.1,
        TrapGrowSeconds = 0.2,
        TeleportShrinkSeconds = 0.12,
        TeleportGrowSeconds = 0.1,
    };

    private static PlayerSlide Slide((int Row, int Column) to, params (int FromRow, int FromColumn, int ToRow, int ToColumn)[] runs) =>
        new(Direction.Right, runs.Select(run => new SlideRun(new(run.FromRow, run.FromColumn), new(run.ToRow, run.ToColumn))).ToArray(), new(to.Row, to.Column), false);

    private static readonly MoveTimeline Plain = new(Slide((0, 3), (0, 0, 0, 3)), Config);

    private static readonly MoveTimeline Trapped = new(Slide((0, 0), (0, 0, 0, 3)), Config);

    private static readonly MoveTimeline OneJump = new(Slide((2, 7), (0, 0, 0, 2), (2, 1, 2, 7)), Config);

    private static readonly MoveTimeline TwoJumps = new(Slide((4, 5), (0, 0, 0, 2), (2, 1, 2, 3), (4, 4, 4, 5)), Config);

    private static void AssertCue(SlideCueKind kind, Cell cell, double at, SlideCue cue)
    {
        Assert.Equal((kind, cell), (cue.Kind, cue.Cell));
        Assert.Equal(at, cue.At, Tolerance);
    }

    // Reduced motion: a slide that happens at once sounds only how it ended
    [Fact]
    public void Outcome_of_a_teleporter_slide_is_its_stop()
    {
        var cue = Assert.Single(SlideCues.Outcome(SlideCues.Of(TwoJumps, Config)));

        Assert.Equal((SlideCueKind.Stop, new Cell(4, 5)), (cue.Kind, cue.Cell));
    }

    [Fact]
    public void Outcome_of_a_trapped_slide_is_its_trap()
    {
        Assert.Equal(SlideCueKind.Trap, Assert.Single(SlideCues.Outcome(SlideCues.Of(Trapped, Config))).Kind);
    }

    [Fact]
    public void Plain_slide_has_one_cue_its_stop()
    {
        AssertCue(SlideCueKind.Stop, new Cell(0, 3), Plain.Seconds, Assert.Single(SlideCues.Of(Plain, Config)));
    }

    [Fact]
    public void Teleporter_plays_in_as_the_player_reaches_it()
    {
        AssertCue(SlideCueKind.TeleportIn, new Cell(0, 2), OneJump.RunEnd(0), SlideCues.Of(OneJump, Config)[0]);
    }

    [Fact]
    public void Teleporter_plays_out_as_the_player_starts_to_grow_on_its_partner()
    {
        AssertCue(
            SlideCueKind.TeleportOut, new Cell(2, 1), OneJump.RunStart(1) - Config.TeleportGrowSeconds, SlideCues.Of(OneJump, Config)[1]);
    }

    [Fact]
    public void Camera_wait_moves_the_way_out()
    {
        var waiting = OneJump.WithWait(0, 0.5);

        Assert.Equal(waiting.RunStart(1) - Config.TeleportGrowSeconds, SlideCues.Of(waiting, Config)[1].At, Tolerance);
    }

    [Fact]
    public void Camera_wait_leaves_the_way_in()
    {
        Assert.Equal(SlideCues.Of(OneJump, Config)[0], SlideCues.Of(OneJump.WithWait(0, 0.5), Config)[0]);
    }

    [Fact]
    public void Trapped_slide_ends_with_the_trap_and_has_no_stop()
    {
        AssertCue(SlideCueKind.Trap, new Cell(0, 3), Trapped.RunEnd(0), Assert.Single(SlideCues.Of(Trapped, Config)));
    }

    [Fact]
    public void Cues_run_in_the_order_they_happen()
    {
        Assert.Equal(
            [SlideCueKind.TeleportIn, SlideCueKind.TeleportOut, SlideCueKind.TeleportIn, SlideCueKind.TeleportOut, SlideCueKind.Stop],
            SlideCues.Of(TwoJumps, Config).Select(cue => cue.Kind));
    }

    [Fact]
    public void Cue_times_never_go_back()
    {
        var times = SlideCues.Of(TwoJumps.WithWait(1, new Fixture().Create<byte>() / 255.0), Config).Select(cue => cue.At).ToArray();

        Assert.Equal(times.Order(), times);
    }
}
