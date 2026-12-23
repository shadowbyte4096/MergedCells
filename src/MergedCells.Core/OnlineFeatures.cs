namespace MergedCells.Core;

/// <summary>
/// Whether this device has the online features (play data, leaderboards, the library), which only some countries get. The
/// first run's region decides and the save keeps it, so a holiday changes nothing.
/// </summary>
public static class OnlineFeatures
{
    // writeSave: whether the save was written. deleteRecords: the problem, or null once the records are gone. Off also
    // deletes what an existing player sent
    public static bool Settle(SaveGame save, bool allowed, Func<bool> writeSave, Func<string?> deleteRecords)
    {
        ArgumentNullException.ThrowIfNull(save);
        ArgumentNullException.ThrowIfNull(writeSave);
        ArgumentNullException.ThrowIfNull(deleteRecords);
        if (save.Online is { } settled)
        {
            return settled;
        }
        save.Online = allowed;
        if (allowed)
        {
            writeSave();
            return true;
        }
        var given = Enum.GetValues<ConsentKind>()
            .Select(kind => (Kind: kind, Answer: save.ConsentTo(kind)))
            .Where(consent => consent.Answer is { Yes: true })
            .ToArray();
        foreach (var (kind, _) in given)
        {
            save.SetConsent(kind, null);
        }
        if (DataDeletion.Run(save, writeSave, deleteRecords).Outcome == DeletionOutcome.SaveNotWritten)
        {
            // Off for this run only: the next one settles it again, with the player still there to delete
            save.Online = null;
            foreach (var (kind, answer) in given)
            {
                save.SetConsent(kind, answer);
            }
        }
        return false;
    }

    public static bool CheckAgain(SaveGame save, bool allowed, Func<bool> writeSave)
    {
        ArgumentNullException.ThrowIfNull(save);
        ArgumentNullException.ThrowIfNull(writeSave);
        if (!allowed)
        {
            return false;
        }
        save.Online = true;
        if (writeSave())
        {
            return true;
        }
        save.Online = false;
        return false;
    }
}
