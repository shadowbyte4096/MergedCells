using AutoFixture.Xunit3;

namespace MergedCells.Core.Tests;

public class PageSlideTests
{
    [Theory]
    [AutoData]
    public void Slide_starts_where_it_is(float from, float to)
    {
        Assert.Equal(from, new PageSlide(from, to, 0.25).At(0));
    }

    [Theory]
    [AutoData]
    public void Slide_ends_where_it_is_going(float from, float to, byte tenths)
    {
        var seconds = (tenths + 1) / 10.0;
        var slide = new PageSlide(from, to, seconds);

        Assert.Equal((to, to, true), (slide.At(seconds), slide.At(seconds * 2), slide.IsDone(seconds)));
    }

    [Fact]
    public void Slide_is_not_done_part_way()
    {
        Assert.False(new PageSlide(0, -720, 0.25).IsDone(0.1));
    }

    [Fact]
    public void Slide_eases_to_a_stop()
    {
        Assert.Equal(-630, new PageSlide(0, -720, 0.25).At(0.125), 3);
    }
}
