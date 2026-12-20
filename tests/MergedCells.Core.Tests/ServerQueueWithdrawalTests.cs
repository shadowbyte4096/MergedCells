namespace MergedCells.Core.Tests;

public class ServerQueueWithdrawalTests
{
    private const string Done = """{"deleted":true}""";

    private static void TurnOff(ServerQueueTests.Rig rig, ConsentWording wording) =>
        Withdrawal.Run(rig.Save, wording, () => true, () =>
        {
            rig.Lines.Clear();
            return null;
        });

    // Signed in, with level 1's best on the server
    private static ServerQueueTests.Rig Shared()
    {
        var rig = new ServerQueueTests.Rig();
        rig.Leaderboards();
        rig.Best(1, 3);
        rig.Start();
        rig.SignedIn();
        rig.Answer(200, ServerQueueTests.Accepted(1));
        return rig;
    }

    [Fact]
    public void Withdrawal_names_the_player_and_the_kind()
    {
        var rig = Shared();
        TurnOff(rig, ConsentWordings.Leaderboards);

        var request = rig.Start();

        Assert.Equal(
            ("rest/v1/rpc/withdraw", rig.Player.ToString("D"), "leaderboards"),
            (request.Path, ServerQueueTests.Body(request).GetProperty("player").GetString(), ServerQueueTests.Body(request).GetProperty("kind").GetString()));
    }

    [Fact]
    public void Confirmed_withdrawal_is_dropped()
    {
        var rig = Shared();
        TurnOff(rig, ConsentWordings.Leaderboards);
        rig.Start();

        rig.Answer(200, Done);

        Assert.Empty(rig.Save.PendingWithdrawals);
    }

    [Fact]
    public void Failed_withdrawal_is_kept_for_later()
    {
        var rig = Shared();
        TurnOff(rig, ConsentWordings.Leaderboards);
        rig.Start();

        rig.Answer(0, "");

        Assert.Equal([ConsentKind.Leaderboards], rig.Save.PendingWithdrawals);
    }

    [Fact]
    public void Yes_given_again_deletes_first_then_sends_every_best_again()
    {
        var rig = Shared();
        TurnOff(rig, ConsentWordings.Leaderboards);
        rig.Leaderboards();

        var paths = new[] { rig.Start().Path, rig.Answer(200, Done)!.Path };

        Assert.Equal(["rest/v1/rpc/withdraw", "rest/v1/rpc/submit_scores"], paths);
    }

    // The upload's reply lands after the file it came from was deleted
    [Fact]
    public void Records_answered_after_recording_was_turned_off_move_nothing()
    {
        var rig = new ServerQueueTests.Rig();
        rig.PlayData();
        rig.AddRecord();
        rig.Start();
        rig.SignedIn();
        TurnOff(rig, ConsentWordings.PlayData);
        rig.PlayData();

        rig.Answer(200, """{"stored":1,"duplicates":0,"skipped":0}""");

        Assert.Equal(0, rig.Save.RecordsSent);
    }

    [Fact]
    public void Publish_answered_after_the_library_was_turned_off_is_not_kept()
    {
        var rig = new ServerQueueTests.Rig();
        rig.Library();
        rig.Queue.Send(LibraryCalls.Publish(new CustomLevel(Guid.NewGuid(), "x", TestMaps.Example(), DateTimeOffset.UnixEpoch), 3, 10));
        rig.Queue.Next();
        rig.SignedIn();
        TurnOff(rig, ConsentWordings.Library);

        rig.Answer(200, """{"outcome":"published"}""");

        Assert.Empty(rig.Save.Published);
    }
}
