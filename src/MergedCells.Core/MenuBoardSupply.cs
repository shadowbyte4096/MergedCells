namespace MergedCells.Core;

public delegate MenuBoard? MenuBoardMaker(MenuBoardShape shape, ChapterTwists twists, ulong seed, CancellationToken cancel);

/// <summary>
/// Keeps a finished board ready for each chapter's twists, so a menu opens on one and the next is there when it ends.
/// Boards are searched for one at a time on a thread-pool thread, and the game polls it each frame. It never calls back,
/// so a search can carry on across a change of screen. Main thread only.
/// </summary>
public sealed class MenuBoardSupply
{
    private readonly MenuBoardMaker make;
    private readonly Func<ulong> nextSeed;
    private readonly Queue<ChapterTwists> wanted = new();
    private readonly Dictionary<ChapterTwists, MenuBoard> spares = [];
    private readonly Dictionary<ChapterTwists, MenuBoard> lastTaken = [];
    private readonly HashSet<ChapterTwists> gaveUp = [];
    private MenuBoardShape shape;
    private Search? search;
    private bool stopped;

    public MenuBoardSupply(MenuBoardMaker make, Func<ulong> nextSeed)
    {
        ArgumentNullException.ThrowIfNull(make);
        ArgumentNullException.ThrowIfNull(nextSeed);
        this.make = make;
        this.nextSeed = nextSeed;
    }

    /// <summary>The size of every board from here on. A new one drops everything made, or being made, at the old one.</summary>
    public MenuBoardShape Shape
    {
        get => shape;
        set
        {
            if (value == shape)
            {
                return;
            }
            shape = value;
            CancelSearch();
            wanted.Clear();
            spares.Clear();
            lastTaken.Clear();
            gaveUp.Clear();
        }
    }

    /// <summary>Asks for a spare, unless there's one, it's on its way, or the search for one has given up.</summary>
    public void Want(ChapterTwists twists)
    {
        ArgumentNullException.ThrowIfNull(twists);
        if (!spares.ContainsKey(twists) && !wanted.Contains(twists) && !gaveUp.Contains(twists) && search?.Twists != twists)
        {
            wanted.Enqueue(twists);
        }
    }

    /// <summary>The spare, which is the caller's from then on; the last board again if the search gave up; or null for now.</summary>
    public MenuBoard? Take(ChapterTwists twists)
    {
        ArgumentNullException.ThrowIfNull(twists);
        if (spares.Remove(twists, out var spare))
        {
            lastTaken[twists] = spare;
            return spare;
        }
        return gaveUp.Contains(twists) ? lastTaken.GetValueOrDefault(twists) : null;
    }

    /// <summary>Collects a finished search and starts the next. Returns how a search ended, for the log, or null.</summary>
    public string? Poll()
    {
        string? ended = null;
        if (search is { Work.IsCompleted: true } finished)
        {
            search = null;
            finished.Cancel.Dispose();
            var (board, problem) = finished.Work.Result;
            if (board is not null)
            {
                spares[finished.Twists] = board;
                ended = $"found, {board.Map.Columns}×{board.Map.Rows}, {board.Route.Count} moves";
            }
            else
            {
                gaveUp.Add(finished.Twists);
                ended = problem is null ? "none found" : $"none found: {problem}";
            }
        }
        if (search is null && !stopped && wanted.TryDequeue(out var next))
        {
            search = Start(next);
        }
        return ended;
    }

    /// <summary>For good, when the game closes.</summary>
    public void Stop()
    {
        stopped = true;
        CancelSearch();
    }

    // A cancelled search's result is never read, whatever it comes to
    private void CancelSearch()
    {
        search?.Cancel.Cancel();
        search = null;
    }

    private Search Start(ChapterTwists twists)
    {
        var cancel = new CancellationTokenSource();
        var token = cancel.Token;
        var at = shape;
        var seed = nextSeed();
        return new Search(twists, cancel, Task.Run<(MenuBoard?, string?)>(() =>
        {
            try
            {
                return (make(at, twists, seed, token), null);
            }
            // Everything: an exception that escapes a thread-pool thread would surface far from here
            catch (Exception exception)
            {
                return (null, exception.Message);
            }
        }));
    }

    private sealed record Search(ChapterTwists Twists, CancellationTokenSource Cancel, Task<(MenuBoard? Board, string? Problem)> Work);
}
