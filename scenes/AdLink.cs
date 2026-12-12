using System;
using System.Linq;
using Godot;
using MergedCells.Core;
using Reply = Godot.Collections.Dictionary;

namespace MergedCells;

// Carries RewardedAds' requests to Google's ads library and its answers back, through Poing Studios' Android plugin in
// addons/admob. The plugin's names are Kotlin's, called on its singletons: its own wrappers aren't in the project
public partial class AdLink : Node
{
    private const string AdsPlugin = "PoingGodotAdMob";
    private const string RewardedPlugin = "PoingGodotAdMobRewardedAd";
    private const string ConsentPlugin = "PoingGodotAdMobConsentInformation";

    // Google's code for no connection, from the consent check and from loading an ad alike
    private const int NetworkError = 2;

    private RewardedAds rewardedAds;
    private GodotObject ads;
    private GodotObject rewarded;
    private GodotObject consent;

    // The plugin's number for the newest ad. Answers about an older one no longer matter, except that it was watched
    private int ad = -1;

    public static bool IsAvailable => new[] { AdsPlugin, RewardedPlugin, ConsentPlugin }.All(name => Engine.HasSingleton(name));

    public void Start(RewardedAds source)
    {
        rewardedAds = source;
        ads = Engine.GetSingleton(AdsPlugin);
        rewarded = Engine.GetSingleton(RewardedPlugin);
        consent = Engine.GetSingleton(ConsentPlugin);
        consent.Connect("on_consent_info_updated_success", Callable.From(() => Later(OnConsent)));
        consent.Connect("on_consent_info_updated_failure", Callable.From((Reply error) => Later(() => rewardedAds.ConsentFailed(IsOffline(error, "error_code")))));
        ads.Connect("on_initialization_complete", Callable.From((Reply _) => Later(rewardedAds.Started)));
        rewarded.Connect("on_rewarded_ad_loaded", Callable.From((int id) => About(id, rewardedAds.Loaded)));
        rewarded.Connect("on_rewarded_ad_failed_to_load", Callable.From((int id, Reply error) => About(id, () => rewardedAds.LoadFailed(IsOffline(error, "code")))));
        rewarded.Connect("on_rewarded_ad_showed_full_screen_content", Callable.From((int id) => About(id, rewardedAds.Opened)));
        rewarded.Connect("on_rewarded_ad_failed_to_show_full_screen_content", Callable.From((int id, Reply _) => About(id, rewardedAds.ShowFailed)));
        rewarded.Connect("on_rewarded_ad_dismissed_full_screen_content", Callable.From((int id) => About(id, rewardedAds.Closed)));
        rewarded.Connect("on_rewarded_ad_user_earned_reward", Callable.From((int _, Reply _) => Later(rewardedAds.Earned)));
    }

    public override void _Process(double delta)
    {
        while (rewardedAds?.Next() is { } request)
        {
            Send(request);
        }
    }

    // The answers come on Android's threads
    private static void Later(Action handle) => Callable.From(handle).CallDeferred();

    private void About(int id, Action handle) => Later(() =>
    {
        if (id == ad)
        {
            handle();
        }
    });

    private void Send(AdRequest request)
    {
        switch (request)
        {
            case AdRequest.CheckConsent:
                consent.Call("update", new Reply { ["tag_for_under_age_of_consent"] = true });
                break;
            case AdRequest.Start:
                ads.Call("initialize");
                break;
            case AdRequest.Load load:
                // Set here, before every ad, because Google's library drops a tag set before it has started
                ads.Call(
                    "set_request_configuration",
                    new Reply { ["tag_for_under_age_of_consent"] = 1, ["max_ad_content_rating"] = load.ContentRating },
                    Array.Empty<string>());
                ad = rewarded.Call("create").AsInt32();
                rewarded.Call(
                    "load", load.Unit, new Reply { ["extras"] = new Reply(), ["mediation_extras"] = new Reply() }, Array.Empty<string>(), ad);
                break;
            case AdRequest.Show:
                rewarded.Call("show", ad);
                break;
            case AdRequest.Drop:
                rewarded.Call("destroy", ad);
                break;
        }
    }

    private void OnConsent() => rewardedAds.ConsentChecked((AdConsentStatus)consent.Call("get_consent_status").AsInt32());

    private static bool IsOffline(Reply error, string key) => error.TryGetValue(key, out var code) && code.AsInt32() == NetworkError;
}
