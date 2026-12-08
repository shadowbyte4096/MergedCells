using AutoFixture;
using MergedCells.Curation;

namespace MergedCells.Core.Tests;

public sealed class LevelMeasuresTests
{
    private static readonly Fixture Fixture = new();

    private readonly DateTimeOffset baseTime = WholeSeconds.Of(Fixture.Create<DateTimeOffset>());

    private readonly Guid player = Fixture.Create<Guid>();

    private static Level NewLevel(int id, int chapter, Map map) => new(id, $"Level {id}", chapter, map, Solver.Solve(map).Par!.Value);

    private static Campaign CampaignOf(params Level[] levels) =>
        Campaign.Parse(
            ChapterFile.Write(levels.GroupBy(level => level.Chapter).OrderBy(group => group.Key)
                .Select(group => new ChapterEntry($"Chapter {group.Key}", group.Select(level => level.Id).ToArray(), []))),
            levels);

    private PlayRecord Visit(
        Level level, int minute, PlayOutcome outcome, Guid? by = null, double seconds = 1, int undos = 0, IReadOnlyList<PlayActionKind>? actions = null) =>
        PlayRecords.Record(PlayRecords.Campaign(level.Map) with
        {
            Player = by ?? player,
            Started = baseTime.AddMinutes(minute),
            SeenBefore = false,
            Level = level.Id,
        }) with
        {
            Outcome = outcome,
            ActiveMs = (long)(seconds * 1000),
            Undos = undos,
            Moves = level.Par,
            Actions = (actions ?? []).Select((kind, i) => new PlayAction(i * 1000L, kind)).ToArray(),
        };

    private static LevelMeasure Of(MeasureReport report, Level level) =>
        report.Chapters.SelectMany(chapter => chapter.Levels).Single(measure => measure.Level.Id == level.Id);

    [Fact]
    public void Only_campaign_records_count()
    {
        var level = NewLevel(1, 1, TestMaps.Example());

        var report = LevelMeasures.Of(CampaignOf(level), [PlayRecords.Record(PlayRecords.Infinite(level.Map))]);

        Assert.Equal((0, 1), (Of(report, level).Players, report.OtherModes));
    }

    [Fact]
    public void Records_match_levels_by_layout_not_id()
    {
        var level = NewLevel(1, 1, TestMaps.Example());
        var visit = Visit(level, 0, PlayOutcome.Won);

        var report = LevelMeasures.Of(CampaignOf(level), [visit with { Start = visit.Start with { Level = 999 } }]);

        Assert.Equal(1, Of(report, level).Players);
    }

    [Fact]
    public void Records_on_a_layout_two_levels_share_go_to_the_level_they_name()
    {
        var first = NewLevel(1, 1, TestMaps.Example());
        var second = NewLevel(2, 1, TestMaps.Example());

        var report = LevelMeasures.Of(CampaignOf(first, second), [Visit(second, 0, PlayOutcome.Won)]);

        Assert.Equal((0, 1), (Of(report, first).Players, Of(report, second).Players));
    }

    [Fact]
    public void A_layout_not_in_the_game_counts_as_gone()
    {
        var level = NewLevel(1, 1, TestMaps.Example());

        var report = LevelMeasures.Of(CampaignOf(level), [Visit(NewLevel(2, 1, TestMaps.TrapBesideTheStart()), 0, PlayOutcome.Won)]);

        Assert.Equal(1, report.Gone);
    }

    [Fact]
    public void A_player_level_seen_before_recording_is_left_out()
    {
        var level = NewLevel(1, 1, TestMaps.Example());
        var visit = Visit(level, 0, PlayOutcome.Won);

        var report = LevelMeasures.Of(CampaignOf(level), [visit with { Start = visit.Start with { SeenBefore = true } }]);

        Assert.Equal((0, 1), (Of(report, level).Players, report.SeenBefore));
    }

    [Fact]
    public void Visits_up_to_the_first_win_are_summed()
    {
        var level = NewLevel(1, 1, TestMaps.Example());

        var report = LevelMeasures.Of(CampaignOf(level), [Visit(level, 0, PlayOutcome.Left, undos: 1), Visit(level, 1, PlayOutcome.Won, undos: 2)]);

        Assert.Equal(((double?)3.0, 1), (Of(report, level).Undos, Of(report, level).Left));
    }

    [Fact]
    public void Visits_after_the_first_win_are_ignored()
    {
        var level = NewLevel(1, 1, TestMaps.Example());

        var report = LevelMeasures.Of(CampaignOf(level), [Visit(level, 0, PlayOutcome.Won, undos: 2), Visit(level, 1, PlayOutcome.Won, undos: 9)]);

        Assert.Equal(2.0, Of(report, level).Undos);
    }

    [Fact]
    public void Visits_with_the_same_start_order_by_record_id()
    {
        var level = NewLevel(1, 1, TestMaps.Example());
        var ids = Fixture.CreateMany<Guid>(2).Order().ToArray();
        var win = Visit(level, 0, PlayOutcome.Won, undos: 1);
        var left = Visit(level, 0, PlayOutcome.Left, undos: 5);

        var report = LevelMeasures.Of(
            CampaignOf(level),
            [left with { Start = left.Start with { Id = ids[1] } }, win with { Start = win.Start with { Id = ids[0] } }]);

        Assert.Equal(((double?)1.0, 0), (Of(report, level).Undos, Of(report, level).Left));
    }

    [Fact]
    public void A_player_who_never_won_counts_in_players_and_left_only()
    {
        var level = NewLevel(1, 1, TestMaps.Example());

        var measure = Of(LevelMeasures.Of(CampaignOf(level), [Visit(level, 0, PlayOutcome.Left), Visit(level, 1, PlayOutcome.GaveUp)]), level);

        Assert.Equal((1, 0, 2, (double?)null, (double?)null), (measure.Players, measure.Won, measure.Left, measure.Pace, measure.Undos));
    }

    [Fact]
    public void A_visit_with_a_hint_counts_as_not_won()
    {
        var level = NewLevel(1, 1, TestMaps.Example());

        var measure = Of(LevelMeasures.Of(CampaignOf(level), [Visit(level, 0, PlayOutcome.Won, actions: [PlayActionKind.Hint])]), level);

        Assert.Equal((0, 1), (measure.Won, measure.Left));
    }

    [Fact]
    public void Visits_after_a_hinted_visit_are_ignored()
    {
        var level = NewLevel(1, 1, TestMaps.Example());
        PlayRecord[] visits = [Visit(level, 0, PlayOutcome.Left, actions: [PlayActionKind.Hint]), Visit(level, 1, PlayOutcome.Won)];

        var measure = Of(LevelMeasures.Of(CampaignOf(level), visits), level);

        Assert.Equal((0, 1), (measure.Won, measure.Left));
    }

    [Fact]
    public void A_hint_after_the_first_win_changes_nothing()
    {
        var level = NewLevel(1, 1, TestMaps.Example());
        PlayRecord[] visits = [Visit(level, 0, PlayOutcome.Won), Visit(level, 1, PlayOutcome.Left, actions: [PlayActionKind.Hint])];

        var measure = Of(LevelMeasures.Of(CampaignOf(level), visits), level);

        Assert.Equal((1, 0), (measure.Won, measure.Left));
    }

    [Fact]
    public void A_catch_is_not_a_restart_by_hand()
    {
        var level = NewLevel(1, 1, TestMaps.TrappedLane());
        PlayActionKind[] actions = [PlayActionKind.Right, PlayActionKind.Right, PlayActionKind.Restart, PlayActionKind.Down, PlayActionKind.Right];

        var measure = Of(LevelMeasures.Of(CampaignOf(level), [Visit(level, 0, PlayOutcome.Won, actions: actions)]), level);

        Assert.Equal(((double?)1.0, (double?)0.0), (measure.Catches, measure.Restarts));
    }

    [Fact]
    public void A_restart_after_a_move_that_was_not_caught_is_by_hand()
    {
        var level = NewLevel(1, 1, TestMaps.TrappedLane());
        PlayActionKind[] actions = [PlayActionKind.Down, PlayActionKind.Restart, PlayActionKind.Down, PlayActionKind.Right];

        var measure = Of(LevelMeasures.Of(CampaignOf(level), [Visit(level, 0, PlayOutcome.Won, actions: actions)]), level);

        Assert.Equal(1.0, measure.Restarts);
    }

    [Fact]
    public void Over_par_is_the_first_wins_moves_over_par()
    {
        var level = NewLevel(1, 1, TestMaps.Example());
        var win = Visit(level, 0, PlayOutcome.Won);

        var report = LevelMeasures.Of(CampaignOf(level), [win with { Moves = level.Par + 2 }]);

        Assert.Equal(2.0, Of(report, level).OverPar);
    }

    [Fact]
    public void Pace_is_the_median_of_each_players_time_against_their_other_levels()
    {
        var target = NewLevel(1, 1, TestMaps.Example());
        var second = NewLevel(2, 1, TestMaps.TrappedLane());
        var third = NewLevel(3, 1, TestMaps.TrapTutorial());
        var other = Fixture.Create<Guid>();

        // This player's usual time is 10 s and the other's 5 s, so 20 s on the target is 2 and 4 times usual
        var report = LevelMeasures.Of(
            CampaignOf(target, second, third),
            [
                Visit(target, 0, PlayOutcome.Won, seconds: 20), Visit(second, 1, PlayOutcome.Won, seconds: 10), Visit(third, 2, PlayOutcome.Won, seconds: 10),
                Visit(target, 0, PlayOutcome.Won, other, 20), Visit(second, 1, PlayOutcome.Won, other, 5), Visit(third, 2, PlayOutcome.Won, other, 5),
            ]);

        Assert.Equal(3.0, Of(report, target).Pace);
    }

    [Fact]
    public void A_player_with_one_win_adds_no_pace()
    {
        var level = NewLevel(1, 1, TestMaps.Example());

        var report = LevelMeasures.Of(CampaignOf(level), [Visit(level, 0, PlayOutcome.Won)]);

        Assert.Null(Of(report, level).Pace);
    }

    [Fact]
    public void Levels_rank_by_pace_within_their_chapter()
    {
        Level[] levels = [NewLevel(1, 1, TestMaps.Example()), NewLevel(2, 1, TestMaps.TrappedLane()), NewLevel(3, 1, TestMaps.TrapTutorial())];

        // Paces 30 / 15, 10 / 25 and 20 / 20
        var report = LevelMeasures.Of(
            CampaignOf(levels),
            [Visit(levels[0], 0, PlayOutcome.Won, seconds: 30), Visit(levels[1], 1, PlayOutcome.Won, seconds: 10), Visit(levels[2], 2, PlayOutcome.Won, seconds: 20)]);

        Assert.Equal(new int?[] { 3, 1, 2 }, levels.Select(level => Of(report, level).PaceRank));
    }

    [Fact]
    public void A_level_nobody_played_has_no_pace_or_rank()
    {
        var played = NewLevel(1, 1, TestMaps.Example());
        var unplayed = NewLevel(2, 1, TestMaps.OddWheel());

        var measure = Of(LevelMeasures.Of(CampaignOf(played, unplayed), [Visit(played, 0, PlayOutcome.Won)]), unplayed);

        Assert.Equal((0, (double?)null, (int?)null), (measure.Players, measure.Pace, measure.PaceRank));
    }
}
