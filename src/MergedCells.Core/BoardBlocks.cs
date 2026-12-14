namespace MergedCells.Core;

/// <summary>
/// The map cut into square blocks of squares, for drawing each block once. Block indices run in reading order
/// (block row times <see cref="Columns"/>, plus block column). Each piece of floor belongs to the block holding the
/// top-left square of its bounds, so a ring's block is never after the blocks of the pieces inside it.
/// </summary>
public sealed class BoardBlocks
{
    private readonly int mapRows;
    private readonly int mapColumns;
    private readonly int[][] pieces;
    // The squares each block draws on: its own, where twist marks go, and those its pieces cover, which can reach well
    // past the block
    private readonly CellRange[] reach;

    public BoardBlocks(BoardLayout layout, int size)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentOutOfRangeException.ThrowIfLessThan(size, 1);

        var map = layout.Map;
        var bounds = layout.Pieces.Select(piece => piece.Bounds).ToArray();
        Size = size;
        mapRows = map.Rows;
        mapColumns = map.Columns;
        Rows = (map.Rows + size - 1) / size;
        Columns = (map.Columns + size - 1) / size;

        var lists = Enumerable.Range(0, Count).Select(_ => new List<int>()).ToArray();
        for (var index = 0; index < bounds.Length; index++)
        {
            var topLeft = bounds[index].TopLeft;
            lists[topLeft.Row / size * Columns + topLeft.Column / size].Add(index);
        }
        pieces = lists.Select(list => list.ToArray()).ToArray();
        // A block's pieces start inside it, so they can only reach further down and right than its own squares
        reach = pieces
            .Select((indices, block) =>
            {
                var area = Area(block);
                return new CellRange(
                    area.Top,
                    area.Left,
                    indices.Select(index => bounds[index].BottomRight.Row).Append(area.Bottom).Max(),
                    indices.Select(index => bounds[index].BottomRight.Column).Append(area.Right).Max());
            })
            .ToArray();
    }

    /// <summary>Squares per block side.</summary>
    public int Size { get; }

    /// <summary>Blocks down.</summary>
    public int Rows { get; }

    /// <summary>Blocks across.</summary>
    public int Columns { get; }

    public int Count => Rows * Columns;

    /// <summary>The block's squares, clamped to the map.</summary>
    public CellRange Area(int block)
    {
        var top = block / Columns * Size;
        var left = block % Columns * Size;
        return new CellRange(top, left, Math.Min(top + Size, mapRows) - 1, Math.Min(left + Size, mapColumns) - 1);
    }

    /// <summary>Indices into <see cref="BoardLayout.Pieces"/> of the pieces the block draws, in that order.</summary>
    public IReadOnlyList<int> Pieces(int block) => pieces[block];

    /// <summary>The blocks whose squares overlap the range, in reading order.</summary>
    public IEnumerable<int> Overlapping(CellRange range)
    {
        for (var row = range.Top / Size; row <= range.Bottom / Size; row++)
        {
            for (var column = range.Left / Size; column <= range.Right / Size; column++)
            {
                yield return row * Columns + column;
            }
        }
    }

    /// <summary>
    /// The blocks that must be drawn to show the range, in reading order: those overlapping it, and those whose pieces
    /// reach into it.
    /// </summary>
    public IEnumerable<int> Drawing(CellRange range)
    {
        for (var block = 0; block < Count; block++)
        {
            var covered = reach[block];
            if (covered.Top <= range.Bottom && covered.Bottom >= range.Top
                && covered.Left <= range.Right && covered.Right >= range.Left)
            {
                yield return block;
            }
        }
    }

    /// <summary>
    /// Every block, nearest the range first: by the distance in blocks (the larger of rows and columns) from the blocks
    /// the range overlaps, ties in reading order.
    /// </summary>
    public IReadOnlyList<int> BuildOrder(CellRange range)
    {
        var top = range.Top / Size;
        var bottom = range.Bottom / Size;
        var left = range.Left / Size;
        var right = range.Right / Size;
        return Enumerable.Range(0, Count)
            .OrderBy(block =>
            {
                var row = block / Columns;
                var column = block % Columns;
                var rows = Math.Max(0, Math.Max(top - row, row - bottom));
                var columns = Math.Max(0, Math.Max(left - column, column - right));
                return Math.Max(rows, columns);
            })
            .ThenBy(block => block)
            .ToArray();
    }
}
