using AutoFixture.Xunit3;
using MergedCells.Core;

namespace MergedCells.Core.Tests;

public class ColourVisionTests
{
    // Each matrix's rows sum to 1, so a grey stays the same grey
    [Theory]
    [InlineAutoData(ColourDeficiency.Protanopia)]
    [InlineAutoData(ColourDeficiency.Deuteranopia)]
    [InlineAutoData(ColourDeficiency.Tritanopia)]
    public void Greys_are_unchanged(ColourDeficiency kind, byte level)
    {
        var seen = ColourVision.Simulate(new Rgb(level, level, level), kind);

        Assert.True(Math.Abs(seen.R - level) <= 1 && Math.Abs(seen.G - level) <= 1 && Math.Abs(seen.B - level) <= 1, $"{seen}");
    }

    // Machado, Oliveira and Fernandes (2009) at full severity, applied in linear RGB
    [Theory]
    [InlineData(ColourDeficiency.Protanopia, 109, 95, 0)]
    [InlineData(ColourDeficiency.Deuteranopia, 163, 144, 0)]
    [InlineData(ColourDeficiency.Tritanopia, 255, 0, 15)]
    public void Pure_red_matches_Machado(ColourDeficiency kind, byte r, byte g, byte b)
    {
        Assert.Equal(new Rgb(r, g, b), ColourVision.Simulate(new Rgb(255, 0, 0), kind));
    }
}
