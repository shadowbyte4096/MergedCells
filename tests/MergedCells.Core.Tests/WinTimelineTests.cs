namespace MergedCells.Core.Tests;

public class WinTimelineTests
{
    private const double Frame = 0.01;

    private static readonly FeedbackConfig Config = FeedbackConfigTests.Config();

    private static readonly long Coins = Random.Shared.Next(2, 10_000);

    private static WinTimeline Win(int? stars = 3, bool atPar = false, long coins = 0, bool newBest = false) =>
        new(stars, atPar, coins, newBest, Config);

    private static IEnumerable<double> Moments(WinTimeline win) =>
        Enumerable.Range(0, (int)(win.Seconds / Frame) + 2).Select(frame => frame * Frame);

    [Fact]
    public void Card_is_away_at_0()
    {
        Assert.Equal(0, Win().Card(0));
    }

    [Fact]
    public void Card_is_in_place_after_its_time()
    {
        Assert.Equal(1, Win().Card(Config.CardSeconds));
    }

    [Fact]
    public void Card_only_rises()
    {
        var shown = Moments(Win()).Select(Win().Card).ToList();

        Assert.Equal(shown.Order(), shown);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Stars_land_in_order_and_only_the_earned_ones(int earned)
    {
        var expected = Enumerable.Range(1, earned)
            .Select(star => new WinEvent(WinEventKind.Star, Sounds.Star(star), Config.CardSeconds + (star - 1) * Config.StarGapSeconds));

        Assert.Equal(expected, Win(earned).Events);
    }

    [Fact]
    public void Star_is_not_there_until_it_lands()
    {
        Assert.Null(Win().Star(1, Config.CardSeconds + Config.StarGapSeconds - Frame));
    }

    // A star of no size can't be drawn
    [Fact]
    public void Star_has_a_size_as_it_lands()
    {
        Assert.True(Win().Star(0, Config.CardSeconds) > 0);
    }

    [Fact]
    public void Star_not_earned_never_lands()
    {
        var win = Win(2);

        Assert.Null(win.Star(2, win.Seconds));
    }

    [Fact]
    public void No_stars_earned_has_no_events()
    {
        Assert.Empty(Win(0).Events);
    }

    [Fact]
    public void Card_without_stars_plays_the_first_note()
    {
        Assert.Equal([new WinEvent(WinEventKind.Note, Sounds.Star(1), Config.CardSeconds)], Win(null).Events);
    }

    [Fact]
    public void Card_without_stars_at_par_plays_the_third_note()
    {
        Assert.Equal([new WinEvent(WinEventKind.Note, Sounds.Star(3), Config.CardSeconds)], Win(null, atPar: true).Events);
    }

    [Fact]
    public void Coins_count_from_1()
    {
        Assert.Equal(1, Win(coins: Coins).Coins(0));
    }

    [Fact]
    public void Coins_never_fall_or_pass_the_total()
    {
        var win = Win(coins: Coins);
        var counted = Moments(win).Select(win.Coins).ToList();

        Assert.Equal(counted.Order(), counted);
        Assert.Equal(Coins, counted.Max());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(long.MaxValue)]
    public void Coins_end_on_exactly_the_total(long coins)
    {
        var win = Win(coins: coins);

        Assert.Equal(coins, win.Coins(win.Seconds));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void Coins_or_a_best_make_one_shimmer(bool paid, bool newBest)
    {
        var win = Win(coins: paid ? Coins : 0, newBest: newBest);

        Assert.Equal(
            [new WinEvent(WinEventKind.Reward, Sounds.Coins, win.Events[2].At + Config.RewardDelaySeconds)],
            win.Events.Where(e => e.Kind == WinEventKind.Reward));
    }

    [Fact]
    public void Coins_without_a_star_shimmer_after_the_card()
    {
        Assert.Equal(Config.CardSeconds + Config.RewardDelaySeconds, Assert.Single(Win(0, coins: Coins).Events).At);
    }

    [Fact]
    public void Neither_coins_nor_a_best_makes_no_shimmer()
    {
        Assert.DoesNotContain(Win().Events, e => e.Kind == WinEventKind.Reward);
    }

    [Fact]
    public void New_best_swells_the_tile()
    {
        var win = Win(null, newBest: true);

        Assert.True(win.Pulse(win.Events[^1].At + Config.RewardSeconds / 2) > 1);
    }

    [Fact]
    public void Without_a_new_best_the_tiles_stay_still()
    {
        var win = Win(null, coins: Coins);

        Assert.All(Moments(win), t => Assert.Equal(1, win.Pulse(t)));
    }

    [Fact]
    public void Card_is_at_rest_at_the_end()
    {
        var win = Win(coins: Coins, newBest: true);

        Assert.Equal((1, 1), (win.Card(win.Seconds), win.Pulse(win.Seconds)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Star_is_at_its_own_size_at_the_end(int star)
    {
        var win = Win();

        Assert.Equal(1, win.Star(star, win.Seconds));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(3)]
    public void Events_are_in_time_order_and_before_the_end(int? stars)
    {
        var win = Win(stars, coins: Coins);
        var times = win.Events.Select(e => e.At).ToList();

        Assert.Equal(times.Order(), times);
        Assert.True(times[^1] < win.Seconds);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(4)]
    public void Impossible_star_count_is_refused(int stars)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Win(stars));
    }
}
