using AutoFixture;
using AutoFixture.Xunit3;

namespace MergedCells.Core.Tests;

public class MenuBoardsTests
{
    private static readonly ChapterTwists Every = new(true, true, true, true);

    private static readonly MenuBoardConfig Config = MenuBoardConfigs.With();

    private static readonly MenuBoardShape Phone = MenuBoardShape.For(720, 1616, Config);

    private static readonly MenuBoards Boards = new(Config, GeneratorConfigs.With());

    private static readonly Lazy<MenuBoard[]> Twenty = new(() => Enumerable.Range(1, 20).Select(seed => Make(Every, (ulong)seed)).ToArray());

    private static MenuBoard Make(ChapterTwists twists, ulong seed) => Boards.Make(Phone, twists, seed, TestContext.Current.CancellationToken)!;

    // The route's slides in order
    private static IEnumerable<SlideTrace> Slides(MenuBoard board)
    {
        var at = board.Map.Start;
        foreach (var direction in board.Route)
        {
            var slide = board.Map.Trace(at, direction);
            at = slide.Result.Stop;
            yield return slide;
        }
    }

    // Each row the route touches, less the lowest row it had reached before that move
    private static IEnumerable<int> RowsPastTheLowest(MenuBoard board)
    {
        var lowest = board.Map.Start.Row;
        foreach (var slide in Slides(board))
        {
            var rows = slide.Runs.SelectMany(run => new[] { run.From.Row, run.To.Row }).ToArray();
            foreach (var row in rows)
            {
                yield return row - lowest;
            }
            lowest = Math.Max(lowest, rows.Max());
        }
    }

    [Theory]
    [AutoData]
    public void Same_seed_gives_the_same_board(ulong seed)
    {
        var first = Make(Every, seed);

        var second = Make(Every, seed);

        Assert.Equal(LevelFingerprint.Of(first.Map, first.Route.Count), LevelFingerprint.Of(second.Map, second.Route.Count));
    }

    [Theory]
    [AutoData]
    public void Board_has_the_shape_asked_for(ulong seed)
    {
        var map = Make(Every, seed).Map;

        Assert.Equal(
            (Phone.Rows, Phone.Columns, Phone.LeadRows, Phone.LeadRows + Phone.TravelRows),
            (map.Rows, map.Columns, map.Start.Row, map.End.Row));
    }

    [Theory]
    [AutoData]
    public void Route_wins(ulong seed)
    {
        var board = Make(Every, seed);

        Assert.True(Slides(board).Last().Result.ReachedEnd);
    }

    [Fact]
    public void Route_is_long_enough()
    {
        Assert.All(Twenty.Value, board => Assert.True(board.Route.Count >= Config.MinMoves));
    }

    [Fact]
    public void Route_never_climbs_too_far()
    {
        Assert.All(Twenty.Value, board => Assert.True(RowsPastTheLowest(board).Min() >= -Config.MaxClimbRows));
    }

    [Fact]
    public void Route_never_drops_too_far()
    {
        Assert.All(Twenty.Value, board => Assert.True(RowsPastTheLowest(board).Max() <= Config.MaxDropRows));
    }

    [Fact]
    public void Route_uses_a_teleporter()
    {
        Assert.All(Twenty.Value, board => Assert.Contains(Slides(board), slide => slide.Runs.Count > 1));
    }

    [Fact]
    public void Pairs_are_two_to_six_rows_apart()
    {
        Assert.All(
            Twenty.Value.SelectMany(board => board.Map.Teleporters),
            pair => Assert.InRange(Math.Abs(pair.First.Row - pair.Second.Row), 2, 6));
    }

    [Theory]
    [InlineData(false, false, false, false)]
    [InlineData(true, false, false, false)]
    [InlineData(false, true, false, false)]
    [InlineData(false, false, true, false)]
    [InlineData(false, false, false, true)]
    public void Only_the_twists_asked_for_appear(bool irregular, bool walls, bool traps, bool teleporters)
    {
        var fixture = new Fixture();
        var twists = new ChapterTwists(irregular, walls, traps, teleporters);

        var map = Make(twists, fixture.Create<ulong>()).Map;

        Assert.Equal(twists, ChapterTwists.Of([new Level(fixture.Create<int>(), fixture.Create<string>(), fixture.Create<int>(), map, fixture.Create<int>())]));
    }

    [Theory]
    [AutoData]
    public void Gives_up_after_the_last_try(ulong seed)
    {
        var boards = new MenuBoards(MenuBoardConfigs.With(minMoves: 100, maxTries: 3), GeneratorConfigs.With());

        Assert.Null(boards.Make(Phone, Every, seed, TestContext.Current.CancellationToken));
    }

    [Theory]
    [AutoData]
    public void Cancelled_search_throws(ulong seed)
    {
        Assert.Throws<OperationCanceledException>(() => Boards.Make(Phone, Every, seed, new CancellationToken(canceled: true)));
    }
}
