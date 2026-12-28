using AutoFixture.Xunit3;

namespace MergedCells.Core.Tests;

public class WithdrawalTests
{
    private static SaveGame Given(ConsentWording wording, Guid player, string? session = "r1")
    {
        var save = new SaveGame { SessionToken = session };
        Consents.Answer(save, wording, true, () => player);
        return save;
    }

    [Theory]
    [AutoData]
    public void Taking_a_yes_back_asks_the_server_to_delete(Guid player)
    {
        var save = Given(ConsentWordings.Leaderboards, player);

        var pending = Withdrawal.Run(save, ConsentWordings.Leaderboards, () => true, () => null);

        Assert.Equal((true, false), (pending, save.ConsentTo(ConsentKind.Leaderboards)!.Yes));
        Assert.Equal([ConsentKind.Leaderboards], save.PendingWithdrawals);
    }

    [Fact]
    public void First_no_asks_for_nothing()
    {
        var save = new SaveGame();

        Assert.False(Withdrawal.Run(save, ConsentWordings.Leaderboards, () => true, () => null));
    }

    [Theory]
    [AutoData]
    public void Device_that_never_signed_in_asks_for_nothing(Guid player)
    {
        var save = Given(ConsentWordings.Leaderboards, player, session: null);

        Assert.False(Withdrawal.Run(save, ConsentWordings.Leaderboards, () => true, () => null));
    }

    [Theory]
    [AutoData]
    public void Play_data_deletes_the_records_waiting_on_the_device(Guid player)
    {
        var save = Given(ConsentWordings.PlayData, player);
        save.RecordsSent = 120;
        var deleted = false;

        Withdrawal.Run(save, ConsentWordings.PlayData, () => true, () =>
        {
            deleted = true;
            return null;
        });

        Assert.Equal((true, 0L), (deleted, save.RecordsSent));
    }

    [Theory]
    [AutoData]
    public void Save_that_cannot_be_written_keeps_the_records_and_the_place_in_them(Guid player)
    {
        var save = Given(ConsentWordings.PlayData, player);
        save.RecordsSent = 120;
        var deleted = false;

        Withdrawal.Run(save, ConsentWordings.PlayData, () => false, () =>
        {
            deleted = true;
            return null;
        });

        Assert.Equal((false, 120L), (deleted, save.RecordsSent));
    }

    [Theory]
    [AutoData]
    public void Library_forgets_what_was_published(Guid player, Guid level, DateTimeOffset edited)
    {
        var save = Given(ConsentWordings.Library, player);
        save.RecordPublished(level, edited);

        Withdrawal.Run(save, ConsentWordings.Library, () => true, () => null);

        Assert.Empty(save.Published);
    }

    [Theory]
    [AutoData]
    public void Deleting_everything_drops_the_withdrawals(Guid player)
    {
        var save = Given(ConsentWordings.Leaderboards, player);
        save.AddPendingWithdrawal(ConsentKind.Leaderboards);

        DataDeletion.Run(save, () => true, () => null);

        Assert.Empty(save.PendingWithdrawals);
    }

    private static bool LeftoversDeleted(SaveGame save)
    {
        var deleted = false;
        Withdrawal.DeleteLeftovers(save, () =>
        {
            deleted = true;
            return null;
        });
        return deleted;
    }

    // A file that was in use when the switch went off
    [Theory]
    [AutoData]
    public void Leftover_records_go_once_play_data_is_off(Guid player)
    {
        var save = Given(ConsentWordings.PlayData, player);
        Withdrawal.Run(save, ConsentWordings.PlayData, () => true, () => "The file is in use.");

        Assert.True(LeftoversDeleted(save));
    }

    [Theory]
    [AutoData]
    public void Records_waiting_under_a_yes_are_not_leftovers(Guid player)
    {
        Assert.False(LeftoversDeleted(Given(ConsentWordings.PlayData, player)));
    }

    // Its records wait for the player to be asked again
    [Theory]
    [AutoData]
    public void Records_waiting_under_a_yes_to_older_wording_are_not_leftovers(Guid player)
    {
        var save = Given(ConsentWordings.PlayData, player);
        save.SetConsent(ConsentKind.PlayData, new Consent(true, ConsentWordings.PlayData.Version - 1));

        Assert.False(LeftoversDeleted(save));
    }
}
