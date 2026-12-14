namespace MergedCells.Core;

public static class PageMix
{
    /// <summary>
    /// How strongly a page's board shows, from 0 to 1, with the pages pulled to <paramref name="position"/>: a page's number
    /// at rest, between two numbers mid-swipe. The boards stay put and mix, so past the first or last page nothing fades.
    /// </summary>
    public static double Share(double position, int page, int pages) =>
        Math.Max(0, 1 - Away(position, page, pages));

    /// <summary>Whether a page is near enough to have a board made for it: the one at rest and its neighbours.</summary>
    public static bool Wants(double position, int page, int pages) => Away(position, page, pages) <= 1;

    /// <summary>Whether a page keeps a board it has: until it's two away, as a pull that turns back wants it again.</summary>
    public static bool Keeps(double position, int page, int pages) => Away(position, page, pages) < 2;

    public static double Away(double position, int page, int pages) => Math.Abs(Math.Clamp(position, 0, pages - 1) - page);
}
