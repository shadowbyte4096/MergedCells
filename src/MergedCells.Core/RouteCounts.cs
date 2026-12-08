using System.Globalization;

namespace MergedCells.Core;

public static class RouteCounts
{
    // Larger counts show as "999+": past that the number says nothing more to someone building a level
    public const long Shown = 999;

    public static string Text(long count) =>
        count > Shown ? string.Create(CultureInfo.InvariantCulture, $"{Shown}+") : count.ToString(CultureInfo.InvariantCulture);
}
