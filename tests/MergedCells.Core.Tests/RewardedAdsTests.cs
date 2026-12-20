using AutoFixture;

namespace MergedCells.Core.Tests;

public class RewardedAdsTests
{
    private static readonly string Unit = new Fixture().Create<string>();

    private static readonly AdsConfig Config =
        new() { App = "ca-app-pub-1~2", HintUnit = Unit, Live = true, ContentRating = "PG", WaitSeconds = 20, FreshMinutes = 55 };

    private readonly RewardedAds ads;
    private DateTimeOffset now = DateTimeOffset.UnixEpoch;
    private int rewards;

    public RewardedAdsTests()
    {
        ads = new RewardedAds(Config, Unit, () => now, _ => { });
        ads.Rewarded += () => rewards++;
    }

    private AdRequest[] Asked()
    {
        var asked = new List<AdRequest>();
        while (ads.Next() is { } request)
        {
            asked.Add(request);
        }
        return [.. asked];
    }

    private void Start()
    {
        ads.Want();
        ads.ConsentChecked(AdConsentStatus.NotRequired);
        ads.Started();
        Asked();
    }

    private void Ready()
    {
        Start();
        ads.Loaded();
    }

    private void Show()
    {
        Ready();
        ads.Watch();
        Asked();
        ads.Opened();
    }

    private static readonly AdRequest Load = new AdRequest.Load(Unit, "PG");

    [Fact]
    public void Nothing_is_asked_before_an_ad_is_wanted()
    {
        Assert.Equal((0, AdState.Idle), (Asked().Length, ads.State));
    }

    [Fact]
    public void First_want_checks_consent_alone()
    {
        ads.Want();

        Assert.Equal([new AdRequest.CheckConsent()], Asked());
    }

    [Theory]
    [InlineData(AdConsentStatus.NotRequired)]
    [InlineData(AdConsentStatus.Obtained)]
    public void Consent_settled_starts_the_library(AdConsentStatus status)
    {
        ads.Want();
        Asked();

        ads.ConsentChecked(status);

        Assert.Equal([new AdRequest.Start()], Asked());
    }

    [Fact]
    public void Started_library_loads_an_ad()
    {
        ads.Want();
        ads.ConsentChecked(AdConsentStatus.NotRequired);
        Asked();

        ads.Started();

        Assert.Equal([Load], Asked());
    }

    [Theory]
    [InlineData(AdConsentStatus.Unknown)]
    [InlineData(AdConsentStatus.Required)]
    public void Consent_not_settled_asks_for_no_ad(AdConsentStatus status)
    {
        ads.Want();
        Asked();

        ads.ConsentChecked(status);

        Assert.Equal((0, AdState.None), (Asked().Length, ads.State));
    }

    [Theory]
    [InlineData(true, AdState.Offline)]
    [InlineData(false, AdState.None)]
    public void Failed_consent_check_says_whether_it_was_offline(bool offline, AdState expected)
    {
        ads.Want();

        ads.ConsentFailed(offline);

        Assert.Equal(expected, ads.State);
    }

    [Fact]
    public void Failed_consent_check_is_asked_again_at_the_next_want()
    {
        ads.Want();
        ads.ConsentFailed(true);
        Asked();

        ads.Want();

        Assert.Equal([new AdRequest.CheckConsent()], Asked());
    }

    [Fact]
    public void Later_want_only_loads()
    {
        Start();
        ads.LoadFailed(false);

        ads.Want();

        Assert.Equal([Load], Asked());
    }

    [Fact]
    public void Wanting_while_one_is_fetched_asks_nothing_more()
    {
        Start();

        ads.Want();

        Assert.Equal((0, AdState.Fetching), (Asked().Length, ads.State));
    }

    [Fact]
    public void Wanting_with_one_ready_asks_nothing_more()
    {
        Ready();

        ads.Want();

        Assert.Equal((0, AdState.Ready), (Asked().Length, ads.State));
    }

    [Fact]
    public void Old_ad_is_dropped_and_fetched_again()
    {
        Ready();
        now += TimeSpan.FromMinutes(Config.FreshMinutes);

        ads.Want();

        Assert.Equal([new AdRequest.Drop(), Load], Asked());
    }

    [Fact]
    public void Ad_just_under_the_limit_is_kept()
    {
        Ready();
        now += TimeSpan.FromMinutes(Config.FreshMinutes) - TimeSpan.FromSeconds(1);

        ads.Want();

        Assert.Empty(Asked());
    }

    [Fact]
    public void Ad_that_grows_old_while_offered_is_fetched_again_rather_than_shown()
    {
        Ready();
        now += TimeSpan.FromMinutes(Config.FreshMinutes);

        ads.Watch();

        Assert.Equal([new AdRequest.Drop(), Load], Asked());
    }

    [Fact]
    public void Wait_running_out_says_there_is_none()
    {
        Start();

        now += TimeSpan.FromSeconds(Config.WaitSeconds);

        Assert.Equal(AdState.None, ads.State);
    }

    [Fact]
    public void Clock_set_back_ends_the_wait()
    {
        Start();

        now -= TimeSpan.FromHours(1);

        Assert.Equal(AdState.None, ads.State);
    }

    [Fact]
    public void Late_ad_is_still_used()
    {
        Start();
        now += TimeSpan.FromSeconds(Config.WaitSeconds);

        ads.Loaded();

        Assert.Equal(AdState.Ready, ads.State);
    }

    [Fact]
    public void Want_after_the_wait_ran_out_asks_again()
    {
        Start();
        now += TimeSpan.FromSeconds(Config.WaitSeconds);

        ads.Want();

        Assert.Equal([Load], Asked());
    }

    [Theory]
    [InlineData(true, AdState.Offline)]
    [InlineData(false, AdState.None)]
    public void Failed_load_says_whether_it_was_offline(bool offline, AdState expected)
    {
        Start();

        ads.LoadFailed(offline);

        Assert.Equal(expected, ads.State);
    }

    [Fact]
    public void Ad_that_loads_is_not_shown_by_itself()
    {
        Ready();

        Assert.Empty(Asked());
    }

    [Fact]
    public void Watching_does_nothing_without_one_ready()
    {
        Start();

        ads.Watch();

        Assert.Empty(Asked());
    }

    [Fact]
    public void Watching_twice_shows_one_ad()
    {
        Ready();

        ads.Watch();
        ads.Watch();

        Assert.Equal([new AdRequest.Show()], Asked());
    }

    [Fact]
    public void Reward_counts_once_for_one_ad()
    {
        Show();

        ads.Earned();
        ads.Earned();

        Assert.Equal(1, rewards);
    }

    [Fact]
    public void Each_ad_has_its_own_reward()
    {
        Show();
        ads.Earned();
        ads.Closed();
        Show();

        ads.Earned();

        Assert.Equal(2, rewards);
    }

    [Fact]
    public void Reward_after_closing_still_counts()
    {
        Show();
        ads.Closed();

        ads.Earned();

        Assert.Equal((1, AdOutcome.Earned), (rewards, ads.Outcome));
    }

    [Fact]
    public void Reward_with_no_ad_ever_shown_does_not_count()
    {
        Ready();

        ads.Earned();

        Assert.Equal(0, rewards);
    }

    [Fact]
    public void Closing_after_the_reward_fetches_nothing()
    {
        Show();
        ads.Earned();

        ads.Closed();

        Assert.Equal((0, AdState.Idle, AdOutcome.Earned), (Asked().Length, ads.State, ads.Outcome));
    }

    [Fact]
    public void Closing_early_gives_nothing_and_fetches_another()
    {
        Show();

        ads.Closed();

        Assert.Equal((0, AdOutcome.ClosedEarly, Load), (rewards, ads.Outcome, Assert.Single(Asked())));
    }

    [Fact]
    public void Ad_that_cannot_be_shown_gives_nothing_and_fetches_another()
    {
        Ready();
        ads.Watch();
        Asked();

        ads.ShowFailed();

        Assert.Equal((0, AdOutcome.Failed, Load), (rewards, ads.Outcome, Assert.Single(Asked())));
    }

    [Fact]
    public void Show_that_is_never_answered_counts_as_failed()
    {
        Ready();
        ads.Watch();
        Asked();

        now += TimeSpan.FromSeconds(Config.WaitSeconds);

        Assert.Equal((Load, AdOutcome.Failed), (Assert.Single(Asked()), ads.Outcome));
    }

    [Fact]
    public void Open_ad_can_take_as_long_as_it_likes()
    {
        Show();

        now += TimeSpan.FromMinutes(Config.FreshMinutes);

        Assert.Equal((0, AdState.Showing), (Asked().Length, ads.State));
    }

    [Fact]
    public void Wanting_under_a_shown_ad_asks_nothing()
    {
        Show();

        ads.Want();

        Assert.Equal((0, AdState.Showing), (Asked().Length, ads.State));
    }

    [Fact]
    public void Next_want_forgets_how_the_last_ad_went()
    {
        Show();
        ads.Closed();

        ads.Want();

        Assert.Null(ads.Outcome);
    }
}
