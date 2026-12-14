using AutoFixture.Xunit3;

namespace MergedCells.Core.Tests;

public class RgbTests
{
    [Theory, AutoData]
    public void Parse_round_trips(byte r, byte g, byte b)
    {
        var colour = new Rgb(r, g, b);

        Assert.Equal(colour, Rgb.Parse(colour.ToString()));
    }

    [Fact]
    public void To_string_is_lowercase_hash_and_six_digits()
    {
        Assert.Equal("#235e56", new Rgb(0x23, 0x5e, 0x56).ToString());
    }

    [Theory]
    [InlineData("235e56")]
    [InlineData("#235E56")]
    [InlineData("#235e5")]
    [InlineData("#235e5600")]
    [InlineData("#23 e56")]
    [InlineData("")]
    public void Parse_rejects(string text)
    {
        Assert.Throws<FormatException>(() => Rgb.Parse(text));
    }

    [Fact]
    public void Try_parse_refuses_null()
    {
        Assert.False(Rgb.TryParse(null, out _));
    }

    [Theory, AutoData]
    public void Mix_of_0_percent_is_the_other_colour(Rgb colour, Rgb other)
    {
        Assert.Equal(other, colour.Mix(other, 0));
    }

    [Theory, AutoData]
    public void Mix_of_100_percent_is_this_colour(Rgb colour, Rgb other)
    {
        Assert.Equal(colour, colour.Mix(other, 100));
    }

    [Fact]
    public void Mix_rounds_to_the_nearest()
    {
        Assert.Equal(Rgb.Parse("#808080"), Rgb.Parse("#000000").Mix(Rgb.Parse("#ffffff"), 50));
    }
}
