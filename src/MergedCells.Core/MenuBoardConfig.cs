namespace MergedCells.Core;

/// <summary>The config's <c>menuBoard</c> group: the made-up level that scrolls by behind the main menu and the level select.</summary>
public sealed record MenuBoardConfig
{
    // How much of each board colour shows over the background
    public required int StrengthPercent { get; init; }

    // In viewport units (the 720-wide base); the squares stretch to fill the width exactly
    public required double SquareSize { get; init; }

    public required double DriftSquaresPerSecond { get; init; }

    // Shares of the drift, while the player is furthest above its place and furthest below it
    public required int SlowestPercent { get; init; }

    public required int FastestPercent { get; init; }

    public required double EaseSeconds { get; init; }

    // How far below its place the player may stop; a longer slide waits for the board
    public required int ReachRows { get; init; }

    public required double PauseSeconds { get; init; }

    // The rest on the end square before the next board fades in
    public required double EndSeconds { get; init; }

    public required double FadeSeconds { get; init; }

    // From the start's row to the end's
    public required int TravelRows { get; init; }

    public required int MaxStripSquares { get; init; }

    public required int MinMoves { get; init; }

    // How far the route may climb above, and drop below, the lowest row it has reached
    public required int MaxClimbRows { get; init; }

    public required int MaxDropRows { get; init; }

    public required int WallPercent { get; init; }

    public required int TrapPercent { get; init; }

    public required int TeleporterPercent { get; init; }

    public required int MaxTries { get; init; }

    public void CheckRanges()
    {
        Within(StrengthPercent, 0, 100, "strengthPercent");
        Within(SquareSize, 40, 200, "squareSize");
        AboveZero(DriftSquaresPerSecond, "driftSquaresPerSecond");
        Within(SlowestPercent, 1, 100, "slowestPercent");
        Within(FastestPercent, 100, 500, "fastestPercent");
        AboveZero(EaseSeconds, "easeSeconds");
        Within(ReachRows, 1, 10, "reachRows");
        AboveZero(PauseSeconds, "pauseSeconds");
        AboveZero(EndSeconds, "endSeconds");
        AboveZero(FadeSeconds, "fadeSeconds");
        Within(TravelRows, 10, 100, "travelRows");
        Within(MaxStripSquares, 2, 20, "maxStripSquares");
        Within(MinMoves, 1, 100, "minMoves");
        Within(MaxClimbRows, 0, 10, "maxClimbRows");
        Within(MaxDropRows, 1, 20, "maxDropRows");
        Within(WallPercent, 0, 30, "wallPercent");
        Within(TrapPercent, 0, 30, "trapPercent");
        Within(TeleporterPercent, 0, 30, "teleporterPercent");
        Within(MaxTries, 1, 100_000, "maxTries");
    }

    private static void Within(double value, double min, double max, string name) =>
        Check(value >= min && value <= max, value, name, $"Must be {min} to {max}.");

    private static void AboveZero(double value, string name) => Check(value is > 0 and <= 10, value, name, "Must be above 0 and at most 10.");

    private static void Check(bool met, double value, string name, string rule)
    {
        if (!met)
        {
            throw new ArgumentOutOfRangeException("menuBoard." + name, value, rule);
        }
    }
}
