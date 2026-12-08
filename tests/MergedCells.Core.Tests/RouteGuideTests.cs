using static MergedCells.Core.Tests.TestMaps;

namespace MergedCells.Core.Tests;

public class RouteGuideTests
{
    // Down then right and right then down both win in 2
    private static Map TwoWays() => Map.Create(AllSingles3x3(), new(0, 0), new(1, 1));

    // Right from the start crosses the strip into the end, so the strip's middle squares are never stopped on
    private static Map Strip() => Map.Create(Grid("AAAAB"), new(0, 0), new(0, 4));

    // Right wins at once; up strands the player on the ring's corner
    private static Map Ring() => Map.Create(Grid("AAAA", "ABAA", "AAAA"), new(1, 0), new(1, 1));

    private static Map Unwinnable() => Map.Create(Grid("AAA", "ABA", "AAA"), new(0, 0), new(1, 1));

    [Fact]
    public void Best_move_is_the_first_optimal_direction_in_up_down_left_right_order()
    {
        Assert.Equal(Direction.Down, RouteGuide.Of(TwoWays()).BestMove(new(0, 0)));
    }

    [Fact]
    public void Best_move_from_one_move_away_is_the_winning_move()
    {
        Assert.Equal(Direction.Right, RouteGuide.Of(TwoWays()).BestMove(new(1, 0)));
    }

    [Fact]
    public void Best_move_on_the_end_is_null()
    {
        Assert.Null(RouteGuide.Of(TwoWays()).BestMove(new(1, 1)));
    }

    [Fact]
    public void Best_move_on_a_square_the_player_cannot_stop_on_is_null()
    {
        Assert.Null(RouteGuide.Of(Strip()).BestMove(new(0, 2)));
    }

    [Fact]
    public void Best_move_on_a_dead_end_is_null()
    {
        Assert.Null(RouteGuide.Of(Ring()).BestMove(new(0, 0)));
    }

    [Theory]
    [MemberData(nameof(FixtureLevels.Ids), MemberType = typeof(FixtureLevels))]
    public void Following_best_moves_from_the_start_plays_the_solver_s_path(int id)
    {
        var map = FixtureLevels.ById(id).Map;
        var guide = RouteGuide.Of(map);
        var expected = Solver.Solve(map).Path;
        var played = new List<Direction>();
        var at = map.Start;
        while (played.Count < expected.Count)
        {
            var move = guide.BestMove(at) ?? throw new InvalidOperationException($"No best move from {at}.");
            played.Add(move);
            var slide = map.Slide(at, move);
            if (slide.ReachedEnd)
            {
                break;
            }
            at = slide.Stop;
        }

        Assert.Equal(expected, played);
    }

    [Fact]
    public void Par_is_the_solver_s_par()
    {
        Assert.Equal(Solver.Solve(Example()).Par, RouteGuide.Of(Example()).Par);
    }

    [Fact]
    public void Par_of_an_unwinnable_map_is_null()
    {
        Assert.Null(RouteGuide.Of(Unwinnable()).Par);
    }

    [Theory]
    [MemberData(nameof(FixtureLevels.Ids), MemberType = typeof(FixtureLevels))]
    public void First_count_is_the_optimal_route_count(int id)
    {
        var map = FixtureLevels.ById(id).Map;

        Assert.Equal(Solver.Solve(map).OptimalRoutes, RouteGuide.Of(map).RoutesByLength(1)[0]);
    }

    [Theory]
    [MemberData(nameof(FixtureLevels.Ids), MemberType = typeof(FixtureLevels))]
    public void Later_counts_are_the_wins_by_length(int id)
    {
        var map = FixtureLevels.ById(id).Map;

        Assert.Equal(
            RouteMetrics.WinsByLength(MoveGraph.Build(map.Start, map.Slide), 3),
            RouteGuide.Of(map).RoutesByLength(4).Skip(1));
    }

    // C(198, 99) optimal routes, far past the largest long
    [Fact]
    public void Routes_by_length_saturate_at_the_largest_long()
    {
        Assert.Equal(long.MaxValue, RouteGuide.Of(Singles100()).RoutesByLength(1)[0]);
    }

    [Fact]
    public void Routes_by_length_of_an_unwinnable_map_throw()
    {
        Assert.Throws<InvalidOperationException>(() => RouteGuide.Of(Unwinnable()).RoutesByLength(1));
    }

    [Fact]
    public void Routes_by_length_below_one_throw()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => RouteGuide.Of(TwoWays()).RoutesByLength(0));
    }
}
