using System.Text.Json;
using System.Text.Json.Nodes;
using MergedCells.Curation;

namespace MergedCells.Core.Tests;

public class SoundRecipesTests
{
    private static readonly string Shipped = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "curation", "sounds.json"));

    private static string Edited(Action<JsonNode> edit)
    {
        var file = JsonNode.Parse(Shipped)!;
        edit(file);
        return file.ToJsonString();
    }

    private static string Problem(string json) => Assert.ThrowsAny<JsonException>(() => SoundRecipes.Parse(json)).Message;

    [Fact]
    public void Shipped_recipes_name_every_sound()
    {
        Assert.Equal(Sounds.All.Order(), SoundRecipes.Parse(Shipped).Sounds.Keys.Order());
    }

    [Fact]
    public void Parse_refuses_an_unknown_key()
    {
        Assert.Contains("pich", Problem(Edited(file => file["sounds"]![Sounds.Trap]![0]!["pich"] = 1)));
    }

    [Fact]
    public void Parse_refuses_an_unknown_instrument()
    {
        Assert.Contains("kazoo", Problem(Edited(file => file["sounds"]![Sounds.Star(1)]![0]!["play"] = "kazoo")));
    }

    [Fact]
    public void Parse_refuses_a_sound_the_game_does_not_name()
    {
        Assert.Contains("whistle", Problem(Edited(file => file["sounds"]!["whistle"] = file["sounds"]![Sounds.Trap]!.DeepClone())));
    }

    [Fact]
    public void Parse_refuses_a_missing_sound()
    {
        Assert.Contains(Sounds.Trap, Problem(Edited(file => file["sounds"]!.AsObject().Remove(Sounds.Trap))));
    }

    [Fact]
    public void Parse_refuses_a_layer_of_two_kinds()
    {
        Assert.Contains(Sounds.Star(1), Problem(Edited(file => file["sounds"]![Sounds.Star(1)]![0]!["tone"] = "sine")));
    }

    [Theory]
    [InlineData("strength", 0)]
    [InlineData("strength", 2)]
    [InlineData("pitch", 0)]
    [InlineData("at", -1)]
    public void Parse_refuses_a_layer_number_out_of_range(string key, double value)
    {
        Assert.Contains(key, Problem(Edited(file => file["sounds"]![Sounds.Star(1)]![0]![key] = value)));
    }
}
