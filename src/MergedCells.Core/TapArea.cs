namespace MergedCells.Core;

/// <summary>A rectangle in viewport units; it holds its low edges and not its high ones, as Godot's <c>Rect2.HasPoint</c> does.</summary>
public readonly record struct TapBox(double X, double Y, double Width, double Height)
{
    public bool Contains(double x, double y) => x >= X && x < X + Width && y >= Y && y < Y + Height;
}

/// <summary>
/// The area a small button answers: grown evenly about its centre to at least the minimum each way (Android's 48 dp), then
/// kept inside its bar, so it never reaches over the board, and never smaller than the button itself.
/// </summary>
public static class TapArea
{
    public static TapBox Padded(TapBox button, double min, TapBox bounds)
    {
        var (left, width) = Grow(button.X, button.Width, min);
        var (top, height) = Grow(button.Y, button.Height, min);
        var clippedLeft = Math.Min(button.X, Math.Max(left, bounds.X));
        var clippedTop = Math.Min(button.Y, Math.Max(top, bounds.Y));
        var clippedRight = Math.Max(button.X + button.Width, Math.Min(left + width, bounds.X + bounds.Width));
        var clippedBottom = Math.Max(button.Y + button.Height, Math.Min(top + height, bounds.Y + bounds.Height));
        return new TapBox(clippedLeft, clippedTop, clippedRight - clippedLeft, clippedBottom - clippedTop);
    }

    private static (double Start, double Length) Grow(double start, double length, double min) =>
        length >= min ? (start, length) : (start - (min - length) / 2, min);
}
