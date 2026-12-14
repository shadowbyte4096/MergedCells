namespace MergedCells.Core;

/// <summary>
/// A menu board's size: squares that fill the screen's width, and enough rows before the start and after the end that its
/// top and bottom never show, wherever on the screen the player's place is.
/// </summary>
public readonly record struct MenuBoardShape(int Columns, int LeadRows, int TravelRows)
{
    private const int FewestColumns = 4;

    public int Rows => 2 * LeadRows + TravelRows + 1;

    public static MenuBoardShape For(double width, double height, MenuBoardConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        var columns = Math.Max(FewestColumns, (int)Math.Round(width / config.SquareSize));
        var shape = new MenuBoardShape(columns, Lead(columns), config.TravelRows);
        // The board is cut from a square as tall as it is, so a very wide screen gets fewer, larger squares
        while (shape.Columns > shape.Rows)
        {
            shape = new MenuBoardShape(shape.Rows, Lead(shape.Rows), config.TravelRows);
        }
        return shape;

        int Lead(int across) => (int)Math.Ceiling(height * across / width) + config.ReachRows;
    }

    public double SquareSize(double width) => width / Columns;
}
