using System.Text.Json;
using System.Text.Json.Nodes;
using AutoFixture;
using MergedCells.Curation;

namespace MergedCells.Core.Tests;

public sealed class PlayRecordExportTests
{
    private static readonly Fixture Fixture = new();

    private static PlayRecord NewRecord() => PlayRecords.Record(PlayRecords.Campaign(TestMaps.Example()));

    private static string Export(params string[] lines)
    {
        var rows = new JsonArray();
        foreach (var line in lines)
        {
            rows.Add(new JsonObject { ["record"] = line });
        }
        return new JsonObject { ["boundary"] = Fixture.Create<string>(), ["rows"] = rows }.ToJsonString();
    }

    [Fact]
    public void Reads_the_record_in_each_row()
    {
        var first = NewRecord();
        var second = NewRecord();

        var export = PlayRecordExport.Parse(Export(PlayRecordFile.Write(first), PlayRecordFile.Write(second)));

        Assert.Equal([first.Start.Id, second.Start.Id], export.Records.Select(record => record.Start.Id));
    }

    [Fact]
    public void Reads_a_record_whose_keys_the_server_reordered()
    {
        var record = NewRecord();
        var line = JsonNode.Parse(PlayRecordFile.Write(record))!.AsObject();
        var reordered = new JsonObject();
        foreach (var (key, value) in line.Reverse().ToList())
        {
            reordered[key] = value?.DeepClone();
        }

        var export = PlayRecordExport.Parse(Export(reordered.ToJsonString(new JsonSerializerOptions { WriteIndented = true })));

        Assert.Equal(record.Start.Id, Assert.Single(export.Records).Start.Id);
    }

    [Fact]
    public void Counts_a_row_that_does_not_read_as_unreadable()
    {
        var export = PlayRecordExport.Parse(Export("not a record"));

        Assert.Equal((0, 1), (export.Records.Count, export.Unreadable));
    }

    [Fact]
    public void Counts_a_newer_record_as_unreadable()
    {
        var line = JsonNode.Parse(PlayRecordFile.Write(NewRecord()))!.AsObject();
        line["version"] = PlayRecordFile.CurrentVersion + 1;

        var export = PlayRecordExport.Parse(Export(line.ToJsonString()));

        Assert.Equal(1, export.Unreadable);
    }

    [Fact]
    public void Reads_text_with_a_byte_order_mark()
    {
        var export = PlayRecordExport.Parse((char)0xFEFF + Export(PlayRecordFile.Write(NewRecord())));

        Assert.Single(export.Records);
    }

    // The Supabase CLI writes this shape outside an agent's shell, and wraps it in {"boundary", "rows"} inside one
    [Fact]
    public void Reads_rows_written_as_a_bare_list()
    {
        var record = NewRecord();
        var rows = new JsonArray { new JsonObject { ["record"] = PlayRecordFile.Write(record) } };

        var export = PlayRecordExport.Parse(rows.ToJsonString());

        Assert.Equal(record.Start.Id, Assert.Single(export.Records).Start.Id);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"rows":[{"r":"x"}]}""")]
    [InlineData("""{"rows":[{"record":1}]}""")]
    [InlineData("rows")]
    public void Refuses_text_that_is_not_an_export(string text) =>
        Assert.Throws<InvalidDataException>(() => PlayRecordExport.Parse(text));
}
