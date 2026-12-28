using System;
using System.Collections.Generic;
using MergedCells.Core;

namespace MergedCells;

// One map's pieces for Play.Start, so a mode adds a field here rather than another parameter
public sealed record PlaySetup(string Title)
{
    // Shown before the moves, such as an infinite map's size; null shows the moves alone
    public string Detail { get; init; }

    // The level's star thresholds, or null for a card without stars
    public StarsConfig Stars { get; init; }

    // Asked when the results card appears; null hides Next
    public Func<bool> HasNext { get; init; }

    // Why there is no next one yet, asked with HasNext; null, or a null answer, says nothing
    public Func<string> NextNote { get; init; }

    public string NextText { get; init; } = "Next";

    // Called with the move count on a win, returning how it compares with the saved best; null records nothing
    public Func<int, LevelFinish> RecordFinish { get; init; }

    // An infinite map's scoring: called with the move count on a win, before the play record ends, returning the card's words;
    // null isn't scored
    public Func<int, InfiniteCard> ScoreFinish { get; init; }

    // Coins for a mode whose finish has no record of its own (an imported custom level): called with the move count on a
    // win, before the play record ends, returning what it paid; null pays nothing
    public Func<int, long> PayFinish { get; init; }

    // The run's line under the moves, asked as the map starts, after a scored finish and after New map; null hides it
    public Func<string> RunLine { get; init; }

    // Null is unlimited undo
    public PlayRules Rules { get; init; }

    public Tutorial Tutorial { get; init; }

    // Shows the New map button
    public bool NewMap { get; init; }

    // Played after New map's second tap while the next map is made, and from the results card: the solver's path from the
    // start; null plays nothing
    public IReadOnlyList<Direction> ParRoute { get; init; }

    // Called as the results card's "Show par route" is pressed, before any of it shows
    public Action RouteSeen { get; init; }

    // The results card's "Everyone's best moves", asked as the card appears; null, or a null answer, hides it
    public Func<LeaderboardSource> Leaderboard { get; init; }

    // A library level's box on the results card, asked as the card appears (which sends the finish); null, or a null
    // answer, hides it
    public Func<LibraryCardSource> Library { get; init; }

    // Starts each visit's play record (at the map's start and at each Retry); null records nothing
    public Func<PlayRecorder> Recording { get; init; }

    // The settings sheet's "Save map to my levels", returning the row's new text; null hides the row
    public Func<string> SaveMap { get; init; }

    // The Hint button's hints; null hides it
    public HintSource Hints { get; init; }
}
