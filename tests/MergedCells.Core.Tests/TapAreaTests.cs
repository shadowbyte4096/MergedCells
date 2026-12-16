using MergedCells.Core;

namespace MergedCells.Core.Tests;

public class TapAreaTests
{
    private static readonly TapBox Screen = new(0, 0, 720, 1280);

    [Fact]
    public void A_box_already_big_enough_is_unchanged()
    {
        var box = new TapBox(100, 100, 120, 90);

        Assert.Equal(box, TapArea.Padded(box, 84, Screen));
    }

    [Fact]
    public void A_short_side_grows_evenly_to_the_minimum()
    {
        Assert.Equal(new TapBox(84, 84, 84, 84), TapArea.Padded(new TapBox(100, 100, 52, 52), 84, Screen));
    }

    [Fact]
    public void Only_the_short_side_grows()
    {
        Assert.Equal(new TapBox(100, 84, 200, 84), TapArea.Padded(new TapBox(100, 100, 200, 52), 84, Screen));
    }

    // The bounds are the button's bar: padding never reaches past it, so a swipe starting on the board reaches the board
    [Theory]
    [InlineData(90, 0, 1000, 1000, 90, 84, 78, 84)]
    [InlineData(0, 90, 1000, 1000, 84, 90, 84, 78)]
    [InlineData(0, 0, 160, 1000, 84, 84, 76, 84)]
    [InlineData(0, 0, 1000, 160, 84, 84, 84, 76)]
    public void Padding_is_clipped_to_the_bounds(
        double boundsX, double boundsY, double boundsWidth, double boundsHeight, double x, double y, double width, double height)
    {
        var padded = TapArea.Padded(new TapBox(100, 100, 52, 52), 84, new TapBox(boundsX, boundsY, boundsWidth, boundsHeight));

        Assert.Equal(new TapBox(x, y, width, height), padded);
    }

    // A button partly outside its bar still answers on its own drawn area
    [Fact]
    public void Clipping_never_shrinks_the_button_itself()
    {
        var box = new TapBox(100, 100, 52, 52);

        Assert.Equal(box, TapArea.Padded(box, 84, new TapBox(120, 120, 10, 10)));
    }

    [Fact]
    public void A_minimum_of_zero_leaves_the_box_alone()
    {
        var box = new TapBox(100, 100, 52, 52);

        Assert.Equal(box, TapArea.Padded(box, 0, Screen));
    }

    [Theory]
    [InlineData(10, 20, true)]
    [InlineData(39.9, 59.9, true)]
    [InlineData(40, 30, false)]
    [InlineData(20, 60, false)]
    [InlineData(9.9, 30, false)]
    public void Contains_includes_the_low_edge_and_excludes_the_high_edge(double x, double y, bool expected)
    {
        Assert.Equal(expected, new TapBox(10, 20, 30, 40).Contains(x, y));
    }
}
