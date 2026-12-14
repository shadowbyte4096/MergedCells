namespace MergedCells.Core.Tests;

// The menu boards' numbers for tests, independent of the shipped file so tuning it never breaks them
internal static class MenuBoardConfigs
{
    public static MenuBoardConfig With(
        int strengthPercent = 50,
        double squareSize = 72,
        double driftSquaresPerSecond = 1.1,
        int slowestPercent = 25,
        int fastestPercent = 150,
        double easeSeconds = 0.8,
        int reachRows = 4,
        double pauseSeconds = 0.75,
        double endSeconds = 1.2,
        double fadeSeconds = 1,
        int travelRows = 29,
        int maxStripSquares = 8,
        int minMoves = 14,
        int maxClimbRows = 2,
        int maxDropRows = 6,
        int wallPercent = 6,
        int trapPercent = 5,
        int teleporterPercent = 4,
        int maxTries = 2000) => new()
    {
        StrengthPercent = strengthPercent,
        SquareSize = squareSize,
        DriftSquaresPerSecond = driftSquaresPerSecond,
        SlowestPercent = slowestPercent,
        FastestPercent = fastestPercent,
        EaseSeconds = easeSeconds,
        ReachRows = reachRows,
        PauseSeconds = pauseSeconds,
        EndSeconds = endSeconds,
        FadeSeconds = fadeSeconds,
        TravelRows = travelRows,
        MaxStripSquares = maxStripSquares,
        MinMoves = minMoves,
        MaxClimbRows = maxClimbRows,
        MaxDropRows = maxDropRows,
        WallPercent = wallPercent,
        TrapPercent = trapPercent,
        TeleporterPercent = teleporterPercent,
        MaxTries = maxTries,
    };
}
