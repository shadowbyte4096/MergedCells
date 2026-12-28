namespace MergedCells.Core;

/// <summary>
/// A yes taken back: the answer becomes a no, and what was sent under it goes from the server, as consent was the only
/// reason to hold it. The save lists the kind until the server confirms, so it works offline and outlives a restart.
/// </summary>
public static class Withdrawal
{
    // writeSave: whether the save was written. deleteRecords: the problem, or null once the records are gone. Returns
    // whether the server has something to delete
    public static bool Run(SaveGame save, ConsentWording wording, Func<bool> writeSave, Func<string?> deleteRecords)
    {
        ArgumentNullException.ThrowIfNull(save);
        ArgumentNullException.ThrowIfNull(wording);
        ArgumentNullException.ThrowIfNull(writeSave);
        ArgumentNullException.ThrowIfNull(deleteRecords);
        var given = save.ConsentTo(wording.Kind) is { Yes: true };
        save.SetConsent(wording.Kind, new Consent(false, wording.Version));
        // Only a device that has signed in can have sent anything
        var pending = given && save.Player is not null && save.SessionToken is not null;
        if (pending)
        {
            save.AddPendingWithdrawal(wording.Kind);
        }
        if (wording.Kind == ConsentKind.Library)
        {
            foreach (var level in save.Published.Keys.ToArray())
            {
                save.RemovePublished(level);
            }
        }
        if (wording.Kind != ConsentKind.PlayData)
        {
            writeSave();
            return pending;
        }
        var sent = save.RecordsSent;
        save.RecordsSent = 0;
        if (writeSave())
        {
            deleteRecords();
        }
        else
        {
            // The records stay, so the place in them does too
            save.RecordsSent = sent;
        }
        return pending;
    }

    // For each start: a records file that was in use when the switch went off, or when the region check turned the online
    // features off. The problem, or null
    public static string? DeleteLeftovers(SaveGame save, Func<string?> deleteRecords)
    {
        ArgumentNullException.ThrowIfNull(save);
        ArgumentNullException.ThrowIfNull(deleteRecords);
        return save.ConsentTo(ConsentKind.PlayData) is { Yes: true } ? null : deleteRecords();
    }
}
