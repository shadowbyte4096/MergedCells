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
}
