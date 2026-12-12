namespace MergedCells.Core;

internal static class Easing
{
    // Fast, then settling; held at 0 before the start and at 1 after the end
    public static double Out(double part)
    {
        var left = 1 - Math.Clamp(part, 0, 1);
        return 1 - left * left * left;
    }
}
