using AutoFixture;
using MergedCells.Curation;

namespace MergedCells.Core.Tests;

public class CandidateBatchTests
{
    private static readonly DifficultyConfig Difficulty = DifficultyConfigs.With();

    private readonly Fixture fixture = new();

    // The example map as a climb with the given score and distance from its target
    private static ClimbedMap Climbed(int distance, int? score = null)
    {
        var map = TestMaps.Example();
        var rater = new DifficultyRater(Difficulty);
        var metrics = rater.Measure(map)!;
        return new ClimbedMap(map, Solver.Solve(map), metrics, score ?? rater.Score(metrics, DifficultyMode.Campaign), null, distance);
    }

    private static IReadOnlyList<int> Shown(ClimbedMap?[] results, DifficultyTarget? floor, IReadOnlyList<(TwistKind Kind, int Changes)>?[]? byKind = null) =>
        CandidateBatch.Shown(results, floor, byKind ?? new IReadOnlyList<(TwistKind Kind, int Changes)>?[results.Length], Difficulty.Caps);

    [Fact]
    public void Without_a_floor_only_hits_show_in_climb_order()
    {
        var miss = 1 + fixture.Create<byte>();

        Assert.Equal([0, 3], Shown([Climbed(0), Climbed(miss), null, Climbed(0)], null));
    }

    [Fact]
    public void With_a_floor_shown_climbs_run_hardest_first_then_in_climb_order()
    {
        var low = fixture.Create<byte>();
        var high = low + 1 + fixture.Create<byte>();

        Assert.Equal([1, 0, 2], Shown([Climbed(0, low), Climbed(0, high), Climbed(0, low)], new DifficultyTarget(0, 100)));
    }

    // The floor's reliance is the least over the kinds, so a kind that changes nothing keeps the miss off the page
    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public void With_a_reliance_floor_a_miss_shows_only_when_every_kind_matters(int trapChanges, bool shows)
    {
        var wallChanges = 1 + fixture.Create<byte>() % TwistReliance.Most;
        var miss = 1 + fixture.Create<byte>();
        IReadOnlyList<(TwistKind Kind, int Changes)>?[] byKind = [[(TwistKind.Walls, wallChanges), (TwistKind.Traps, trapChanges)]];

        var shown = Shown([Climbed(miss)], new DifficultyTarget(0, 100, MinTwistReliance: 1), byKind);

        Assert.Equal(shows, shown.Count == 1);
    }
}
