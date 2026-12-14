using AutoFixture.Xunit3;

namespace MergedCells.Core.Tests;

public class MenuDriftTests
{
    private const double Frame = 1 / 60.0;

    private static readonly MenuBoardConfig Config = MenuBoardConfigs.With();

    private static readonly SlideConfig Slide = new()
    {
        SquaresPerSecond = 15,
        MaxSeconds = 0.4,
        TrapShrinkSeconds = 0.2,
        TrapPauseSeconds = 0.1,
        TrapGrowSeconds = 0.2,
        TeleportShrinkSeconds = 0.12,
        TeleportGrowSeconds = 0.12,
    };

    private static readonly Lazy<MenuBoard[]> Boards = new(() =>
    {
        var boards = new MenuBoards(Config, GeneratorConfigs.With());
        var shape = MenuBoardShape.For(720, 1616, Config);
        return Enumerable.Range(1, 10).Select(seed => boards.Make(shape, new ChapterTwists(true, true, true, true), (ulong)seed)!).ToArray();
    });

    private static MenuDrift Drift(MenuBoard board) => new(board, Config, Slide);

    // Every frame of a whole run; five minutes is far longer than any takes
    private static IEnumerable<MenuDrift> Frames(MenuBoard board)
    {
        var drift = Drift(board);
        for (var time = 0.0; !drift.Done && time < 300; time += Frame)
        {
            drift.Tick(Frame);
            yield return drift;
        }
    }

    [Fact]
    public void Player_starts_on_the_start()
    {
        Assert.All(Boards.Value, board => Assert.Equal(board.Map.Start, Drift(board).Player.To));
    }

    [Fact]
    public void Player_reaches_the_end()
    {
        Assert.All(Boards.Value, board =>
        {
            var last = Frames(board).Last();

            Assert.Equal((true, board.Map.End), (last.Done, last.Player.To));
        });
    }

    [Fact]
    public void Board_never_moves_backwards()
    {
        Assert.All(Boards.Value, board =>
        {
            var rows = Frames(board).Select(drift => drift.Row).ToArray();

            Assert.All(rows.Zip(rows.Skip(1)), pair => Assert.True(pair.Second >= pair.First));
        });
    }

    [Fact]
    public void Player_stays_near_its_place()
    {
        Assert.All(Boards.Value, board => Assert.All(
            Frames(board).Select(drift => drift.PlayerRow - drift.Row),
            away => Assert.InRange(away, -2 * Config.ReachRows, 2 * Config.ReachRows)));
    }

    [Fact]
    public void Frame_rate_changes_little()
    {
        Assert.All(Boards.Value, board =>
        {
            double RowAfterTenSeconds(int framesPerSecond)
            {
                var drift = Drift(board);
                for (var frame = 0; frame < 10 * framesPerSecond; frame++)
                {
                    drift.Tick(1.0 / framesPerSecond);
                }
                return drift.Row;
            }

            Assert.Equal(RowAfterTenSeconds(120), RowAfterTenSeconds(30), 0.5);
        });
    }

    [Fact]
    public void Long_frame_counts_as_the_longest_step()
    {
        var away = Drift(Boards.Value[0]);
        var brief = Drift(Boards.Value[0]);

        away.Tick(3600);
        brief.Tick(MenuDrift.MaxStep);

        Assert.Equal(brief.Row, away.Row);
    }

    [Fact]
    public void Done_waits_for_the_rest_on_the_end()
    {
        var board = Boards.Value[0];

        var resting = Frames(board).Count(drift => !drift.Done && !drift.Player.Sliding && drift.Player.To == board.Map.End);

        Assert.Equal(Config.EndSeconds, resting * Frame, 2 * Frame);
    }

    [Fact]
    public void Done_stays_done()
    {
        var drift = Frames(Boards.Value[0]).Last();

        drift.Tick(Frame);

        Assert.True(drift.Done);
    }
}
