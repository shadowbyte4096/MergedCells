namespace MergedCells.Core.Tests;

public class MapEdgeTests
{
    private static Map Plain(int rows, int columns)
    {
        var regions = new int[rows, columns];
        for (var row = 0; row < rows; row++)
        {
            for (var column = 0; column < columns; column++)
            {
                regions[row, column] = row * columns + column;
            }
        }
        return Map.Create(regions, new(0, 0), new(rows - 1, columns - 1));
    }

    [Theory]
    [InlineData(3, 4, 8)]
    [InlineData(8, 8, 8)]
    [InlineData(9, 20, 8)]
    [InlineData(1, 5, 2)]
    public void Every_square_round_the_map_belongs_to_one_block(int rows, int columns, int blockSize)
    {
        var map = Plain(rows, columns);
        var blocks = new BoardBlocks(new BoardLayout(map), blockSize);
        var expected =
            from row in Enumerable.Range(-1, rows + 2)
            from column in Enumerable.Range(-1, columns + 2)
            let cell = new Cell(row, column)
            where !map.Contains(cell)
            select cell;

        var drawn = Enumerable.Range(0, blocks.Count).SelectMany(block => MapEdge.Around(map, blocks.Area(block)));

        Assert.Equal(expected, drawn.OrderBy(cell => cell.Row).ThenBy(cell => cell.Column));
    }
}
