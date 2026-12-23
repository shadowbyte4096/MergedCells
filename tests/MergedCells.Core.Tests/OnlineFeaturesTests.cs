using AutoFixture.Xunit3;

namespace MergedCells.Core.Tests;

public class OnlineFeaturesTests
{
    private static SaveGame SignedIn(Guid player, string token)
    {
        var save = new SaveGame { Player = player, SessionToken = token };
        save.SetConsent(ConsentKind.Library, new Consent(true, ConsentWordings.Library.Version));
        save.SetConsent(ConsentKind.PlayData, new Consent(false, ConsentWordings.PlayData.Version));
        return save;
    }

    [Theory]
    [InlineAutoData(true)]
    [InlineAutoData(false)]
    public void First_run_keeps_what_the_region_allows(bool allowed)
    {
        var save = new SaveGame();

        var online = OnlineFeatures.Settle(save, allowed, () => true, () => null);

        Assert.Equal((allowed, (bool?)allowed), (online, save.Online));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Later_runs_keep_the_first_answer(bool first)
    {
        var save = new SaveGame { Online = first };

        Assert.Equal(first, OnlineFeatures.Settle(save, !first, () => true, () => null));
    }

    [Theory]
    [AutoData]
    public void Existing_player_outside_the_region_is_queued_for_deletion(Guid player, string token)
    {
        var save = SignedIn(player, token);

        OnlineFeatures.Settle(save, false, () => true, () => null);

        Assert.Equal((null, player), (save.Player, Assert.Single(save.PendingDeletions)));
    }

    [Theory]
    [AutoData]
    public void Existing_player_outside_the_region_loses_their_records(Guid player, string token)
    {
        var deleted = false;

        OnlineFeatures.Settle(SignedIn(player, token), false, () => true, () =>
        {
            deleted = true;
            return null;
        });

        Assert.True(deleted);
    }

    [Theory]
    [AutoData]
    public void Outside_the_region_a_yes_is_cleared(Guid player, string token)
    {
        var save = SignedIn(player, token);

        OnlineFeatures.Settle(save, false, () => true, () => null);

        Assert.Null(save.ConsentTo(ConsentKind.Library));
    }

    // A no is never asked again, even if the features come back
    [Theory]
    [AutoData]
    public void Outside_the_region_a_no_stays(Guid player, string token)
    {
        var save = SignedIn(player, token);

        OnlineFeatures.Settle(save, false, () => true, () => null);

        Assert.Equal(new Consent(false, ConsentWordings.PlayData.Version), save.ConsentTo(ConsentKind.PlayData));
    }

    [Theory]
    [AutoData]
    public void Existing_player_inside_the_region_keeps_their_data(Guid player, string token)
    {
        var save = SignedIn(player, token);

        OnlineFeatures.Settle(save, true, () => true, () => null);

        Assert.Equal((player, true), (save.Player, save.ConsentTo(ConsentKind.Library)?.Yes));
    }

    // Otherwise a later write would keep "offline" beside a player whose data was never queued for deletion
    [Theory]
    [AutoData]
    public void Save_that_cannot_be_written_is_put_back_to_settle_next_run(Guid player, string token)
    {
        var save = SignedIn(player, token);

        var online = OnlineFeatures.Settle(save, false, () => false, () => null);

        Assert.Equal((false, null, player, true), (online, save.Online, save.Player, save.ConsentTo(ConsentKind.Library)?.Yes));
    }

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    public void Checking_again_turns_on_only_when_allowed_and_written(bool allowed, bool written, bool online)
    {
        var save = new SaveGame { Online = false };

        var result = OnlineFeatures.CheckAgain(save, allowed, () => written);

        Assert.Equal((online, (bool?)online), (result, save.Online));
    }
}
