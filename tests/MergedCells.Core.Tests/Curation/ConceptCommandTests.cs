using MergedCells.Curation;

namespace MergedCells.Core.Tests;

public sealed class ConceptCommandTests : IDisposable
{
    // "open" hits on every starting map; "top" asks for a score of 100, which no 6x6 map reaches
    private const string Bands =
        """{"open":{"sizes":[6,6],"par":[1,20],"twists":null,"candidates":2,"oneStarExtraMoves":null,"target":{"minScore":0,"maxScore":100}},"top":{"sizes":[6,6],"par":[1,20],"twists":null,"candidates":2,"oneStarExtraMoves":2,"target":{"minScore":100,"maxScore":100}}}""";

    private static readonly string Recipe =
        "{\"starLimits\":{\"minRoutes\":10,\"maxExtraMoves\":10},\"chapters\":{"
        + string.Join(",", Enumerable.Range(1, 4).Select(number => $"\"{number}\":{{\"name\":\"Recipe {number}\",\"bends\":false,\"bands\":{Bands}}}"))
        + "}}";

    // A wall line across row 2 with a gap at column 3, and the start somewhere in the top-left pair
    private static readonly string[] Blocks = [". . . . . .", ". . . . . .", ". . . . . .", ". . . . . .", ". . . . . .", ". . . . . E"];

    private static readonly string[] Tiles = ["s s . . . .", ". . . . . .", "# # # . # #", ". . . . . .", ". . . . . .", ". . . . . ."];

    private static readonly int[] WallColumns = [0, 1, 2, 4, 5];

    private readonly TempWorkspace temp = new();

    public ConceptCommandTests()
    {
        temp.WriteRecipes(Recipe);
        WriteConcept("gap", 1, "open");
    }

    public void Dispose() => temp.Dispose();

    private void WriteConcept(string name, int chapter, string band, string[]? tiles = null)
    {
        Directory.CreateDirectory(temp.Workspace.ConceptsFolder);
        static string Layer(string[] rows) => "[" + string.Join(", ", rows.Select(row => $"\"{row}\"")) + "]";
        File.WriteAllText(
            Path.Combine(temp.Workspace.ConceptsFolder, $"{name}.json"),
            $$"""{"chapter": {{chapter}}, "band": "{{band}}", "par": [1, 20], "bends": false, "twists": null, "maxWallRun": null, "candidates": 2, "blocks": {{Layer(Blocks)}}, "tiles": {{Layer(tiles ?? Tiles)}}}""");
    }

    // Chapter 1 with "low" (0 to 99) and "top" (100, which no 6x6 map reaches), and the floor given
    private void WriteFloorRecipe(string floor)
    {
        const string Low =
            """{"sizes":[6,6],"par":[1,20],"twists":null,"candidates":2,"oneStarExtraMoves":null,"target":{"minScore":0,"maxScore":99}}""";
        const string Top =
            """{"sizes":[6,6],"par":[1,20],"twists":null,"candidates":2,"oneStarExtraMoves":2,"target":{"minScore":100,"maxScore":100}}""";
        temp.WriteRecipes(
            "{\"starLimits\":{\"minRoutes\":10,\"maxExtraMoves\":10},\"chapters\":{\"1\":{\"name\":\"Recipe 1\",\"bends\":false,\"floor\":"
            + floor + ",\"bands\":{\"low\":" + Low + ",\"top\":" + Top + "}}}}");
    }

    private static readonly string[] NoTwists = ["s s . . . .", ". . . . . .", ". . . . . .", ". . . . . .", ". . . . . .", ". . . . . ."];

    [Fact(Timeout = 120_000)]
    public async Task With_a_floor_a_miss_that_meets_it_is_shown()
    {
        WriteFloorRecipe("""{"minimums":{"bruteForceExtraMoves":0}}""");
        WriteConcept("high", 1, "top");

        var result = await Task.Run(() => Concept("high", "--count", "2"), TestContext.Current.CancellationToken);
        var page = File.ReadAllText(Path.Combine(Folder("high"), "index.html"));

        Assert.Equal(
            (true, true, true),
            (page.Contains("Aimed at top, reached low", StringComparison.Ordinal),
                page.Contains("--name &quot;NAME&quot; --band low", StringComparison.Ordinal),
                result.Output.Contains("more missed it but meet the chapter's floor", StringComparison.Ordinal)));
    }

    // "low" has no star-limit rule, so a miss landing there keeps the chapter's thresholds, as its --band low line does
    [Fact(Timeout = 120_000)]
    public async Task A_miss_in_a_band_without_star_limits_says_it_uses_the_chapter_s_thresholds()
    {
        WriteFloorRecipe("""{"minimums":{"bruteForceExtraMoves":0}}""");
        WriteConcept("high", 1, "top");

        await Task.Run(() => Concept("high", "--count", "2"), TestContext.Current.CancellationToken);
        var page = File.ReadAllText(Path.Combine(Folder("high"), "index.html"));

        Assert.Equal(
            (true, false),
            (page.Contains("Uses the chapter&#39;s star thresholds.", StringComparison.Ordinal), page.Contains("No reachable star limits.", StringComparison.Ordinal)));
    }

    [Fact(Timeout = 120_000)]
    public async Task With_a_floor_a_miss_below_it_is_dropped()
    {
        WriteFloorRecipe("""{"minimums":{"decoys":1000}}""");
        WriteConcept("high", 1, "top");

        var result = await Task.Run(() => Concept("high", "--count", "2"), TestContext.Current.CancellationToken);

        Assert.Equal(
            (0, true),
            (Directory.GetFiles(Folder("high"), "c*.json").Length, result.Output.Contains("None hit the target", StringComparison.Ordinal)));
    }

    [Fact(Timeout = 120_000)]
    public async Task Floor_reliance_counts_when_the_band_asks_none()
    {
        WriteFloorRecipe("""{"minTwistReliance":1}""");
        WriteConcept("plain", 1, "top", NoTwists);

        await Task.Run(() => Concept("plain", "--count", "2"), TestContext.Current.CancellationToken);

        Assert.Empty(Directory.GetFiles(Folder("plain"), "c*.json"));
    }

    private static BandRecipe BandOf(int minScore, int maxScore) => new(6, 6, 1, 20, null, 2, null, new DifficultyTarget(minScore, maxScore));

    private static readonly IReadOnlyDictionary<string, BandRecipe> ScoreBands = new Dictionary<string, BandRecipe>
    {
        ["easy"] = BandOf(0, 19),
        ["medium"] = BandOf(20, 39),
        ["insane"] = BandOf(80, 89),
    };

    [Theory]
    [InlineData(0, "easy")]
    [InlineData(19, "easy")]
    [InlineData(20, "medium")]
    [InlineData(85, "insane")]
    public void Band_for_a_score_in_a_range_is_that_band(int score, string band)
    {
        Assert.Equal(band, CandidateBatch.BandFor(score, ScoreBands));
    }

    [Fact]
    public void Band_for_a_score_above_every_range_is_the_top_band()
    {
        Assert.Equal("insane", CandidateBatch.BandFor(95, ScoreBands));
    }

    private string Folder(string name = "gap") => Path.Combine(temp.Workspace.CandidatesFolder, $"concept-{name}-seed-1");

    private CommandResult Concept(params string[] args) => ConceptCommand.Run(temp.Workspace, args);

    private string[] Candidates() => Directory.GetFiles(Folder(), "c*.json").Order(StringComparer.Ordinal).ToArray();

    [Fact(Timeout = 30_000)]
    public async Task Writes_candidates_and_a_run_file()
    {
        var result = await Task.Run(() => Concept("gap"), TestContext.Current.CancellationToken);

        Assert.Equal(CommandResult.Done, result.ExitCode);
        Assert.Equal(new RunFile(1, "open", 1, null), RunFile.Parse(File.ReadAllText(Path.Combine(Folder(), "run.json"))));
        Assert.NotEmpty(Candidates());
    }

    [Fact(Timeout = 30_000)]
    public async Task Candidates_keep_the_fixed_walls()
    {
        await Task.Run(() => Concept("gap"), TestContext.Current.CancellationToken);

        Assert.All(Candidates(), file => Assert.All(
            WallColumns, column => Assert.Equal(Tile.Wall, LevelFile.Parse(File.ReadAllText(file)).Map.TileAt(new(2, column)))));
    }

    [Fact(Timeout = 30_000)]
    public async Task Promote_takes_a_concept_candidate()
    {
        await Task.Run(() => Concept("gap"), TestContext.Current.CancellationToken);

        var result = PromoteCommand.Run(temp.Workspace, [Candidates()[0], "--name", "Gap Level"]);

        Assert.Equal(CommandResult.Done, result.ExitCode);
    }

    [Fact(Timeout = 60_000)]
    public async Task Unreachable_target_reports_none_hit()
    {
        WriteConcept("high", 1, "top");

        var result = await Task.Run(() => Concept("high", "--count", "1"), TestContext.Current.CancellationToken);

        Assert.Equal(CommandResult.Done, result.ExitCode);
        Assert.Contains("None hit the target", result.Output, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Combine(Folder("high"), "index.html")));
    }

    [Theory]
    [InlineData("nope", 0, "")]
    [InlineData("Bad_Name", 0, "")]
    [InlineData("far", 9, "open")]
    [InlineData("odd", 1, "nope")]
    public void Refused_and_writes_nothing(string name, int chapter, string band)
    {
        if (chapter > 0)
        {
            WriteConcept(name, chapter, band);
        }

        var result = Concept(name);

        Assert.Equal(CommandResult.Refused, result.ExitCode);
        Assert.False(Directory.Exists(temp.Workspace.CandidatesFolder));
    }

    [Theory]
    [InlineData]
    [InlineData("gap", "--seed")]
    [InlineData("gap", "--colour", "red")]
    public void Usage_mistakes_print_the_usage(params string[] args)
    {
        var result = Concept(args);

        Assert.Equal((CommandResult.UsageMistake, true), (result.ExitCode, result.Output.Contains(ConceptCommand.Usage, StringComparison.Ordinal)));
    }
}
