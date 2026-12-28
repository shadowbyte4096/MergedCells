using AutoFixture.Xunit3;

namespace MergedCells.Core.Tests;

public class SecondTapTests
{
    private const double GuardSeconds = 0.5;

    private long now;

    private SecondTap Tap() => new(GuardSeconds, () => now);

    private SecondTap Armed()
    {
        var tap = Tap();
        tap.Press();
        return tap;
    }

    [Theory]
    [AutoData]
    public void First_press_arms(long start)
    {
        now = start;

        Assert.Equal(TapResult.Armed, Tap().Press());
    }

    [Theory]
    [InlineData(0, TapResult.TooSoon)]
    [InlineData(499, TapResult.TooSoon)]
    [InlineData(500, TapResult.Confirmed)]
    public void Second_press_confirms_only_after_the_guard(long later, TapResult expected)
    {
        var tap = Armed();
        now += later;

        Assert.Equal(expected, tap.Press());
    }

    // The guard runs from the arming, so an impatient tapper isn't held off for ever
    [Fact]
    public void Press_that_came_too_soon_does_not_start_the_guard_again()
    {
        var tap = Armed();
        now += 499;
        tap.Press();
        now += 1;

        Assert.Equal(TapResult.Confirmed, tap.Press());
    }

    [Fact]
    public void Press_after_a_confirmed_one_arms_again()
    {
        var tap = Armed();
        now += 500;
        tap.Press();

        Assert.Equal(TapResult.Armed, tap.Press());
    }

    [Fact]
    public void Press_after_disarming_arms_again()
    {
        var tap = Armed();
        now += 500;
        tap.Disarm();

        Assert.Equal(TapResult.Armed, tap.Press());
    }
}
