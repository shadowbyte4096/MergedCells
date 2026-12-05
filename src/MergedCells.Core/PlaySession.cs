namespace MergedCells.Core;

/// <summary>
/// One play of a level as the player sees it: an <see cref="Attempt"/>, the slide being animated, and at most one move
/// remembered from during that slide. It applies the undo limit in its <see cref="PlayRules"/>, and two rules for every
/// mode: a win is final, and so is a trap's catch, which restarts the attempt once its slide finishes.
/// </summary>
public sealed class PlaySession
{
    private Attempt attempt;
    private Direction? remembered;

    public PlaySession(Map map, PlayRules? rules = null)
    {
        ArgumentNullException.ThrowIfNull(map);
        Map = map;
        Rules = rules ?? PlayRules.Unlimited;
        attempt = new Attempt(map);
        UndosLeft = Rules.UndoLimit;
    }

    public Map Map { get; }

    public PlayRules Rules { get; }

    // Null when undo is unlimited
    public int? UndosLeft { get; private set; }

    // Where the player is, or is sliding to: a move counts the moment its slide starts
    public Cell Position => attempt.Position;

    public int Moves => attempt.Moves;

    public bool IsWon => attempt.IsWon;

    public bool IsFinished => IsWon && Current is null;

    public PlayerSlide? Current { get; private set; }

    /// <summary>
    /// With no slide in flight, makes the move and returns its slide, or null for a no-op. During a slide, remembers
    /// the move if none is remembered yet (later ones are dropped) and returns null.
    /// </summary>
    public PlayerSlide? Request(Direction direction)
    {
        if (Current is not null)
        {
            remembered ??= direction;
            return null;
        }
        return Start(direction);
    }

    /// <summary>
    /// Ends the slide in flight, restarting the attempt if it was caught, then makes the remembered move, if any.
    /// Returns that move's slide, or null when there is none or it's a no-op. With no slide in flight it does nothing
    /// and returns null.
    /// </summary>
    public PlayerSlide? FinishSlide()
    {
        if (Current is not { } finished)
        {
            return null;
        }

        var next = remembered;
        if (finished.Trapped)
        {
            Reset();
        }
        Current = null;
        remembered = null;
        return next is { } direction ? Start(direction) : null;
    }

    /// <summary>
    /// Takes back the last move, including the one in flight, stops the slide and drops any remembered move. Returns
    /// the undone direction, or null when there's nothing to undo, no undos are left, the level is won, or a trap has
    /// caught the slide in flight. Only a move taken back uses an undo.
    /// </summary>
    public Direction? Undo()
    {
        if (IsWon || UndosLeft == 0 || Current is { Trapped: true })
        {
            return null;
        }

        var undone = attempt.Undo();
        Current = null;
        remembered = null;
        if (undone is not null && UndosLeft is { } left)
        {
            UndosLeft = left - 1;
        }
        return undone;
    }

    // A new Attempt: back to the start with no moves, no history, no slide, no remembered move and every undo back
    public void Restart()
    {
        Reset();
        Current = null;
        remembered = null;
    }

    private void Reset()
    {
        attempt = new Attempt(Map);
        UndosLeft = Rules.UndoLimit;
    }

    private PlayerSlide? Start(Direction direction)
    {
        var from = attempt.Position;
        if (attempt.Move(direction) == MoveOutcome.Ignored)
        {
            return null;
        }

        Current = new PlayerSlide(direction, Map.Trace(from, direction).Runs, attempt.Position, attempt.IsWon);
        return Current;
    }
}
