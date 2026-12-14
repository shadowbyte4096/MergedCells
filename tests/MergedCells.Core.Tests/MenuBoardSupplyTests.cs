using AutoFixture;

namespace MergedCells.Core.Tests;

public class MenuBoardSupplyTests
{
    private static readonly Fixture Fixture = new();

    private static readonly ChapterTwists Plain = new(false, false, false, false);

    private static readonly ChapterTwists Walled = new(false, true, false, false);

    private static MenuBoard Board() => new(TestMaps.Example(), [Direction.Down, Direction.Down, Direction.Right]);

    private static MenuBoardSupply Supply(MenuBoardMaker make) =>
        new(make, Fixture.Create<ulong>) { Shape = Fixture.Create<MenuBoardShape>() };

    private static void PollUntil(MenuBoardSupply supply, Func<bool> met)
    {
        Assert.True(SpinWait.SpinUntil(
            () =>
            {
                supply.Poll();
                return met();
            },
            TimeSpan.FromSeconds(10)));
    }

    // Polls until the supply says how a search ended
    private static void PollToTheEnd(MenuBoardSupply supply)
    {
        Assert.True(SpinWait.SpinUntil(() => supply.Poll() is not null, TimeSpan.FromSeconds(10)));
    }

    private static MenuBoard? TakeOnceReady(MenuBoardSupply supply, ChapterTwists twists)
    {
        MenuBoard? taken = null;
        PollUntil(supply, () => (taken = supply.Take(twists)) is not null);
        return taken;
    }

    [Fact]
    public void Wanted_board_becomes_the_spare()
    {
        var board = Board();
        var supply = Supply((_, _, _, _) => board);

        supply.Want(Plain);

        Assert.Same(board, TakeOnceReady(supply, Plain));
    }

    [Fact]
    public void Take_removes_the_spare()
    {
        var supply = Supply((_, _, _, _) => Board());
        supply.Want(Plain);
        _ = TakeOnceReady(supply, Plain);

        Assert.Null(supply.Take(Plain));
    }

    [Fact]
    public void Take_before_a_board_is_ready_gives_none()
    {
        var supply = Supply((_, _, _, _) => Board());

        supply.Want(Plain);

        Assert.Null(supply.Take(Plain));
    }

    [Fact]
    public void Only_one_search_runs_at_a_time()
    {
        using var gate = new ManualResetEventSlim();
        var started = 0;
        var supply = Supply((_, _, _, _) =>
        {
            Interlocked.Increment(ref started);
            gate.Wait(TimeSpan.FromSeconds(10));
            return Board();
        });
        supply.Want(Plain);
        supply.Want(Walled);
        PollUntil(supply, () => Volatile.Read(ref started) > 0);

        supply.Poll();
        Thread.Sleep(50);

        Assert.Equal(1, Volatile.Read(ref started));
        gate.Set();
    }

    [Fact]
    public void Second_search_follows_the_first()
    {
        var board = Board();
        var supply = Supply((_, twists, _, _) => twists == Walled ? board : Board());

        supply.Want(Plain);
        supply.Want(Walled);

        Assert.Same(board, TakeOnceReady(supply, Walled));
    }

    [Fact]
    public void Wanting_twice_searches_once()
    {
        var searches = 0;
        var supply = Supply((_, _, _, _) =>
        {
            Interlocked.Increment(ref searches);
            return Board();
        });
        supply.Want(Plain);
        supply.Want(Plain);
        PollToTheEnd(supply);

        supply.Want(Plain);
        supply.Poll();

        Assert.Equal(1, Volatile.Read(ref searches));
    }

    [Fact]
    public void Chapter_that_gave_up_is_not_searched_again()
    {
        var searches = 0;
        var supply = Supply((_, _, _, _) =>
        {
            Interlocked.Increment(ref searches);
            return null;
        });
        supply.Want(Plain);
        PollToTheEnd(supply);

        supply.Want(Plain);
        supply.Poll();

        Assert.Equal(1, Volatile.Read(ref searches));
    }

    [Fact]
    public void Chapter_that_gave_up_shows_its_last_board_again()
    {
        var board = Board();
        var boards = new Queue<MenuBoard?>([board, null]);
        var supply = Supply((_, _, _, _) => boards.Dequeue());
        supply.Want(Plain);
        _ = TakeOnceReady(supply, Plain);
        supply.Want(Plain);
        PollToTheEnd(supply);

        Assert.Same(board, supply.Take(Plain));
    }

    [Fact]
    public void New_shape_drops_the_spare()
    {
        var supply = Supply((_, _, _, _) => Board());
        supply.Want(Plain);
        PollToTheEnd(supply);

        supply.Shape = supply.Shape with { Columns = supply.Shape.Columns + 1 };

        Assert.Null(supply.Take(Plain));
    }

    [Fact]
    public void Same_shape_keeps_the_spare()
    {
        var supply = Supply((_, _, _, _) => Board());
        supply.Want(Plain);
        PollToTheEnd(supply);

        supply.Shape = supply.Shape with { };

        Assert.NotNull(supply.Take(Plain));
    }

    [Fact]
    public void New_shape_drops_a_search_under_way()
    {
        using var gate = new ManualResetEventSlim();
        using var started = new ManualResetEventSlim();
        var old = Board();
        var fresh = Board();
        var first = Fixture.Create<MenuBoardShape>();
        var supply = new MenuBoardSupply(
            (shape, _, _, _) =>
            {
                started.Set();
                if (shape != first)
                {
                    return fresh;
                }
                gate.Wait(TimeSpan.FromSeconds(10));
                return old;
            },
            Fixture.Create<ulong>) { Shape = first };
        supply.Want(Plain);
        PollUntil(supply, () => started.IsSet);

        supply.Shape = first with { Columns = first.Columns + 1 };
        gate.Set();
        supply.Want(Plain);

        Assert.Same(fresh, TakeOnceReady(supply, Plain));
    }

    [Fact]
    public void Maker_that_throws_counts_as_giving_up()
    {
        var searches = 0;
        var supply = Supply((_, _, _, _) =>
        {
            Interlocked.Increment(ref searches);
            throw new InvalidOperationException(Fixture.Create<string>());
        });
        supply.Want(Plain);
        PollToTheEnd(supply);

        supply.Want(Plain);
        supply.Poll();

        Assert.Equal(1, Volatile.Read(ref searches));
    }

    [Fact]
    public void Stop_cancels_the_search()
    {
        using var started = new ManualResetEventSlim();
        using var cancelled = new ManualResetEventSlim();
        var supply = Supply((_, _, _, cancel) =>
        {
            started.Set();
            if (cancel.WaitHandle.WaitOne(TimeSpan.FromSeconds(10)))
            {
                cancelled.Set();
            }
            return null;
        });
        supply.Want(Plain);
        PollUntil(supply, () => started.IsSet);

        supply.Stop();

        Assert.True(cancelled.Wait(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
    }
}
