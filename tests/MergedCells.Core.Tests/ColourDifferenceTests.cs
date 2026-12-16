using AutoFixture.Xunit3;
using MergedCells.Core;

namespace MergedCells.Core.Tests;

public class ColourDifferenceTests
{
    // Pairs 1, 7, 17, 18 and 25 of Sharma, Wu and Dalal's (2005) CIEDE2000 test data
    [Theory]
    [InlineData(50.0, 2.6772, -79.7751, 50.0, 0.0, -82.7485, 2.0425)]
    [InlineData(50.0, 0.0, 0.0, 50.0, -1.0, 2.0, 2.3669)]
    [InlineData(50.0, 2.5, 0.0, 73.0, 25.0, -18.0, 27.1492)]
    [InlineData(50.0, 2.5, 0.0, 61.0, -5.0, 29.0, 22.8977)]
    [InlineData(60.2574, -34.0099, 36.2677, 60.4626, -34.1751, 39.4387, 1.2644)]
    public void Matches_Sharma_s_published_pairs(double l1, double a1, double b1, double l2, double a2, double b2, double expected)
    {
        Assert.Equal(expected, ColourDifference.Ciede2000(new Lab(l1, a1, b1), new Lab(l2, a2, b2)), 4);
    }

    [Fact]
    public void Srgb_red_has_its_published_lab()
    {
        var lab = ColourDifference.ToLab(new Rgb(255, 0, 0));

        Assert.Equal((53.24, 80.09, 67.20), (Math.Round(lab.L, 2), Math.Round(lab.A, 2), Math.Round(lab.B, 2)));
    }

    [Theory]
    [AutoData]
    public void The_same_colour_is_zero_apart(Rgb colour)
    {
        Assert.Equal(0, ColourDifference.Ciede2000(colour, colour), 9);
    }
}
