namespace MergedCells.Core;

/// <summary>The config's <c>routes</c> group: the par route replay after New map, and the editor's route counts.</summary>
public sealed record RoutesConfig
{
    public required double ReplayPauseSeconds { get; init; }

    public required double ReplayHoldSeconds { get; init; }

    // Move counts shown in the editor, from par up
    public required int EditorColumns { get; init; }

    public void CheckRanges()
    {
        ConfigSeconds.Check(ReplayPauseSeconds, "routes.replayPauseSeconds");
        ConfigSeconds.Check(ReplayHoldSeconds, "routes.replayHoldSeconds");
        if (EditorColumns is < 2 or > 10)
        {
            throw new ArgumentOutOfRangeException("routes.editorColumns", EditorColumns, "Must be 2 to 10.");
        }
    }
}

internal static class ConfigSeconds
{
    // Finite, above 0 and at most 10: longer would read as the game hanging
    public static void Check(double seconds, string name)
    {
        if (!double.IsFinite(seconds) || seconds <= 0 || seconds > 10)
        {
            throw new ArgumentOutOfRangeException(name, seconds, "Must be above 0 and at most 10.");
        }
    }
}
