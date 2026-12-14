namespace MergedCells.Core;

/// <summary>A made-up level for the menus, and its best route.</summary>
public sealed record MenuBoard(Map Map, IReadOnlyList<Direction> Route);

/// <summary>
/// Makes tall boards whose best route works its way steadily down them, for the menus' moving background. Immutable and
/// reads nothing global, so it can run on any thread. It uses the generator's cutter and twist placer as they are.
/// </summary>
public sealed class MenuBoards
{
    // A pair is never so far apart that a jump leaves the screen, nor so near that it does nothing
    private const int NearestPairRows = 2;
    private const int FurthestPairRows = 6;

    private readonly MenuBoardConfig config;
    private readonly GeneratorConfig generator;

    public MenuBoards(MenuBoardConfig config, GeneratorConfig generator)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(generator);
        this.config = config;
        this.generator = generator;
    }

    /// <summary>
    /// The first board that fits the route rules, or null when none of the config's tries does. One seed always gives one
    /// board. Throws <see cref="OperationCanceledException"/> before any try once <paramref name="cancel"/> is cancelled.
    /// </summary>
    public MenuBoard? Make(MenuBoardShape shape, ChapterTwists twists, ulong seed, CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(twists);
        var random = new GameRandom(seed);
        var cutting = generator with { MaxStripPercent = Math.Clamp(config.MaxStripSquares * 100 / shape.Rows, 1, 100) };
        for (var attempt = 0; attempt < config.MaxTries; attempt++)
        {
            cancel.ThrowIfCancellationRequested();
            var map = Draw(shape, twists, cutting, random);
            var solution = Solver.Solve(map);
            if (solution.IsSolvable && Fits(map, solution.Path, twists))
            {
                return new MenuBoard(map, solution.Path);
            }
        }
        return null;
    }

    private Map Draw(MenuBoardShape shape, ChapterTwists twists, GeneratorConfig cutting, GameRandom random)
    {
        var start = new Cell(shape.LeadRows, random.Next(shape.Columns / 2));
        var end = new Cell(shape.LeadRows + shape.TravelRows, random.Next(shape.Columns / 2, shape.Columns));
        // Both work on squares, so the board is the left of one as wide as it is tall
        var cut = RegionCutter.Cut(shape.Rows, end, cutting, twists.Irregular, random);
        var densities = new TwistDensities(twists.Walls ? config.WallPercent : 0, 0, twists.Traps ? config.TrapPercent : 0);
        var (placed, _) = TwistPlacer.Place(shape.Rows, start, end, densities, cutting.MaxWallRun, random);

        var regions = new int[shape.Rows, shape.Columns];
        var tiles = new Tile[shape.Rows, shape.Columns];
        var free = new List<Cell>();
        for (var row = 0; row < shape.Rows; row++)
        {
            for (var column = 0; column < shape.Columns; column++)
            {
                var cell = new Cell(row, column);
                regions[row, column] = cut[row, column];
                tiles[row, column] = placed?[row, column] ?? Tile.None;
                if (tiles[row, column] == Tile.None && cell != start && cell != end)
                {
                    free.Add(cell);
                }
            }
        }
        return Map.Create(RegionGrids.Normalise(regions), start, end, tiles, twists.Teleporters ? Pairs(shape, free, random) : []);
    }

    private List<TeleporterPair> Pairs(MenuBoardShape shape, List<Cell> free, GameRandom random)
    {
        var wanted = Math.Clamp(shape.Rows * shape.Columns * config.TeleporterPercent / 200, 1, TeleporterLetters.Count);
        var pairs = new List<TeleporterPair>(wanted);
        for (var i = 0; i < wanted && free.Count > 0; i++)
        {
            var first = Take(free, free[random.Next(free.Count)]);
            var partners = free.Where(cell => Math.Abs(cell.Row - first.Row) is >= NearestPairRows and <= FurthestPairRows).ToList();
            if (partners.Count > 0)
            {
                pairs.Add(new TeleporterPair(first, Take(free, partners[random.Next(partners.Count)])));
            }
        }
        return pairs;
    }

    private static Cell Take(List<Cell> free, Cell cell)
    {
        free.Remove(cell);
        return cell;
    }

    private bool Fits(Map map, IReadOnlyList<Direction> route, ChapterTwists twists)
    {
        if (route.Count < config.MinMoves)
        {
            return false;
        }
        var at = map.Start;
        var lowest = at.Row;
        var teleports = false;
        foreach (var direction in route)
        {
            var slide = map.Trace(at, direction);
            at = slide.Result.Stop;
            teleports |= slide.Runs.Count > 1;
            var highest = slide.Runs.Min(run => Math.Min(run.From.Row, run.To.Row));
            var deepest = slide.Runs.Max(run => Math.Max(run.From.Row, run.To.Row));
            if (lowest - highest > config.MaxClimbRows || deepest - lowest > config.MaxDropRows)
            {
                return false;
            }
            lowest = Math.Max(lowest, deepest);
        }
        return teleports || !twists.Teleporters;
    }
}
