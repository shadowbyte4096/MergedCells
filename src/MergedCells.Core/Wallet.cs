namespace MergedCells.Core;

/// <summary>
/// The one place coins change: each Pay method works out what a finish pays, adds it to the save's balance and returns
/// it, and <see cref="Buy"/> and <see cref="BuyHint"/> spend, so the caller shows it and writes the save once. Nothing here writes
/// the file. Main thread only.
/// </summary>
public sealed class Wallet(SaveGame save, CoinsConfig config)
{
    public long Balance => save.Coins;

    /// <summary>A campaign finish pays only for stars above the level's previous best, so a replay never pays twice.</summary>
    public long PayStars(LevelFinish finish)
    {
        ArgumentNullException.ThrowIfNull(finish);
        return Pay(config.ForStars(finish.NewStars));
    }

    /// <summary>
    /// An infinite map pays when its finish counts, as a top-up: the payout at the kept moves less the payout at the moves it
    /// kept before, so a Retry pays only the rise.
    /// </summary>
    public long PayMap(MapScore score, int difficultyScore)
    {
        ArgumentNullException.ThrowIfNull(score);
        if (!score.Counted)
        {
            return 0;
        }
        var earlier = score.PreviousMoves is { } previous ? config.ForMap(score.Par, previous, difficultyScore) : 0;
        return Pay(Math.Max(0, config.ForMap(score.Par, score.KeptMoves, difficultyScore) - earlier));
    }

    /// <summary>
    /// An imported custom level pays as a top-up over the most it has ever paid under its ID, across versions and
    /// re-imports. A level made on this device never pays.
    /// </summary>
    public long PayCustom(CustomLevel level, int par, int moves, int difficultyScore)
    {
        ArgumentNullException.ThrowIfNull(level);
        if (!level.IsImported)
        {
            return 0;
        }
        var payout = config.ForMap(par, moves, difficultyScore);
        var best = save.CustomPayout(level.Id) ?? 0;
        if (payout <= best)
        {
            return 0;
        }
        save.SetCustomPayout(level.Id, payout);
        return Pay(payout - best);
    }

    // For chunk 25's daily puzzle: its once-a-day rule is that chunk's
    public long PayDaily() => Pay(config.Daily);

    /// <summary>
    /// Buys a cosmetic: takes the price and records it as owned, or returns false and changes nothing when it's already
    /// owned or the balance is short. The caller puts it in use and writes the save once.
    /// </summary>
    public bool Buy(string id, long price)
    {
        // Checked before anything is spent, so a bad ID can never cost coins
        if (!Cosmetics.IsId(id))
        {
            throw new ArgumentException($"\"{id}\" isn't a cosmetics ID.", nameof(id));
        }
        if (save.Owned.Contains(id) || !save.SpendCoins(price))
        {
            return false;
        }
        save.AddOwned(id);
        return true;
    }

    /// <summary>
    /// Adds a paid pack's coins and records Google's receipt code for it, or returns false and changes nothing when that
    /// code is already recorded. Google may only be told it's delivered once the save is written.
    /// </summary>
    public bool CreditPack(string token, long coins)
    {
        if (!save.AddDeliveredPack(token))
        {
            return false;
        }
        save.AddCoins(coins);
        return true;
    }

    /// <summary>Undoes <see cref="CreditPack"/> when the save write straight after it failed, so the next try adds it once.</summary>
    public void TakeBackPack(string token, long coins)
    {
        if (save.RemoveDeliveredPack(token))
        {
            save.SpendCoins(coins);
        }
    }

    /// <summary>
    /// Buys a campaign hint, kept until it's used, or returns false and changes nothing when the balance is short or one is
    /// already waiting, so a double press never buys two.
    /// </summary>
    public bool BuyHint(long price)
    {
        if (save.ExtraHints > 0 || !save.SpendCoins(price))
        {
            return false;
        }
        save.AddExtraHint();
        return true;
    }

    /// <summary>The same hint for an ad watched to its reward.</summary>
    public void EarnHint() => save.AddExtraHint();

    /// <summary>
    /// Uses a hint on the level, a free one first, or returns false and changes nothing with none left. Either kind counts on
    /// the level, which keeps it off the leaderboards.
    /// </summary>
    public bool UseHint(Level level, int freeLeft)
    {
        ArgumentNullException.ThrowIfNull(level);
        if (freeLeft <= 0 && !save.UseExtraHint())
        {
            return false;
        }
        save.UseHint(level);
        return true;
    }

    private long Pay(long amount)
    {
        if (amount > 0)
        {
            save.AddCoins(amount);
        }
        return amount;
    }
}
