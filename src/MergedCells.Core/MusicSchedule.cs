namespace MergedCells.Core;

/// <summary>
/// When the music's next phrase is due, and which it is: each phrase once, in a random order, before any again, with a
/// silence of random length after each. It starts waiting for the first.
/// </summary>
public sealed class MusicSchedule
{
    private readonly MusicConfig config;
    private readonly int[] order;
    private readonly GameRandom random;
    private int? last;
    private int taken;
    private bool playing;
    private double wait;

    public MusicSchedule(MusicConfig config, int phrases, ulong seed)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(phrases, 1);
        this.config = config;
        random = new GameRandom(seed);
        order = [.. Enumerable.Range(0, phrases)];
        taken = phrases;
        wait = config.FirstSeconds;
    }

    /// <summary>Whether a phrase is due once this much more time has passed; never while one plays.</summary>
    public bool Advance(double seconds)
    {
        if (playing)
        {
            return false;
        }
        wait -= seconds;
        return wait <= 0;
    }

    /// <summary>Takes the next phrase, due or not. It plays until <see cref="Rest"/>.</summary>
    public int Next()
    {
        if (taken == order.Length)
        {
            StartRound();
        }
        playing = true;
        last = order[taken++];
        return last.Value;
    }

    /// <summary>Starts a new silence: a phrase ended or was cut short, or the one due was skipped.</summary>
    public void Rest()
    {
        playing = false;
        wait = config.MinSilenceSeconds + random.Next((int)((config.MaxSilenceSeconds - config.MinSilenceSeconds) * 1000) + 1) / 1000.0;
    }

    private void StartRound()
    {
        random.Shuffle(order);
        // The last phrase of one round never opens the next
        if (order[0] == last)
        {
            (order[0], order[^1]) = (order[^1], order[0]);
        }
        taken = 0;
    }
}
