using System.Collections.Generic;
using Godot;
using MergedCells.Core;

namespace MergedCells;

// After New map's second tap, while the next map is made: the map's par route played from the start through the normal
// slide, with a trail that stays and each stop numbered. Main holds a map that's ready first until the route is done
public partial class Play
{
    private TrailView routeTrail;
    private RouteNumbers routeNumbers;
    private RouteReplay replay;
    private bool mapReady;

    // Main holds the next map while this is true
    public bool ShowingRoute => replay is { Finished: false };

    // The route's slides draw the kept trail, every other slide the fading one, except an instant slide, which draws none
    private TrailView ActiveTrail => replay is not null ? routeTrail : instant ? null : trail;

    private void ReadyRoute()
    {
        routeTrail = board.GetNode<TrailView>("RouteTrail");
        routeNumbers = board.GetNode<RouteNumbers>("RouteNumbers");
    }

    // The map can open: a tap on the round button now skips the rest of the route
    public void MapReady()
    {
        if (!ShowingRoute)
        {
            return;
        }
        mapReady = true;
        newMapButton.ThemeTypeVariation = "RoundButtonMaking";
        newMapCaption.Text = "Tap to skip";
        makingRing.Visible = true;
        makingRing.Progress = 1;
    }

    private void StartRoute()
    {
        if (setup.ParRoute is not { Count: > 0 } route)
        {
            return;
        }
        StopSlide();
        session = new PlaySession(session.Map, setup.Rules);
        player.Cell = session.Position;
        camera.Recentre(board.CellCentre(session.Position));
        RefreshMoves();
        RefreshUndo();
        var routes = GameConfigFile.Current.Routes;
        GD.Print($"Par route: {Plural(route.Count, "move")}");
        if (Motion.Reduced)
        {
            replay = RouteReplay.Holding(DrawRoute(route) + routes.ReplayHoldSeconds);
            return;
        }
        replay = new RouteReplay(route, routes.ReplayPauseSeconds, routes.ReplayHoldSeconds);
    }

    // Reduced motion: the whole route and its numbers at once, silent, with the player on its last stop. Returns how long
    // playing it would have taken, so it stays shown as long as a played route would
    private double DrawRoute(IReadOnlyList<Direction> route)
    {
        var config = GameConfigFile.Current;
        var seconds = 0.0;
        foreach (var move in route)
        {
            if (session.Request(move) is not { } slide)
            {
                break;
            }
            foreach (var run in slide.Runs)
            {
                routeTrail.Begin(board.CellCentre(run.From));
                routeTrail.Stretch(board.CellCentre(run.To));
                routeTrail.Release();
            }
            player.Cell = slide.To;
            FinishRouteSlide(slide);
            seconds += config.Routes.ReplayPauseSeconds + new MoveTimeline(slide, config.Slide).Seconds;
        }
        camera.ShowWhole();
        return seconds;
    }

    private void TickRoute(double delta)
    {
        if (replay?.Tick(delta, sliding is not null) is { } move && session.Request(move) is { } slide)
        {
            Begin(slide);
        }
    }

    // A route slide has ended: the move counts, and its stop gets its number
    private void FinishRouteSlide(PlayerSlide slide)
    {
        session.FinishSlide();
        routeNumbers.Add(slide.To, session.Moves);
        RefreshMoves();
    }

    private bool SkipRoute()
    {
        if (!mapReady || !ShowingRoute)
        {
            return false;
        }
        replay.Skip();
        GD.Print("Par route: skipped");
        return true;
    }

    private void EndRoute()
    {
        replay = null;
        mapReady = false;
        routeTrail.Clear();
        routeNumbers.Clear();
    }
}
