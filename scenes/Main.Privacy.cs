using System;
using Godot;
using MergedCells.Core;

namespace MergedCells;

// Consent: the one-time ask on the mode select, the "Privacy and data" page's switches, and "Delete my data"
public partial class Main
{
    // An ask closed unanswered comes back at most once per run
    private bool askDismissed;

    private void WireConsent(ModeSelect menu)
    {
        menu.Consent.AnswerGuardSeconds = GameConfigFile.Current.Privacy.AskGuardSeconds;
        menu.Consent.Answered += (wording, yes) =>
        {
            Answer(wording, yes);
            // An answer the save couldn't keep holds for this run only, so the mode select says the save isn't being written
            menu.ShowSaveNotice(SaveGameFile.Notice);
            AskNext(menu);
        };
        menu.Consent.Dismissed += () =>
        {
            askDismissed = true;
            GD.Print("Consent: ask closed unanswered");
        };
        // The first mode select opens under the intro, so the ask waits for it to end
        if (intro is { Playing: true })
        {
            intro.Finished += () =>
            {
                if (screen == menu)
                {
                    AskNext(menu);
                }
            };
        }
        else
        {
            AskNext(menu);
        }
    }

    private void AskNext(ModeSelect menu)
    {
        // A save that can't be written couldn't keep the answer, so the ask would come back every run
        if (!online || askDismissed || !SaveGameFile.CanWrite)
        {
            return;
        }
        var save = SaveGameFile.Current;
        if (Consents.NextToAsk(save, ConsentWordings.AtStart) is not { } wording)
        {
            return;
        }
        var changed = save.ConsentTo(wording.Kind) is { Yes: true };
        GD.Print($"Consent: asking about {wording.Kind}{(changed ? ", its wording changed" : "")}");
        menu.Consent.Ask(wording, changed);
    }

    private static void OnConsentChosen(SettingsSheet sheet, ConsentWording wording, bool on)
    {
        var deleting = SaveGameFile.CanWrite && Answer(wording, on);
        sheet.Refresh();
        if (deleting)
        {
            sheet.ShowDeleteResult("Turned off. What was sent will be deleted as soon as the game reaches the server.");
        }
    }

    // A yes sends what's waiting at once, as the wording says. A no after a yes deletes what was sent under it: returns
    // whether the server has any of it
    private static bool Answer(ConsentWording wording, bool yes)
    {
        var deleting = false;
        if (yes)
        {
            Consents.Answer(SaveGameFile.Current, wording, true, Guid.NewGuid);
            SaveGameFile.Save();
        }
        else
        {
            deleting = Withdrawal.Run(SaveGameFile.Current, wording, SaveGameFile.Save, PlayRecordFiles.Delete);
        }
        GD.Print($"Consent: {wording.Kind} {(yes ? "yes" : "no")} (wording {wording.Version}){(deleting ? ", deleting what was sent" : "")}");
        if (yes || deleting)
        {
            WakeServer(force: true);
        }
        return deleting;
    }

    // The player ID and the records on this phone; every answer stays, so a yes still standing records and shares under a
    // new ID. The old ID goes into the save's pending deletions until the server confirms, never back into the save's
    // player, or a visit still open would write and upload under it (see Consents.MayKeep)
    private static void DeleteMyData(SettingsSheet sheet)
    {
        if (!SaveGameFile.CanWrite)
        {
            return;
        }
        var recorded = PlayRecordFiles.Count;
        var player = SaveGameFile.Current.Player;
        // The server deletes the levels this phone published with the player, so the line says so
        var published = SaveGameFile.Current.Published.Count > 0;
        var result = DataDeletion.Run(SaveGameFile.Current, SaveGameFile.Save, PlayRecordFiles.Delete);
        GD.Print($"Play data: delete {result.Outcome} ({recorded} records{(result.ServerPending ? ", the server's copy pending" : "")})");
        sheet.Refresh();
        if (result.Outcome == DeletionOutcome.SaveNotWritten)
        {
            sheet.ShowDeleteResult("Nothing was deleted: the save can't be written. Try again later.");
            return;
        }
        var what = recorded switch
        {
            0 => "your random ID",
            1 => "1 map and your random ID",
            _ => $"{recorded} maps and your random ID",
        };
        string Done(string where) => result.Outcome == DeletionOutcome.RecordsKept
            ? $"Your random ID is deleted{where}, but the maps on this phone couldn't be ({result.Problem?.TrimEnd('.')})."
            : $"Deleted {what}{where}.";
        // A yes still standing shares the bests again under the new ID (decided in chunk 33)
        var again = Consents.IsGiven(SaveGameFile.Current.ConsentTo(ConsentKind.Leaderboards), ConsentWordings.Leaderboards)
            ? " \"Share my scores\" is still on, so your best moves will be shared again under a new random ID."
            : "";
        if (!result.ServerPending)
        {
            sheet.ShowDeleteResult(Done("") + again);
            return;
        }
        var offline = Done(" on this phone") + " The server's copy will be deleted the next time you're online."
            + (published ? " So will the levels you published to the library." : "") + again;
        // With no queue for the run, or one that has stopped, no answer would ever replace "Asking the server"
        if (server is null || server.IsStopped)
        {
            sheet.ShowDeleteResult(offline);
            return;
        }
        sheet.ShowDeleteResult(Done(" on this phone") + " Asking the server to delete what was sent…" + again);
        AwaitServerDeletion(
            sheet,
            player!.Value,
            Done(", here and on the server") + (published ? " Levels you published are removed from the library." : "") + again,
            offline);
    }
}
