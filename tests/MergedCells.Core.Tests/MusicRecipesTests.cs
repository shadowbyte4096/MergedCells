using System.Text.Json;
using System.Text.Json.Nodes;
using MergedCells.Curation;

namespace MergedCells.Core.Tests;

public class MusicRecipesTests
{
    private static readonly string Shipped = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "curation", "music.json"));

    private static string Edited(Action<JsonNode> edit)
    {
        var file = JsonNode.Parse(Shipped)!;
        edit(file);
        return file.ToJsonString();
    }

    private static string WithGlassNote(string note) => Edited(file => file["phrases"]![0]!["glass"]![0]!["note"] = note);

    private static string Problem(string json) => Assert.ThrowsAny<JsonException>(() => MusicRecipes.Parse(json)).Message;

    [Fact]
    public void Shipped_recipes_have_a_phrase_for_each_file()
    {
        Assert.Equal(MusicPhrases.All.Count, MusicRecipes.Parse(Shipped).Phrases.Count);
    }

    [Theory]
    [InlineData("A4", 440)]
    [InlineData("C4", 261.63)]
    [InlineData("G3", 196.00)]
    public void A_note_is_read_as_its_pitch(string note, double pitch)
    {
        Assert.Equal(pitch, MusicRecipes.Parse(WithGlassNote(note)).Phrases[0].Glass[0].Pitch, 0.01);
    }

    [Theory]
    [InlineData("F4")]
    [InlineData("B3")]
    [InlineData("C#4")]
    [InlineData("H2")]
    [InlineData("")]
    public void Parse_refuses_a_note_outside_the_five(string note)
    {
        Assert.Contains("phrases[0]", Problem(WithGlassNote(note)));
    }

    [Fact]
    public void Parse_refuses_a_chord_note_outside_the_five()
    {
        Assert.Contains("phrases[0].pad[0]", Problem(Edited(file => file["phrases"]![0]!["pad"]![0]!["notes"] = "C3 F3 G3")));
    }

    [Fact]
    public void Parse_refuses_an_unknown_key()
    {
        Assert.Contains("wett", Problem(Edited(file => file["echo"]!["wett"] = 1)));
    }

    [Fact]
    public void Parse_refuses_a_repeated_key()
    {
        Assert.Contains("echo", Problem(Shipped.Replace("\"echo\":", "\"echo\": { \"seconds\": 1, \"dry\": 1, \"wet\": 0, \"power\": 1, \"smooth\": 1 },\n  \"echo\":")));
    }

    [Fact]
    public void Parse_refuses_an_empty_phrase()
    {
        Assert.Contains("phrases[1]", Problem(Edited(file =>
        {
            file["phrases"]![1]!["pad"] = new JsonArray();
            file["phrases"]![1]!["glass"] = new JsonArray();
        })));
    }

    [Fact]
    public void Parse_refuses_the_wrong_number_of_phrases()
    {
        Assert.Contains("phrases", Problem(Edited(file => file["phrases"]!.AsArray().RemoveAt(0))));
    }

    [Theory]
    [InlineData("seconds", 0)]
    [InlineData("seconds", 61)]
    [InlineData("at", -1)]
    public void Parse_refuses_a_chord_number_out_of_range(string key, double value)
    {
        Assert.Contains($"phrases[0].pad[0].{key}", Problem(Edited(file => file["phrases"]![0]!["pad"]![0]![key] = value)));
    }

    [Theory]
    [InlineData("seconds", 0)]
    [InlineData("seconds", 11)]
    [InlineData("wet", 2)]
    public void Parse_refuses_an_echo_number_out_of_range(string key, double value)
    {
        Assert.Contains($"echo.{key}", Problem(Edited(file => file["echo"]![key] = value)));
    }
}
