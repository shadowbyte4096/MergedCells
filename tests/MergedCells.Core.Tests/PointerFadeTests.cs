using AutoFixture.Xunit3;

namespace MergedCells.Core.Tests;

public class PointerFadeTests
{
    [Fact]
    public void Fade_starts_hidden()
    {
        Assert.Equal(0, new PointerFade(0.2).Alpha);
    }

    [Theory]
    [AutoData]
    public void Fade_reaches_full_after_its_seconds(byte tenths)
    {
        var seconds = (tenths + 1) / 10.0;
        var fade = new PointerFade(seconds);

        fade.Step(true, seconds);

        Assert.Equal(1, fade.Alpha);
    }

    [Fact]
    public void Fade_steps_part_way()
    {
        var fade = new PointerFade(0.2);

        fade.Step(true, 0.05);

        Assert.Equal(0.25f, fade.Alpha, 3);
    }

    [Fact]
    public void Fade_out_goes_back_to_zero()
    {
        var fade = new PointerFade(0.2);
        fade.Step(true, 0.2);

        fade.Step(false, 0.2);

        Assert.Equal(0, fade.Alpha);
    }

    [Fact]
    public void Step_that_changes_nothing_returns_false()
    {
        Assert.False(new PointerFade(0.2).Step(false, 0.05));
    }

    [Fact]
    public void Step_that_moves_the_fade_returns_true()
    {
        Assert.True(new PointerFade(0.2).Step(true, 0.05));
    }

    [Fact]
    public void HideAtOnce_clears_a_shown_fade()
    {
        var fade = new PointerFade(0.2);
        fade.Step(true, 0.2);

        fade.HideAtOnce();

        Assert.Equal(0, fade.Alpha);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Fade_time_must_be_positive_and_finite(double seconds)
    {
        Assert.Equal("camera.pointerFadeSeconds", Assert.Throws<ArgumentOutOfRangeException>(() => new PointerFade(seconds)).ParamName);
    }

    // Reduced motion: shown or hidden at once, as the fade would end
    [Theory]
    [InlineData(true, 1f)]
    [InlineData(false, 0f)]
    public void Snap_shows_and_hides_at_once(bool shown, float alpha)
    {
        var fade = new PointerFade(0.2);
        fade.Step(!shown, 0.2);

        fade.Snap(shown);

        Assert.Equal(alpha, fade.Alpha);
    }
}
