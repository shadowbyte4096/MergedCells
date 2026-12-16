namespace MergedCells.Core;

/// <summary>
/// When each move of a replayed route starts: a pause before each, counted only while nothing slides, then a hold after the
/// last move's slide before the replay is finished.
/// </summary>
public sealed class RouteReplay
{
    private readonly IReadOnlyList<Direction> route;
    private readonly double pauseSeconds;
    private readonly double holdSeconds;
    private int next;
    private double still;
    private bool skipped;

    public RouteReplay(IReadOnlyList<Direction> route, double pauseSeconds, double holdSeconds)
    {
        ArgumentNullException.ThrowIfNull(route);
        if (route.Count == 0)
        {
            throw new ArgumentException("The route has no moves.", nameof(route));
        }
        this.route = route;
        this.pauseSeconds = pauseSeconds;
        this.holdSeconds = holdSeconds;
    }

    private RouteReplay(double holdSeconds)
    {
        route = [];
        this.holdSeconds = holdSeconds;
    }

    // Reduced motion: the route is drawn at once, then kept on screen for as long as playing it would have taken
    public static RouteReplay Holding(double seconds) => new(seconds);

    public bool Finished => skipped || (next == route.Count && still >= holdSeconds);

    // The move to start now, if any: at most one a call, and never while one slides
    public Direction? Tick(double delta, bool sliding)
    {
        if (skipped || sliding)
        {
            return null;
        }
        still += delta;
        if (next == route.Count || still < pauseSeconds)
        {
            return null;
        }
        still = 0;
        return route[next++];
    }

    public void Skip() => skipped = true;
}
