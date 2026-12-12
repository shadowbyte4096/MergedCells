namespace MergedCells.Core;

/// <summary>
/// Rewarded ads, one at a time. It decides everything the game asks Google's ads library, through <see cref="Next"/>, and
/// what each answer means, and asks nothing until an ad is first wanted. It doesn't know what a reward buys. Main thread only.
/// </summary>
public sealed class RewardedAds
{
    private enum Step
    {
        None,
        Consent,
        Starting,
        Loading,
    }

    private readonly AdsConfig config;
    private readonly string unit;
    private readonly Func<DateTimeOffset> now;
    private readonly Action<string> log;

    private readonly Queue<AdRequest> requests = new();
    private Step step;
    private Step next = Step.Consent;
    private AdState failure = AdState.Idle;
    private DateTimeOffset since;
    private bool ready;
    private bool showing;
    private bool opened;
    private bool canEarn;

    public RewardedAds(AdsConfig config, string unit, Func<DateTimeOffset> now, Action<string> log)
    {
        this.config = config ?? throw new ArgumentNullException(nameof(config));
        this.unit = unit ?? throw new ArgumentNullException(nameof(unit));
        this.now = now ?? throw new ArgumentNullException(nameof(now));
        this.log = log ?? throw new ArgumentNullException(nameof(log));
    }

    /// <summary>An ad was watched to its reward: raised once per ad, usually while it's still on screen.</summary>
    public event Action? Rewarded;

    /// <summary>How the last ad went, until another is wanted or watched.</summary>
    public AdOutcome? Outcome { get; private set; }

    public AdState State =>
        showing ? AdState.Showing
        : ready ? AdState.Ready
        : step != Step.None ? (WaitedTooLong ? AdState.None : AdState.Fetching)
        : failure;

    // A clock set back makes either time meaningless, so the wait counts as over and the ad as old
    private bool WaitedTooLong => now() - since is var waited && (waited < TimeSpan.Zero || waited >= TimeSpan.FromSeconds(config.WaitSeconds));

    private bool IsStale => now() - since is var age && (age < TimeSpan.Zero || age >= TimeSpan.FromMinutes(config.FreshMinutes));

    /// <summary>The next thing to ask Google's library, or null. Read every frame, which is also what notices an ad that never opened.</summary>
    public AdRequest? Next()
    {
        if (showing && !opened && WaitedTooLong)
        {
            log("the ad never opened");
            ShowFailed();
        }
        return requests.TryDequeue(out var request) ? request : null;
    }

    /// <summary>The player may watch an ad soon, so there should be one.</summary>
    public void Want()
    {
        if (showing)
        {
            return;
        }
        Outcome = null;
        if (ready ? IsStale : step == Step.None || WaitedTooLong)
        {
            Fetch();
        }
    }

    public void Watch()
    {
        if (!ready || showing)
        {
            return;
        }
        Outcome = null;
        if (IsStale)
        {
            Fetch();
            return;
        }
        ready = false;
        showing = true;
        opened = false;
        canEarn = true;
        since = now();
        requests.Enqueue(new AdRequest.Show());
    }

    public void ConsentChecked(AdConsentStatus status)
    {
        if (step != Step.Consent)
        {
            return;
        }
        log($"consent {status}");
        if (status is AdConsentStatus.NotRequired or AdConsentStatus.Obtained)
        {
            Ask(Step.Starting);
        }
        else
        {
            Fail(offline: false);
        }
    }

    public void ConsentFailed(bool offline)
    {
        if (step == Step.Consent)
        {
            Fail(offline);
        }
    }

    public void Started()
    {
        if (step == Step.Starting)
        {
            Ask(Step.Loading);
        }
    }

    public void Loaded()
    {
        if (step != Step.Loading)
        {
            return;
        }
        log("ready");
        step = Step.None;
        ready = true;
        since = now();
    }

    public void LoadFailed(bool offline)
    {
        if (step == Step.Loading)
        {
            Fail(offline);
        }
    }

    public void Opened() => opened = true;

    public void Earned()
    {
        if (!canEarn)
        {
            return;
        }
        canEarn = false;
        Outcome = AdOutcome.Earned;
        log("earned");
        Rewarded?.Invoke();
    }

    public void Closed()
    {
        if (!showing)
        {
            return;
        }
        showing = false;
        if (Outcome == AdOutcome.Earned)
        {
            return;
        }
        log("closed early");
        Outcome = AdOutcome.ClosedEarly;
        Fetch();
    }

    public void ShowFailed()
    {
        if (!showing)
        {
            return;
        }
        showing = false;
        log("couldn't be shown");
        Outcome = AdOutcome.Failed;
        Fetch();
    }

    // From the first step this run hasn't finished
    private void Fetch()
    {
        if (ready)
        {
            ready = false;
            requests.Enqueue(new AdRequest.Drop());
        }
        since = now();
        Ask(next);
    }

    // The wait is counted from the fetch, not from each step, as the player sees one wait
    private void Ask(Step wanted)
    {
        failure = AdState.Idle;
        step = wanted;
        next = wanted;
        requests.Enqueue(wanted switch
        {
            Step.Consent => new AdRequest.CheckConsent(),
            Step.Starting => new AdRequest.Start(),
            _ => new AdRequest.Load(unit, config.ContentRating),
        });
    }

    private void Fail(bool offline)
    {
        log(offline ? "offline" : "none available");
        step = Step.None;
        failure = offline ? AdState.Offline : AdState.None;
    }
}
