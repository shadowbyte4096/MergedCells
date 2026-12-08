using AutoFixture.Xunit3;

namespace MergedCells.Core.Tests;

public class RouteReplayTests
{
    [Theory]
    [AutoData]
    public void First_move_waits_for_the_pause(Direction[] route, double pause, double hold)
    {
        var replay = new RouteReplay(route, pause, hold);

        Assert.Equal(((Direction?)null, (Direction?)route[0]), (replay.Tick(pause / 2, false), replay.Tick(pause / 2, false)));
    }

    [Theory]
    [AutoData]
    public void Nothing_starts_while_a_slide_plays(Direction[] route, double pause, double hold)
    {
        var replay = new RouteReplay(route, pause, hold);
        replay.Tick(pause, false);

        Assert.Null(replay.Tick(pause * 10, true));
    }

    [Theory]
    [AutoData]
    public void Next_move_waits_a_pause_after_the_slide_ends(Direction[] route, double pause, double hold)
    {
        var replay = new RouteReplay(route, pause, hold);
        replay.Tick(pause, false);
        replay.Tick(pause * 10, true);

        Assert.Equal(((Direction?)null, (Direction?)route[1]), (replay.Tick(pause / 2, false), replay.Tick(pause / 2, false)));
    }

    [Theory]
    [AutoData]
    public void Finishes_a_hold_after_the_last_slide_ends(Direction move, double pause, double hold)
    {
        var replay = new RouteReplay([move], pause, hold);
        replay.Tick(pause, false);
        replay.Tick(hold * 10, true);

        replay.Tick(hold / 2, false);
        var halfway = replay.Finished;
        replay.Tick(hold / 2, false);

        Assert.Equal((false, true), (halfway, replay.Finished));
    }

    [Theory]
    [AutoData]
    public void Skip_finishes_at_once(Direction[] route, double pause, double hold)
    {
        var replay = new RouteReplay(route, pause, hold);

        replay.Skip();

        Assert.True(replay.Finished);
    }

    [Theory]
    [AutoData]
    public void Nothing_starts_after_a_skip(Direction[] route, double pause, double hold)
    {
        var replay = new RouteReplay(route, pause, hold);

        replay.Skip();

        Assert.Null(replay.Tick(pause, false));
    }

    [Theory]
    [AutoData]
    public void Empty_route_throws(double pause, double hold)
    {
        Assert.Throws<ArgumentException>(() => new RouteReplay([], pause, hold));
    }
}
