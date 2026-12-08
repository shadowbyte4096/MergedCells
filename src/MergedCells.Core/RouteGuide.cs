namespace MergedCells.Core;

/// <summary>
/// A map's move graph, kept for questions asked while playing or editing it: the best move from where the player stands,
/// and how many routes win at each move count from par up.
/// </summary>
public sealed class RouteGuide
{
    private readonly MoveGraph graph;
    private readonly Dictionary<Cell, int> stops = [];

    private RouteGuide(MoveGraph graph)
    {
        this.graph = graph;
        for (var stop = 0; stop < graph.StopCount; stop++)
        {
            stops[graph.CellOf(stop)] = stop;
        }
    }

    public static RouteGuide Of(Map map)
    {
        ArgumentNullException.ThrowIfNull(map);
        return new RouteGuide(MoveGraph.Build(map.Start, map.Slide));
    }

    public int? Par => graph.MovesToEnd(0) == MoveGraph.None ? null : graph.MovesToEnd(0);

    /// <summary>
    /// The first move in up, down, left, right order that keeps the player on an optimal route, so following it from the
    /// start plays the solver's path. Null on the end, on a square the player can't stop on, and on a dead end.
    /// </summary>
    public Direction? BestMove(Cell from)
    {
        if (!stops.TryGetValue(from, out var stop) || graph.MovesToEnd(stop) == MoveGraph.None)
        {
            return null;
        }
        var toEnd = graph.MovesToEnd(stop);
        for (var direction = 0; direction < 4; direction++)
        {
            var target = graph.Move(stop, direction);
            if (target == MoveGraph.Win || (target >= 0 && graph.MovesToEnd(target) == toEnd - 1))
            {
                return Solver.Directions[direction];
            }
        }
        return null;
    }

    /// <summary>
    /// Entry k is the move sequences that first win in exactly par + k moves, saturating at <see cref="long.MaxValue"/>,
    /// so entry 0 is the solver's optimal route count. Throws when the map can't be won.
    /// </summary>
    public IReadOnlyList<long> RoutesByLength(int lengths)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(lengths, 1);
        var par = Par ?? throw new InvalidOperationException("The map can't be won.");
        return RouteMetrics.FirstWinsByLength(graph, par + lengths - 1)[(par - 1)..];
    }
}
