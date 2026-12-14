namespace MergedCells.Core;

// The neighbour rule walls and sticky squares share: which of a square's eight neighbours it joins into one shape with
internal static class JoinedSides
{
    public static WallSides Of(Cell cell, Func<Cell, bool> joins)
    {
        var sides = WallSides.None;
        if (joins(new Cell(cell.Row - 1, cell.Column)))
        {
            sides |= WallSides.Up;
        }
        if (joins(new Cell(cell.Row, cell.Column + 1)))
        {
            sides |= WallSides.Right;
        }
        if (joins(new Cell(cell.Row + 1, cell.Column)))
        {
            sides |= WallSides.Down;
        }
        if (joins(new Cell(cell.Row, cell.Column - 1)))
        {
            sides |= WallSides.Left;
        }
        sides |= Diagonal(joins, sides, WallSides.Up | WallSides.Left, cell.Row - 1, cell.Column - 1, WallSides.UpLeft);
        sides |= Diagonal(joins, sides, WallSides.Up | WallSides.Right, cell.Row - 1, cell.Column + 1, WallSides.UpRight);
        sides |= Diagonal(joins, sides, WallSides.Down | WallSides.Right, cell.Row + 1, cell.Column + 1, WallSides.DownRight);
        sides |= Diagonal(joins, sides, WallSides.Down | WallSides.Left, cell.Row + 1, cell.Column - 1, WallSides.DownLeft);
        return sides;
    }

    // A diagonal changes the square's shape only when both sides next to it are joined; dropped otherwise, squares
    // that look alike get the same value
    private static WallSides Diagonal(
        Func<Cell, bool> joins, WallSides sides, WallSides both, int row, int column, WallSides diagonal) =>
        (sides & both) == both && joins(new Cell(row, column)) ? diagonal : WallSides.None;
}
