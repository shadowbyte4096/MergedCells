namespace MergedCells.Core;

public enum WinEventKind
{
    Star,

    // The one note of a card without stars
    Note,

    // Coins, a new best, or both
    Reward,
}

/// <summary>A moment of the results card that sounds.</summary>
public readonly record struct WinEvent(WinEventKind Kind, string Sound, double At);

/// <summary>
/// The results card's celebration at any moment from the card appearing: the card rises, the earned stars land one after
/// another, then the coins count up and the tiles with a new best swell. At <see cref="Seconds"/> everything is at rest,
/// which is the finished card.
/// </summary>
public sealed class WinTimeline
{
    // How a star lands and how far a tile swells: the animation's shape, not its timing
    private const double StarStart = 0.3;
    private const double StarOvershoot = 1.70158;
    private const double TileSwell = 0.1;

    private readonly FeedbackConfig config;
    private readonly int stars;
    private readonly long coins;
    private readonly bool newBest;
    private readonly double rewardAt;

    /// <param name="stars">The stars this finish earned, or null for a card without them, which has one note instead.</param>
    public WinTimeline(int? stars, bool atPar, long coins, bool newBest, FeedbackConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentOutOfRangeException.ThrowIfNegative(coins);
        ArgumentOutOfRangeException.ThrowIfNegative(stars ?? 0, nameof(stars));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(stars ?? 0, 3, nameof(stars));
        this.config = config;
        this.stars = stars ?? 0;
        this.coins = coins;
        this.newBest = newBest;

        var events = new List<WinEvent>();
        if (stars is null)
        {
            events.Add(new WinEvent(WinEventKind.Note, Sounds.Star(atPar ? 3 : 1), config.CardSeconds));
        }
        for (var star = 0; star < this.stars; star++)
        {
            events.Add(new WinEvent(WinEventKind.Star, Sounds.Star(star + 1), LandsAt(star)));
        }
        Seconds = this.stars > 0 ? LandsAt(this.stars - 1) + config.StarPopSeconds : config.CardSeconds;
        rewardAt = (events.Count > 0 ? events[^1].At : config.CardSeconds) + config.RewardDelaySeconds;
        if (coins > 0 || newBest)
        {
            events.Add(new WinEvent(WinEventKind.Reward, Sounds.Coins, rewardAt));
            Seconds = Math.Max(Seconds, rewardAt + config.RewardSeconds);
        }
        Events = events.AsReadOnly();
    }

    public double Seconds { get; }

    public IReadOnlyList<WinEvent> Events { get; }

    /// <summary>How far the card is in place, 0 to 1.</summary>
    public double Card(double t) => Easing.Out(t / config.CardSeconds);

    /// <summary>A star's scale, counting from 0, or null while it hasn't landed (or wasn't earned).</summary>
    public double? Star(int index, double t)
    {
        if (index >= stars || t < LandsAt(index))
        {
            return null;
        }
        var left = Math.Min((t - LandsAt(index)) / config.StarPopSeconds, 1) - 1;
        var landed = 1 + (StarOvershoot + 1) * left * left * left + StarOvershoot * left * left;
        return StarStart + (1 - StarStart) * landed;
    }

    /// <summary>The coins to show: 1 until the count starts, then up to the total.</summary>
    public long Coins(double t)
    {
        var part = Reward(t);
        return part >= 1 || coins == 0 ? coins : 1 + (long)((coins - 1) * Easing.Out(part));
    }

    /// <summary>The scale of a tile with a new best.</summary>
    public double Pulse(double t)
    {
        var part = Reward(t);
        return !newBest || part >= 1 ? 1 : 1 + TileSwell * Math.Sin(Math.PI * part);
    }

    private double LandsAt(int star) => config.CardSeconds + star * config.StarGapSeconds;

    // At or past the end is exactly 1, whatever the subtraction rounds to
    private double Reward(double t) => t >= rewardAt + config.RewardSeconds ? 1 : Math.Clamp((t - rewardAt) / config.RewardSeconds, 0, 1);
}
