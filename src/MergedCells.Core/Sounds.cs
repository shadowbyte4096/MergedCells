namespace MergedCells.Core;

/// <summary>Every sound the game plays, by its file's name in <c>audio/</c> without <c>.wav</c>.</summary>
public static class Sounds
{
    /// <summary>How many block colours have a note of their own.</summary>
    public const int Notes = 5;

    public const string Trap = "trap";

    public const string Undo = "undo";

    public const string Restart = "restart";

    public const string Coins = "coins";

    public const string Chapter = "chapter";

    public static IReadOnlyList<string> All { get; } =
    [
        .. Enumerable.Range(0, Notes).Select(Stop),
        .. Enumerable.Range(0, Notes).Select(TeleportIn),
        .. Enumerable.Range(0, Notes).Select(TeleportOut),
        .. Enumerable.Range(1, 3).Select(Star),
        Trap, Undo, Restart, Coins, Chapter,
    ];

    /// <summary>The note of a block's colour (its index from <see cref="RectangleColoring"/>); a sixth colour starts again.</summary>
    public static string Stop(int color) => $"stop-{Note(color)}";

    public static string TeleportIn(int color) => $"teleport-in-{Note(color)}";

    public static string TeleportOut(int color) => $"teleport-out-{Note(color)}";

    /// <summary>Star 1, 2 or 3 landing; the third adds a chord.</summary>
    public static string Star(int number)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(number, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(number, 3);
        return $"star-{number}";
    }

    private static int Note(int color)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(color);
        return color % Notes;
    }
}
