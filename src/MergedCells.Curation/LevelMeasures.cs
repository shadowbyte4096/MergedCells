using MergedCells.Core;

namespace MergedCells.Curation;

// One campaign level's numbers from the play records. Pace is the median over its winners of their seconds on it against
// their usual time (the median of their seconds on every other level they won); PaceRank is 1 for the quickest in its
// chapter. Restarts (by hand), Undos, Catches and OverPar are medians over winners; Left sums visits that didn't win
internal sealed record LevelMeasure(
    Level Level, int Place, int Players, int Won, double? Pace, int? PaceRank,
    double? Restarts, double? Undos, double? Catches, double? OverPar, int Left);

internal sealed record ChapterMeasures(Chapter Chapter, IReadOnlyList<LevelMeasure> Levels);

// Matched: campaign records on current levels; OtherModes: infinite and custom; Gone: campaign records on layouts not in
// the game; SeenBefore: player-levels left out; Players: distinct players in Matched
internal sealed record MeasureReport(
    IReadOnlyList<ChapterMeasures> Chapters, int Matched, int OtherModes, int Gone, int SeenBefore, int Players);

internal static class LevelMeasures
{
    private sealed record Tally(bool Won, double Seconds, int Restarts, int Undos, int Catches, int OverPar, int Left);

    public static MeasureReport Of(Campaign campaign, IReadOnlyList<PlayRecord> records)
    {
        var byLayout = campaign.Levels.ToLookup(level => LevelFingerprint.Of(level));
        var matched = new List<(PlayRecord Record, Level Level)>();
        var otherModes = 0;
        var gone = 0;
        foreach (var record in records)
        {
            if (record.Start.Mode != DifficultyMode.Campaign)
            {
                otherModes++;
                continue;
            }
            var levels = byLayout[LevelFingerprint.Of(record.Start.Map, record.Start.Par)].ToList();
            if (levels.Count == 0)
            {
                gone++;
                continue;
            }
            matched.Add((record, levels.FirstOrDefault(level => level.Id == record.Start.Level) ?? levels[0]));
        }

        var tallies = new Dictionary<(Guid Player, int Level), Tally>();
        var seenBefore = 0;
        foreach (var pair in matched.GroupBy(match => (match.Record.Start.Player, match.Level.Id)))
        {
            var visits = pair.Select(match => match.Record).OrderBy(record => record.Start.Started).ThenBy(record => record.Start.Id).ToList();
            if (visits[0].Start.SeenBefore == true)
            {
                seenBefore++;
                continue;
            }
            tallies[pair.Key] = TallyOf(visits);
        }

        // Each player's seconds on every level they won, for the leave-one-out medians
        var wins = tallies.Where(entry => entry.Value.Won)
            .GroupBy(entry => entry.Key.Player)
            .ToDictionary(group => group.Key, group => group.ToDictionary(entry => entry.Key.Level, entry => entry.Value.Seconds));

        var chapters = campaign.Chapters.Select(chapter =>
        {
            var rows = chapter.Levels.Select((level, index) => Measure(level, index + 1, tallies, wins)).ToList();
            var ranks = rows.Where(row => row.Pace is not null)
                .OrderBy(row => row.Pace)
                .ThenBy(row => row.Place)
                .Select((row, index) => (row.Level.Id, Rank: index + 1))
                .ToDictionary(entry => entry.Id, entry => entry.Rank);
            var ranked = rows.Select(row => row with { PaceRank = ranks.TryGetValue(row.Level.Id, out var rank) ? rank : null }).ToList();
            return new ChapterMeasures(chapter, ranked);
        }).ToList();

        return new MeasureReport(
            chapters, matched.Count, otherModes, gone, seenBefore, matched.Select(match => match.Record.Start.Player).Distinct().Count());
    }

    // A hint shows the way, so a hinted visit is never a win, and the player's later visits say nothing about the level
    private static Tally TallyOf(IReadOnlyList<PlayRecord> visits)
    {
        var win = visits.Select((record, index) => (record, index))
            .FirstOrDefault(entry => entry.record.Outcome == PlayOutcome.Won || IsHinted(entry.record));
        if (win.record is null || IsHinted(win.record))
        {
            return new Tally(false, 0, 0, 0, 0, 0, win.record is null ? visits.Count : win.index + 1);
        }
        var counted = visits.Take(win.index + 1).ToList();
        var restarts = 0;
        var catches = 0;
        foreach (var record in counted)
        {
            var (byHand, caught) = Replay(record);
            restarts += byHand;
            catches += caught;
        }
        return new Tally(
            true,
            Math.Max(1, counted.Sum(record => record.ActiveMs) / 1000.0),
            restarts,
            counted.Sum(record => record.Undos),
            catches,
            win.record.Moves - win.record.Start.Par,
            win.index);
    }

    private static bool IsHinted(PlayRecord record) => record.Actions.Any(action => action.Kind == PlayActionKind.Hint);

    // A restart straight after a move a trap caught isn't by hand: from chunk 21e's builds the game records that restart itself
    private static (int Restarts, int Catches) Replay(PlayRecord record)
    {
        var map = record.Start.Map;
        var position = map.Start;
        var history = new Stack<Cell>();
        var restarts = 0;
        var catches = 0;
        var lastCaught = false;
        foreach (var action in record.Actions)
        {
            var caught = false;
            switch (action.Kind)
            {
                case PlayActionKind.Undo:
                    position = history.Count > 0 ? history.Pop() : map.Start;
                    break;
                case PlayActionKind.Restart:
                    history.Clear();
                    position = map.Start;
                    if (!lastCaught)
                    {
                        restarts++;
                    }
                    break;
                default:
                    var slide = map.Slide(position, DirectionOf(action.Kind));
                    history.Push(position);
                    position = slide.Stop;
                    if (slide.Trapped)
                    {
                        catches++;
                        caught = true;
                    }
                    break;
            }
            lastCaught = caught;
        }
        return (restarts, catches);
    }

    private static Direction DirectionOf(PlayActionKind kind) => kind switch
    {
        PlayActionKind.Up => Direction.Up,
        PlayActionKind.Down => Direction.Down,
        PlayActionKind.Left => Direction.Left,
        PlayActionKind.Right => Direction.Right,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Not a move."),
    };

    private static LevelMeasure Measure(
        Level level, int place, Dictionary<(Guid Player, int Level), Tally> tallies, Dictionary<Guid, Dictionary<int, double>> wins)
    {
        var players = tallies.Where(entry => entry.Key.Level == level.Id).ToList();
        var winners = players.Where(entry => entry.Value.Won).ToList();
        var ratios = new List<double>();
        foreach (var (key, tally) in winners)
        {
            var others = wins[key.Player].Where(win => win.Key != level.Id).Select(win => win.Value).ToList();
            if (others.Count > 0)
            {
                ratios.Add(tally.Seconds / Median(others)!.Value);
            }
        }
        return new LevelMeasure(
            level,
            place,
            players.Count,
            winners.Count,
            Median(ratios),
            null,
            Median(winners.Select(entry => (double)entry.Value.Restarts)),
            Median(winners.Select(entry => (double)entry.Value.Undos)),
            Median(winners.Select(entry => (double)entry.Value.Catches)),
            Median(winners.Select(entry => (double)entry.Value.OverPar)),
            players.Sum(entry => entry.Value.Left));
    }

    private static double? Median(IEnumerable<double> values)
    {
        var sorted = values.Order().ToArray();
        if (sorted.Length == 0)
        {
            return null;
        }
        var middle = sorted.Length / 2;
        return sorted.Length % 2 == 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2;
    }
}
