namespace MergedCells.Core;

/// <summary>
/// One run down a menu board: the board drifts past the player's place on screen while the player makes the best route in
/// the game's own slides. The drift eases to stay with the player, and the player waits before a slide that would carry it
/// too far ahead, so it stays near its place.
/// </summary>
public sealed class MenuDrift
{
    // A longer frame (a hitch, or the app coming back) counts as this, so the board slows for a moment rather than jumping
    public const double MaxStep = 0.05;

    private readonly MenuBoard board;
    private readonly MenuBoardConfig config;
    private readonly SlideConfig slideConfig;
    private readonly PlaySession session;
    private MoveTimeline? move;
    private int moves;
    // Into the move, or the rest before it
    private double elapsed;
    private double speed;

    public MenuDrift(MenuBoard board, MenuBoardConfig config, SlideConfig slide)
    {
        ArgumentNullException.ThrowIfNull(board);
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(slide);
        this.board = board;
        this.config = config;
        slideConfig = slide;
        session = new PlaySession(board.Map);
        speed = config.DriftSquaresPerSecond;
        Row = board.Map.Start.Row;
        Player = At(board.Map.Start);
    }

    /// <summary>The board row at the player's place on screen. It only ever rises.</summary>
    public double Row { get; private set; }

    public MoveFrame Player { get; private set; }

    public double PlayerRow => Player.From.Row + (Player.To.Row - Player.From.Row) * Player.Progress;

    /// <summary>Whether the player has reached the end and rested there.</summary>
    public bool Done { get; private set; }

    public void Tick(double delta)
    {
        var step = Math.Min(delta, MaxStep);
        elapsed += step;
        var waiting = move is null && !Finished && StartMove();
        if (move is not null)
        {
            Player = move.At(elapsed);
            if (elapsed >= move.Seconds)
            {
                session.FinishSlide();
                move = null;
                elapsed = 0;
            }
        }
        Done |= Finished && elapsed >= config.EndSeconds;
        Drift(step, waiting);
    }

    private bool Finished => moves == board.Route.Count && move is null;

    // After the pause, unless the move would carry the player too far ahead of the board; returns whether it's waiting for that
    private bool StartMove()
    {
        if (elapsed < config.PauseSeconds)
        {
            return false;
        }
        var direction = board.Route[moves];
        if (board.Map.Trace(session.Position, direction).Runs.Max(run => run.To.Row) - Row > config.ReachRows)
        {
            return true;
        }
        move = new MoveTimeline(session.Request(direction)!.Value, slideConfig);
        moves++;
        elapsed = 0;
        return false;
    }

    private void Drift(double step, bool waiting)
    {
        var ahead = PlayerRow - Row;
        var slowest = waiting ? 1 : config.SlowestPercent / 100.0;
        var share = Math.Clamp(1 + ahead / config.ReachRows, slowest, config.FastestPercent / 100.0);
        var wanted = Finished && ahead <= 0 ? 0 : config.DriftSquaresPerSecond * share;
        speed += (wanted - speed) * (1 - Math.Exp(-step / config.EaseSeconds));
        Row += speed * step;
    }

    private static MoveFrame At(Cell cell) => new(cell, cell, 1, 1, false);
}
