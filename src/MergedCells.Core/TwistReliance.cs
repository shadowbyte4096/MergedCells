namespace MergedCells.Core;

// The kinds of twist reliance measures, in the order it takes them off
internal enum TwistKind
{
    Walls,
    Sticky,
    Traps,
    Teleporters,
}

/// <summary>
/// How much a map's twists matter. A twist earns its place when taking its kind off, with everything else staying,
/// changes what the map feels like: par, the decoys on the best route, the moves a brute-force player wastes, or the
/// moves away from the end. A tempting twist that turns out to be a red herring counts, though par never moves.
/// Walls, sticky squares, traps and teleporters are each taken off in turn, and the least of their changes is the
/// reliance, so every kind on the map has to matter. A twist chapter's levels should rely on their twists.
/// </summary>
public static class TwistReliance
{
    /// <summary>
    /// The most the reliance can be: par, decoys, brute-force excess and away moves each count one when they change.
    /// </summary>
    public const int Most = 4;

    /// <summary>
    /// How many of par, decoys, brute-force excess and away moves change without each kind of twist, the least over the
    /// kinds on the map: 0 when some kind changes none of them, or when the map has no twists. A kind whose removal
    /// leaves a map that can't be won counts as <see cref="Most"/>. Throws <see cref="ArgumentException"/> when the map
    /// itself can't be won.
    /// </summary>
    public static int Of(Map map, DifficultyRater rater)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(rater);
        var metrics = rater.Measure(map) ?? throw new ArgumentException("The map can't be won.", nameof(map));
        return Of(map, metrics, rater);
    }

    // For the climber, which has already measured the map
    internal static int Of(Map map, DifficultyMetrics metrics, DifficultyRater rater) => Least(ByKind(map, metrics, rater));

    // The reliance from ByKind's list: the least over the kinds, 0 with none
    internal static int Least(IReadOnlyList<(TwistKind Kind, int Changes)> byKind) =>
        byKind.Count == 0 ? 0 : byKind.Min(entry => entry.Changes);

    // Each kind on the map, in TwistKind's order, with how many of the four measures change when that kind alone is taken off
    internal static IReadOnlyList<(TwistKind Kind, int Changes)> ByKind(Map map, DifficultyMetrics metrics, DifficultyRater rater)
    {
        var tiles = map.TileGrid();
        var without = new List<(TwistKind Kind, Map Map)>();
        foreach (var (kind, tile) in new[] { (TwistKind.Walls, Tile.Wall), (TwistKind.Sticky, Tile.Sticky), (TwistKind.Traps, Tile.Trap) })
        {
            if (Contains(tiles, tile))
            {
                without.Add((kind, WithoutTile(map, tile)));
            }
        }
        if (map.Teleporters.Count > 0)
        {
            without.Add((TwistKind.Teleporters, Map.Create(map.RegionGrid(), map.Start, map.End, map.HasTiles ? map.TileGrid() : null)));
        }
        return without.Select(entry => (entry.Kind, rater.Measure(entry.Map) is { } other ? Changes(metrics, other) : Most)).ToArray();
    }

    // The traps, in reading order, that change none of par, decoys, brute-force excess and away moves when that one square
    // alone is made plain. Traps on one slide cover for each other, so a kind that matters can still hold traps that don't.
    // The curation tool shows these on its page; nothing in the climb measures them
    internal static IReadOnlyList<Cell> TrapsThatDontMatter(Map map, DifficultyRater rater)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(rater);
        return TrapsThatDontMatter(map, rater.Measure(map) ?? throw new ArgumentException("The map can't be won.", nameof(map)), rater);
    }

    // For the curation page, which already holds the climb's metrics for the map
    internal static IReadOnlyList<Cell> TrapsThatDontMatter(Map map, DifficultyMetrics metrics, DifficultyRater rater)
    {
        var idle = new List<Cell>();
        for (var row = 0; row < map.Rows; row++)
        {
            for (var column = 0; column < map.Columns; column++)
            {
                var cell = new Cell(row, column);
                if (map.TileAt(cell) != Tile.Trap)
                {
                    continue;
                }
                var tiles = map.TileGrid();
                tiles[row, column] = Tile.None;
                // Taking a trap away only adds routes, so the plain map can always be won
                var plain = rater.Measure(Map.Create(map.RegionGrid(), map.Start, map.End, tiles, map.Teleporters))!;
                if (Changes(metrics, plain) == 0)
                {
                    idle.Add(cell);
                }
            }
        }
        return idle;
    }

    // The pairs, by their place in the map's order, that change none of par, decoys, brute-force excess and away moves
    // when that one pair alone is taken off. The tiles stay, so on a map with walls or traps a pair is judged beside them.
    // A pair whose removal leaves the map unwinnable matters. The curation tool shows these on its page; nothing in the
    // climb measures them
    internal static IReadOnlyList<int> PairsThatDontMatter(Map map, DifficultyRater rater)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(rater);
        return PairsThatDontMatter(map, rater.Measure(map) ?? throw new ArgumentException("The map can't be won.", nameof(map)), rater);
    }

    // For the curation page, which already holds the climb's metrics for the map
    internal static IReadOnlyList<int> PairsThatDontMatter(Map map, DifficultyMetrics metrics, DifficultyRater rater)
    {
        var tiles = map.HasTiles ? map.TileGrid() : null;
        var idle = new List<int>();
        for (var index = 0; index < map.Teleporters.Count; index++)
        {
            var others = map.Teleporters.Where((_, other) => other != index).ToList();
            if (rater.Measure(Map.Create(map.RegionGrid(), map.Start, map.End, tiles, others)) is { } without && Changes(metrics, without) == 0)
            {
                idle.Add(index);
            }
        }
        return idle;
    }

    internal static int Changes(DifficultyMetrics a, DifficultyMetrics b) =>
        (a.Par != b.Par ? 1 : 0)
        + (a.Decoys != b.Decoys ? 1 : 0)
        + (a.BruteForceExtraMoves != b.BruteForceExtraMoves ? 1 : 0)
        + (a.AwayMoves != b.AwayMoves ? 1 : 0);

    private static bool Contains(Tile[,] tiles, Tile tile)
    {
        foreach (var square in tiles)
        {
            if (square == tile)
            {
                return true;
            }
        }
        return false;
    }

    // The map with every square of one tile kind made plain; the other tiles and the teleporters stay
    private static Map WithoutTile(Map map, Tile tile)
    {
        var tiles = map.TileGrid();
        for (var row = 0; row < map.Rows; row++)
        {
            for (var column = 0; column < map.Columns; column++)
            {
                if (tiles[row, column] == tile)
                {
                    tiles[row, column] = Tile.None;
                }
            }
        }
        return Map.Create(map.RegionGrid(), map.Start, map.End, tiles, map.Teleporters);
    }

    internal static Map WithoutTwists(Map map) => Map.Create(map.RegionGrid(), map.Start, map.End);
}
