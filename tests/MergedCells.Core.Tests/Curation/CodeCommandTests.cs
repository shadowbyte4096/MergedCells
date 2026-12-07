using AutoFixture;
using MergedCells.Curation;
using static MergedCells.Core.Tests.TestMaps;

namespace MergedCells.Core.Tests;

public sealed class CodeCommandTests : IDisposable
{
    private readonly TempWorkspace temp = new();

    private readonly Fixture fixture = new();

    public void Dispose() => temp.Dispose();

    private string CodesFolder => Path.Combine(temp.Workspace.CandidatesFolder, "codes");

    private CommandResult Code(params string[] args) => CodeCommand.Run(temp.Workspace, args);

    // Names from AutoFixture are GUID-like, so the name is cut to fit a custom level's limit
    private static (string Code, string Name) CodeFor(Fixture fixture, Map map)
    {
        var name = fixture.Create<string>()[..20];
        return (ShareCode.Write(new CustomLevel(fixture.Create<Guid>(), name, map, fixture.Create<DateTimeOffset>())), name);
    }

    private (string Code, string Name) CodeFor(Map map) => CodeFor(fixture, map);

    private string WrittenFile(string name) => Path.Combine(CodesFolder, CampaignFiles.FileNameFor(name));

    [Fact]
    public void Writes_a_level_file_with_the_code_s_map_and_par()
    {
        var map = TempWorkspace.ReachableMap();
        var (code, name) = CodeFor(map);

        Code(code, "--chapter", "2");
        var level = LevelFile.Parse(File.ReadAllText(WrittenFile(name)));

        Assert.Equal(
            (LevelFingerprint.Of(map, Solver.Solve(map).Par!.Value), 2, name),
            (LevelFingerprint.Of(level.Map, level.Par), level.Chapter, level.Name));
    }

    [Fact]
    public void Reads_a_code_inside_a_longer_message()
    {
        var (code, name) = CodeFor(TempWorkspace.ReachableMap());

        var result = Code($"1. Some level 🎹 \n{code}", "--chapter", "2");

        Assert.Equal((CommandResult.Done, true), (result.ExitCode, File.Exists(WrittenFile(name))));
    }

    [Fact]
    public void Prints_the_band_and_the_promote_line()
    {
        var (code, name) = CodeFor(TempWorkspace.ReachableMap());

        var result = Code(code, "--chapter", "2");

        Assert.Contains($"--name \"{name}\" --band medium", result.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void Promote_takes_the_written_file()
    {
        var (code, name) = CodeFor(TempWorkspace.ReachableMap());
        Code(code, "--chapter", "2");

        var result = PromoteCommand.Run(temp.Workspace, [WrittenFile(name), "--name", "From A Code", "--band", "medium"]);

        Assert.Equal(CommandResult.Done, result.ExitCode);
    }

    public static TheoryData<string> BadCodes()
    {
        var (good, _) = CodeFor(new Fixture(), TempWorkspace.ReachableMap());
        var damaged = good[..10] + (good[10] == 'A' ? 'B' : 'A') + good[11..];
        return new TheoryData<string> { "hello", damaged, "MC2-AAAA" };
    }

    [Theory]
    [MemberData(nameof(BadCodes))]
    public void A_code_that_doesn_t_read_is_refused_and_writes_nothing(string code)
    {
        var result = Code(code, "--chapter", "2");

        Assert.Equal((CommandResult.Refused, false), (result.ExitCode, Directory.Exists(CodesFolder)));
    }

    [Fact]
    public void A_chapter_the_recipes_lack_is_refused_and_writes_nothing()
    {
        var (code, _) = CodeFor(TempWorkspace.ReachableMap());

        var result = Code(code, "--chapter", "9");

        Assert.Equal((CommandResult.Refused, false), (result.ExitCode, Directory.Exists(CodesFolder)));
    }

    public static TheoryData<string, string> MapsShippedLevelsMayNotHave() => new()
    {
        { "sealed", "can't be won" },
        { "looping", "loops" },
        { "dead end", "dead end" },
        { "idle trap", "must matter" },
    };

    private static Map Broken(string kind) => kind switch
    {
        "sealed" => Map.Create(Grid("AB", "CD"), new(0, 0), new(1, 1), Walls(2, 2, (0, 1), (1, 0))),
        "looping" => LoopingLane(),
        // The trap at [0, 3] catches only Right from [0, 2], which no tempting route makes (TwistRelianceTests)
        "idle trap" => Map.Create(ExampleRegions(), ExampleStart, ExampleEnd, Traps(4, 4, (0, 3))),
        _ => Map.Create(Grid("AAAA", "ABAA", "AAAA"), new(1, 0), new(1, 1)),
    };

    [Theory]
    [MemberData(nameof(MapsShippedLevelsMayNotHave))]
    public void Refuses_a_map_shipped_levels_may_not_have(string kind, string rule)
    {
        var (code, _) = CodeFor(Broken(kind));

        var result = Code(code, "--chapter", "2");

        Assert.Equal((CommandResult.Refused, true, false), (result.ExitCode, result.Output.Contains(rule, StringComparison.Ordinal), Directory.Exists(CodesFolder)));
    }

    [Fact]
    public void The_tool_runs_code_by_name()
    {
        var (code, name) = CodeFor(TempWorkspace.ReachableMap());

        var result = Program.Run(["--root", temp.Root, "code", code, "--chapter", "2"], temp.Root);

        Assert.Equal((CommandResult.Done, true), (result.ExitCode, File.Exists(WrittenFile(name))));
    }

    [Fact]
    public void Help_names_the_code_command()
    {
        Assert.Contains("code <share code> --chapter <n>", Program.HelpText, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData]
    [InlineData("MC1-AAAA")]
    [InlineData("MC1-AAAA", "MC1-BBBB", "--chapter", "2")]
    [InlineData("MC1-AAAA", "--chapter")]
    public void Usage_mistakes_print_the_usage(params string[] args)
    {
        var result = Code(args);

        Assert.Equal((CommandResult.UsageMistake, true), (result.ExitCode, result.Output.Contains(CodeCommand.Usage, StringComparison.Ordinal)));
    }
}
