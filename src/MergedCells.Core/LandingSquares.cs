namespace MergedCells.Core;

// The squares a tutorial level marks: each one a swipe from here ends on. A swipe that goes nowhere, or that a trap
// catches, has none
public static class LandingSquares
{
    public static IReadOnlyList<Cell> From(Map map, Cell from)
    {
        ArgumentNullException.ThrowIfNull(map);
        var squares = new List<Cell>();
        foreach (var direction in Solver.Directions)
        {
            var slide = map.Slide(from, direction);
            if (!slide.Trapped && slide.Stop != from && !squares.Contains(slide.Stop))
            {
                squares.Add(slide.Stop);
            }
        }
        return squares;
    }
}
