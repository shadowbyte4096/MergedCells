using System;
using Godot;
using MergedCells.Core;

namespace MergedCells;

// The server: campaign bests, play records and "Delete my data", sent only while the player's answers allow (see
// docs/systems/server.md). Off when the config has no url or the save can't be written, since a run that can't keep its
// session or player ID would make ones nobody can delete
public partial class Main
{
    private static ServerQueue server;

    // For the run: a save that couldn't keep the answer has none
    private static bool online;

    // The "Privacy and data" page whose delete line waits to hear from the server, and what it says then
    private static SettingsSheet deletionSheet;
    private static Guid deletionPlayer;
    private static string deletionConfirmedLine;
    private static string deletionOfflineLine;

    private static void SettleOnline()
    {
        online = OnlineFeatures.Settle(SaveGameFile.Current, Region.OffersOnline(), SaveGameFile.Save, PlayRecordFiles.Delete);
        GD.Print($"Online features: {(online ? "on" : "off")}");
        // A save that can't be written may only be out of reach for now, with a yes in it
        if (SaveGameFile.CanWrite && PlayRecordFiles.Exists)
        {
            Withdrawal.DeleteLeftovers(SaveGameFile.Current, PlayRecordFiles.Delete);
        }
    }

    // The settings page's "Check again"
    private void CheckOnlineAgain(SettingsSheet sheet)
    {
        online = SaveGameFile.CanWrite && OnlineFeatures.CheckAgain(SaveGameFile.Current, Region.OffersOnline(), SaveGameFile.Save);
        GD.Print($"Online features: {(online ? "on" : "off")} (checked again)");
        if (online)
        {
            StartServer();
        }
        sheet.Refresh();
        if (!online)
        {
            sheet.ShowStillOffline();
        }
    }

    private void StartServer()
    {
        // Offline, only a deletion still owed may contact the server
        if (server is not null || (!online && SaveGameFile.Current.PendingDeletions.Count == 0))
        {
            return;
        }
        var config = GameConfigFile.Current.Server;
        if (!config.IsOn)
        {
            GD.Print("Server: off (no url in the config)");
            return;
        }
        if (!SaveGameFile.CanWrite)
        {
            GD.Print("Server: off (the save can't be written)");
            return;
        }
        server = new ServerQueue(
            config,
            SaveGameFile.Current,
            campaign.Levels,
            PlayRecordFiles.ReadFrom,
            PlayRecordFiles.EndsAt,
            PlayRecordFiles.Delete,
            SaveGameFile.Save,
            Guid.NewGuid,
            () => DateTimeOffset.UtcNow,
            line => GD.Print($"Server: {line}"));
        server.DeletionConfirmed += OnServerDeleted;
        server.RoundEnded += OnServerRoundEnded;
        var link = new ServerLink { Name = "ServerLink" };
        AddChild(link);
        link.Start(server, config);
        GD.Print($"Server: on ({config.Url})");
        WakeServer();
    }

    // The results card's chart: only while leaderboards are shared and the server is on and not stopped for the run, since
    // otherwise nothing could ever load. The save's best is already this finish's, as RecordFinish runs first
    private static LeaderboardSource LeaderboardFor(Level level)
    {
        if (!online || server is null || server.IsStopped
            || !Consents.IsGiven(SaveGameFile.Current.ConsentTo(ConsentKind.Leaderboards), ConsentWordings.Leaderboards)
            || SaveGameFile.Current.BestMoves(level) is null)
        {
            return null;
        }
        // A hinted best isn't on the leaderboard, so the chart shows no column as the player's
        var axis = SpreadAxis.Of(level.Par, SaveGameFile.Current.LeaderboardBest(level), GameConfigFile.Current.Leaderboard.Columns);
        return new LeaderboardSource(server.Fetch(level.Id, LevelFingerprint.Of(level)), axis);
    }

    // force: the player asked for it (a yes, "Delete my data"), so it doesn't wait out a failed round's gap
    private static void WakeServer(bool force = false) => server?.Wake(force);

    // Off at once when there's no queue for the run (no url, or the save can't be written)
    private static CallHandle<T> SendCall<T>(ServerCall<T> call)
        where T : class => server is null ? CallHandle<T>.Off() : server.Send(call);

    private static void AwaitServerDeletion(SettingsSheet sheet, Guid player, string confirmed, string offline)
    {
        deletionSheet = sheet;
        deletionPlayer = player;
        deletionConfirmedLine = confirmed;
        deletionOfflineLine = offline;
        WakeServer(force: true);
    }

    private static void OnServerDeleted(Guid player)
    {
        if (player == deletionPlayer)
        {
            ShowServerDeletion(deletionConfirmedLine);
        }
    }

    // A deletion goes first in its round, so a round that finished has confirmed it
    private static void OnServerRoundEnded(bool finished)
    {
        if (!finished)
        {
            ShowServerDeletion(deletionOfflineLine);
        }
        deletionSheet = null;
    }

    private static void ShowServerDeletion(string line)
    {
        if (deletionSheet is not null && GodotObject.IsInstanceValid(deletionSheet))
        {
            deletionSheet.UpdateDeleteResult(line);
        }
        deletionSheet = null;
    }
}
