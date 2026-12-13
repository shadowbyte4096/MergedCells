namespace MergedCells.Core;

/// <summary>The music's phrases, by their files' names in <c>audio/music/</c> without <c>.wav</c>.</summary>
public static class MusicPhrases
{
    public static IReadOnlyList<string> All { get; } = [.. Enumerable.Range(1, 6).Select(number => $"drift-{number}")];
}
