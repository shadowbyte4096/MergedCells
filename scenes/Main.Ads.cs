using System;
using Godot;
using MergedCells.Core;

namespace MergedCells;

// One more hint, for an ad (Android only) or coins, once a chapter's free ones are used up
public partial class Main
{
    private static RewardedAds ads;

    // Nothing here contacts Google: that waits until the player opens the offer
    private void StartAds()
    {
        if (!AdLink.IsAvailable)
        {
            GD.Print("Ads: off (no AdMob plugin)");
            return;
        }
        var config = GameConfigFile.Current.Ads;
        var unit = config.UnitFor(OS.IsDebugBuild(), BuildName.Current);
        if (unit is null)
        {
            GD.Print("Ads: off (live ads off in the config)");
            return;
        }
        ads = new RewardedAds(config, unit, () => DateTimeOffset.UtcNow, line => GD.Print($"Ads: {line}"));
        ads.Rewarded += OnHintEarned;
        var link = new AdLink { Name = "AdLink" };
        AddChild(link);
        link.Start(ads);
        GD.Print($"Ads: on ({(unit == AdsConfig.TestUnit ? "test" : "live")} ads)");
    }

    private static HintDeal HintDeal { get; } = new(
        () => HintOffer.Of(
            ads?.State, ads?.Outcome, Wallet.Balance, GameConfigFile.Current.Hints.Coins, SaveGameFile.Current.ExtraHints > 0),
        () => ads?.Want(),
        () => ads?.Watch(),
        BuyHint);

    // Saved at once, so closing the game inside the ad loses nothing. As with a free hint, a write that fails keeps it in memory
    private static void OnHintEarned()
    {
        Wallet.EarnHint();
        SaveGameFile.Save();
        GD.Print("Hint: earned with an ad");
    }

    private static void BuyHint()
    {
        var price = GameConfigFile.Current.Hints.Coins;
        if (!Wallet.BuyHint(price))
        {
            return;
        }
        SaveGameFile.Save();
        GD.Print($"Hint: bought for {CoinWords.Balance(price)} ({CoinWords.Balance(Wallet.Balance)} left)");
    }
}
