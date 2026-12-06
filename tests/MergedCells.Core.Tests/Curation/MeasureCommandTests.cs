using System.Text;
using System.Text.Json.Nodes;
using AutoFixture;
using MergedCells.Curation;

namespace MergedCells.Core.Tests;

// On TempWorkspace's own small campaign, whose level 1 (Alpha) has TestMaps.Example's layout
public sealed class MeasureCommandTests : IDisposable
{
    private static readonly Fixture Fixture = new();

    private readonly TempWorkspace temp = new();

    public void Dispose() => temp.Dispose();

    private string ExportPath => Path.Combine(temp.Root, "builds", "export.json");

    private CommandResult Measure(params string[] args) => MeasureCommand.Run(temp.Workspace, args);

    private void WriteExport(string text, Encoding? encoding = null)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(ExportPath)!);
        File.WriteAllText(ExportPath, text, encoding ?? new UTF8Encoding(false));
    }

    private static string Export(params PlayRecord[] records)
    {
        var rows = new JsonArray();
        foreach (var record in records)
        {
            rows.Add(new JsonObject { ["record"] = PlayRecordFile.Write(record) });
        }
        return new JsonObject { ["rows"] = rows }.ToJsonString();
    }

    private static PlayRecord[] TwoVisitsToAlpha()
    {
        var player = Fixture.Create<Guid>();
        return Enumerable.Range(0, 2)
            .Select(_ => PlayRecords.Record(PlayRecords.Campaign(TestMaps.Example()) with { Player = player, Level = 1, SeenBefore = false }))
            .ToArray();
    }

    [Fact]
    public void No_file_is_a_usage_mistake()
    {
        var result = Measure();

        Assert.Equal((CommandResult.UsageMistake, true), (result.ExitCode, result.Output.Contains(MeasureCommand.Usage, StringComparison.Ordinal)));
    }

    [Fact]
    public void Two_files_is_a_usage_mistake()
    {
        var result = Measure(ExportPath, ExportPath);

        Assert.Equal((CommandResult.UsageMistake, true), (result.ExitCode, result.Output.Contains(MeasureCommand.Usage, StringComparison.Ordinal)));
    }

    [Fact]
    public void An_option_is_a_usage_mistake()
    {
        var result = Measure(ExportPath, "--seed", "1");

        Assert.Equal((CommandResult.UsageMistake, true), (result.ExitCode, result.Output.Contains(MeasureCommand.Usage, StringComparison.Ordinal)));
    }

    [Fact]
    public void A_missing_file_is_refused()
    {
        Assert.Equal(CommandResult.Refused, Measure(ExportPath).ExitCode);
    }

    [Fact]
    public void A_file_that_is_not_an_export_is_refused_and_gives_the_export_query()
    {
        WriteExport("{}");

        var result = Measure(ExportPath);

        Assert.Equal((CommandResult.Refused, true), (result.ExitCode, result.Output.Contains(MeasureCommand.ExportQuery, StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData("2 campaign visits")]
    [InlineData("1 player")]
    public void Header_counts_the_matched_visits_and_players(string expected)
    {
        WriteExport(Export(TwoVisitsToAlpha()));

        var result = Measure(ExportPath);

        Assert.Equal((CommandResult.Done, true), (result.ExitCode, result.Output.Contains(expected, StringComparison.Ordinal)));
    }

    // A level's row: place, ID, name, players, won, pace, by pace, restarts, undos, catches, over par, left
    private string[] Row(string name) =>
        Measure(ExportPath).Output.Split('\n').Single(text => text.Contains(name, StringComparison.Ordinal))
            .Split(' ', StringSplitOptions.RemoveEmptyEntries);

    [Fact]
    public void A_level_nobody_played_shows_a_dash_for_its_pace()
    {
        WriteExport(Export(TwoVisitsToAlpha()));

        Assert.Equal(["–", "–"], Row("Epsilon")[5..7]);
    }

    [Fact]
    public void A_levels_row_shows_its_players_wins_and_visits_left()
    {
        var won = PlayRecords.Record(PlayRecords.Campaign(TestMaps.Example()) with { Level = 1, SeenBefore = false }) with { Outcome = PlayOutcome.Won };
        var left = PlayRecords.Record(PlayRecords.Campaign(TestMaps.Example()) with { Level = 1, SeenBefore = false }) with { Outcome = PlayOutcome.Left };
        WriteExport(Export(won, left));

        var row = Row("Alpha");

        Assert.Equal(["2", "1", "1"], [row[3], row[4], row[^1]]);
    }

    [Fact]
    public void Reads_an_export_written_as_utf16()
    {
        WriteExport(Export(TwoVisitsToAlpha()), Encoding.Unicode);

        Assert.Equal(CommandResult.Done, Measure(ExportPath).ExitCode);
    }

    [Theory]
    [InlineData("measure <export file>")]
    [InlineData(MeasureCommand.ExportQuery)]
    public void Help_lists_measure(string expected)
    {
        Assert.Contains(expected, Program.HelpText, StringComparison.Ordinal);
    }
}
