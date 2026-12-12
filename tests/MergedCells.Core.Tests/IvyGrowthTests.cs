using static MergedCells.Core.Tests.TestMaps;

namespace MergedCells.Core.Tests;

public class IvyGrowthTests
{
    private static readonly DecorConfig Decor = new()
    {
        BackgroundLightPercent = 15,
        BackgroundDarkPercent = 18,
        BackgroundMarginPercent = 40,
        IvySquaresPerClump = 2,
        IvyMinLeaves = 4,
        IvySpillPercent = 33,
        IvyLeafMinPercent = 15,
        IvyLeafMaxPercent = 27,
        IvyStemsMin = 4,
        IvyStemsMax = 6,
        TrailLoopSeconds = 1.6,
    };

    // How far past the spill a leaf's tip may reach, as the growth allows it
    private const double TipAllowance = 0.12;

    // An L beside the start, a trap and a teleporter, a 2×2 block under the pair's other square, a straight run of four
    // and a lone wall above the end
    private static Map Garden()
    {
        (int Row, int Column)[] walls = [(1, 0), (1, 1), (1, 2), (2, 2), (3, 2), (5, 5), (5, 6), (6, 5), (6, 6), (8, 1), (8, 2), (8, 3), (8, 4), (7, 8)];
        var tiles = Walls(9, 9, walls);
        tiles[2, 1] = Tile.Trap;
        return Map.Create(Singles(9, 9), new(0, 0), new(8, 8), tiles, [Pair(0, 2, 4, 5)]);
    }

    [Fact]
    public void Same_map_grows_the_same_plan()
    {
        Assert.Equal(Flatten(IvyGrowth.Grow(Garden(), Decor)), Flatten(IvyGrowth.Grow(Garden(), Decor)));
    }

    [Fact]
    public void Map_without_walls_grows_nothing()
    {
        var plan = IvyGrowth.Grow(Map.Create(Singles(4, 4), new(0, 0), new(3, 3)), Decor);

        Assert.Equal((0, 0), (plan.Stems.Count, plan.Leaves.Count));
    }

    [Fact]
    public void Every_wall_square_has_its_minimum_of_leaves()
    {
        var map = Garden();
        var plan = IvyGrowth.Grow(map, Decor);

        Assert.All(WallSquares(map), wall => Assert.True(
            plan.Leaves.Count(leaf => SquareOf(Centre(leaf)) == wall) >= Decor.IvyMinLeaves,
            $"Wall {wall} has too few leaves."));
    }

    [Fact]
    public void Nothing_lies_on_a_mark()
    {
        var map = Garden();
        var marks = Marks(map);

        Assert.All(Points(IvyGrowth.Grow(map, Decor)), point => Assert.DoesNotContain(SquareOf(point), marks));
    }

    [Fact]
    public void Wall_hemmed_in_by_marks_still_grows_ivy_on_itself()
    {
        var tiles = Walls(5, 5, (2, 2));
        tiles[1, 2] = Tile.Trap;
        var map = Map.Create(Singles(5, 5), new(0, 0), new(3, 2), tiles, [Pair(2, 1, 2, 3)]);
        var plan = IvyGrowth.Grow(map, Decor);

        Assert.Equal(
            (true, true),
            (plan.Leaves.Count(leaf => SquareOf(Centre(leaf)) == new Cell(2, 2)) >= Decor.IvyMinLeaves,
                Points(plan).All(point => !Marks(map).Contains(SquareOf(point)))));
    }

    // Any tile but a wall is a mark the player reads, so a twist added later is kept clear without naming it here
    [Fact]
    public void Nothing_lies_on_any_other_tile()
    {
        var tiles = Walls(8, 8, (3, 3), (3, 4), (4, 3), (4, 4));
        var sticky = new List<Cell>();
        for (var row = 2; row <= 5; row++)
        {
            for (var column = 2; column <= 5; column++)
            {
                if (tiles[row, column] != Tile.Wall)
                {
                    tiles[row, column] = Tile.Sticky;
                    sticky.Add(new Cell(row, column));
                }
            }
        }
        var map = Map.Create(Singles(8, 8), new(0, 0), new(7, 7), tiles);

        Assert.All(Points(IvyGrowth.Grow(map, Decor)), point => Assert.DoesNotContain(SquareOf(point), sticky));
    }

    [Fact]
    public void Nothing_grows_off_the_map()
    {
        var walls = new List<(int, int)>();
        for (var i = 1; i < 6; i++)
        {
            walls.AddRange([(0, i), (i, 0), (5, i - 1), (i - 1, 5)]);
        }
        var map = Map.Create(Singles(6, 6), new(0, 0), new(5, 5), Walls(6, 6, walls.Distinct().Where(wall => wall != (0, 0) && wall != (5, 5)).ToArray()));

        Assert.All(Points(IvyGrowth.Grow(map, Decor)), point => Assert.True(
            point.Row >= 0 && point.Column >= 0 && point.Row <= map.Rows && point.Column <= map.Columns, $"{point} is off the map."));
    }

    [Fact]
    public void Nothing_reaches_past_the_spill()
    {
        var map = Garden();
        var walls = WallSquares(map);

        Assert.All(Points(IvyGrowth.Grow(map, Decor)), point => Assert.True(
            walls.Min(wall => DistanceTo(wall, point)) <= Decor.IvySpillPercent / 100.0 + TipAllowance, $"{point} reaches too far."));
    }

    [Fact]
    public void Most_leaves_lie_on_walls()
    {
        var map = Garden();
        var plan = IvyGrowth.Grow(map, Decor);
        var walls = WallSquares(map);

        Assert.True(plan.Leaves.Count(leaf => walls.Contains(SquareOf(Centre(leaf)))) >= 0.7 * plan.Leaves.Count);
    }

    [Fact]
    public void A_far_wall_leaves_a_clump_alone()
    {
        var near = Map.Create(Singles(12, 12), new(0, 0), new(11, 11), Walls(12, 12, (1, 1), (1, 2), (1, 3)));
        var both = Map.Create(Singles(12, 12), new(0, 0), new(11, 11), Walls(12, 12, (1, 1), (1, 2), (1, 3), (10, 9)));
        Cell[] group = [new(1, 1), new(1, 2), new(1, 3)];

        Assert.Equal(Flatten(IvyGrowth.Grow(near, Decor), group), Flatten(IvyGrowth.Grow(both, Decor), group));
    }

    private static int[,] Singles(int rows, int columns)
    {
        var regions = new int[rows, columns];
        for (var row = 0; row < rows; row++)
        {
            for (var column = 0; column < columns; column++)
            {
                regions[row, column] = row * columns + column + 1;
            }
        }
        return regions;
    }

    private static HashSet<Cell> WallSquares(Map map)
    {
        var walls = new HashSet<Cell>();
        for (var row = 0; row < map.Rows; row++)
        {
            for (var column = 0; column < map.Columns; column++)
            {
                if (map.TileAt(new Cell(row, column)) == Tile.Wall)
                {
                    walls.Add(new Cell(row, column));
                }
            }
        }
        return walls;
    }

    private static HashSet<Cell> Marks(Map map)
    {
        var marks = new HashSet<Cell> { map.Start, map.End };
        for (var row = 0; row < map.Rows; row++)
        {
            for (var column = 0; column < map.Columns; column++)
            {
                if (map.TileAt(new Cell(row, column)) == Tile.Trap)
                {
                    marks.Add(new Cell(row, column));
                }
            }
        }
        foreach (var pair in map.Teleporters)
        {
            marks.Add(pair.First);
            marks.Add(pair.Second);
        }
        return marks;
    }

    private static IvyPoint Centre(IvyLeafSpot leaf) => Along(leaf, 0.5);

    private static IvyPoint Along(IvyLeafSpot leaf, double fraction) =>
        new(leaf.Base.Row + Math.Sin(leaf.Angle) * leaf.Size * fraction, leaf.Base.Column + Math.Cos(leaf.Angle) * leaf.Size * fraction);

    // Every stem point, and each leaf's base, middle and tip
    private static IEnumerable<IvyPoint> Points(IvyPlan plan) =>
        plan.Stems.SelectMany(stem => stem.Points).Concat(plan.Leaves.SelectMany(leaf => new[] { leaf.Base, Centre(leaf), Along(leaf, 1) }));

    private static Cell SquareOf(IvyPoint point) => new((int)Math.Floor(point.Row), (int)Math.Floor(point.Column));

    private static double DistanceTo(Cell square, IvyPoint point)
    {
        var dRow = Math.Max(Math.Max(square.Row - point.Row, point.Row - (square.Row + 1)), 0);
        var dColumn = Math.Max(Math.Max(square.Column - point.Column, point.Column - (square.Column + 1)), 0);
        return Math.Sqrt(dRow * dRow + dColumn * dColumn);
    }

    private static string Flatten(IvyPlan plan, IReadOnlyCollection<Cell>? from = null) => string.Join(
        "|",
        plan.Stems.Where(stem => from is null || from.Contains(stem.From))
            .Select(stem => $"{stem.From}{stem.Main}:{string.Join(";", stem.Points)}")
            .Concat(plan.Leaves.Where(leaf => from is null || from.Contains(leaf.From))
                .Select(leaf => $"{leaf.From}{leaf.Base}{leaf.Angle}{leaf.Size}{leaf.Tone}")));
}
