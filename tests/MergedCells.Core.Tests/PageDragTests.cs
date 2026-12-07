namespace MergedCells.Core.Tests;

// Threshold 40 on a 720-wide page: the turn point is 180 from rest, a flick 700 units a second over the drag's last 0.05 s
public class PageDragTests
{
    private const float Threshold = 40;
    private const float Y = 500;

    private static readonly LevelSelectConfig Config = new()
    {
        PageSeconds = 0.25,
        TurnPercent = 25,
        EdgePercent = 25,
        FlickSpeed = 700,
        FlickSeconds = 0.05,
        CurrentTilePercent = 33,
    };

    private static readonly PageEdges BothNeighbours = new(720, true, true);

    private static PageDrag PressedAt(float x, PageEdges? edges = null)
    {
        var drag = new PageDrag(Threshold, Config);
        drag.Press(0, x, Y, 0, edges ?? BothNeighbours);
        return drag;
    }

    [Fact]
    public void Drag_under_the_threshold_does_not_follow()
    {
        var drag = PressedAt(400);

        drag.Drag(0, 370, Y, 0.1);

        Assert.False(drag.Following);
    }

    [Fact]
    public void Drag_that_starts_vertical_never_follows()
    {
        var drag = PressedAt(400);
        drag.Drag(0, 400, Y + 50, 0.1);

        drag.Drag(0, 100, Y + 50, 0.2);

        Assert.False(drag.Following);
    }

    // The page's scroll container moves it, so the tile the drag started on mustn't open when the finger lifts
    [Theory]
    [InlineData(-60, true)]
    [InlineData(60, true)]
    [InlineData(30, false)]
    public void Vertical_drag_past_the_threshold_scrolls(float dy, bool scrolled)
    {
        var drag = PressedAt(400);

        drag.Drag(0, 400, Y + dy, 0.1);

        Assert.Equal(scrolled, drag.Scrolled);
    }

    [Fact]
    public void Sideways_drag_does_not_scroll()
    {
        var drag = PressedAt(400);

        drag.Drag(0, 300, Y + 20, 0.1);

        Assert.False(drag.Scrolled);
    }

    [Fact]
    public void Next_press_clears_scrolled()
    {
        var drag = PressedAt(400);
        drag.Drag(0, 400, Y + 60, 0.1);
        drag.Release(0, 400, Y + 60, 0.2);

        drag.Press(0, 400, Y, 1, BothNeighbours);

        Assert.False(drag.Scrolled);
    }

    [Theory]
    [InlineData(-100, -60)]
    [InlineData(100, 60)]
    public void Sideways_drag_follows_less_the_threshold(float dx, float offset)
    {
        var drag = PressedAt(400);

        drag.Drag(0, 400 + dx, Y, 0.1);

        Assert.Equal((true, offset), (drag.Following, drag.Offset));
    }

    [Fact]
    public void Drag_back_inside_the_threshold_rests()
    {
        var drag = PressedAt(400);
        drag.Drag(0, 300, Y, 0.1);

        drag.Drag(0, 390, Y, 0.2);

        Assert.Equal(0, drag.Offset);
    }

    [Fact]
    public void Drag_with_no_forward_page_gives_a_quarter()
    {
        var drag = PressedAt(400, new PageEdges(720, true, false));

        drag.Drag(0, 260, Y, 0.1);

        Assert.Equal(-25, drag.Offset);
    }

    [Theory]
    [InlineData(-140, -25)]
    [InlineData(140, 25)]
    public void Drag_with_no_neighbours_gives_at_both_ends(float dx, float offset)
    {
        var drag = PressedAt(400, new PageEdges(720, false, false));

        drag.Drag(0, 400 + dx, Y, 0.1);

        Assert.Equal(offset, drag.Offset);
    }

    [Fact]
    public void Second_finger_stops_following()
    {
        var drag = PressedAt(400);
        drag.Drag(0, 300, Y, 0.1);

        drag.Press(1, 200, Y, 0.2, BothNeighbours);

        Assert.Equal((false, 0f), (drag.Following, drag.Offset));
    }

    [Fact]
    public void Release_past_the_turn_point_turns_forward()
    {
        var drag = PressedAt(500);
        drag.Drag(0, 300, Y, 1);

        Assert.Equal(PageTurn.Forward, drag.Release(0, 260, Y, 2));
    }

    [Fact]
    public void Release_past_the_turn_point_turns_back()
    {
        var drag = PressedAt(200);
        drag.Drag(0, 400, Y, 1);

        Assert.Equal(PageTurn.Back, drag.Release(0, 440, Y, 2));
    }

    [Fact]
    public void Release_past_the_turn_point_turns_even_after_a_flick_back()
    {
        var drag = PressedAt(500);
        drag.Drag(0, 180, Y, 1);
        drag.Drag(0, 230, Y, 1.04);

        Assert.Equal(PageTurn.Forward, drag.Release(0, 260, Y, 1.06));
    }

    [Fact]
    public void Flick_short_of_the_turn_point_turns()
    {
        var drag = PressedAt(400);
        drag.Drag(0, 380, Y, 0.47);
        drag.Drag(0, 340, Y, 0.5);

        Assert.Equal(PageTurn.Forward, drag.Release(0, 300, Y, 0.52));
    }

    [Fact]
    public void Slow_release_short_of_the_turn_point_stays()
    {
        var drag = PressedAt(400);
        drag.Drag(0, 340, Y, 0.5);

        Assert.Equal(PageTurn.Stay, drag.Release(0, 300, Y, 1.5));
    }

    [Fact]
    public void Flick_away_from_the_drags_side_stays()
    {
        var drag = PressedAt(400);
        drag.Drag(0, 260, Y, 0.47);

        Assert.Equal(PageTurn.Stay, drag.Release(0, 300, Y, 0.52));
    }

    [Fact]
    public void Release_with_no_neighbour_on_that_side_stays()
    {
        var drag = PressedAt(900, new PageEdges(720, true, false));
        drag.Drag(0, 100, Y, 0.5);

        Assert.Equal(PageTurn.Stay, drag.Release(0, 60, Y, 0.52));
    }

    [Fact]
    public void Release_in_the_same_instant_as_the_last_drag_uses_the_drags_speed()
    {
        var drag = PressedAt(400);
        drag.Drag(0, 380, Y, 0.47);
        drag.Drag(0, 300, Y, 0.52);

        Assert.Equal(PageTurn.Forward, drag.Release(0, 300, Y, 0.52));
    }

    // Android's lift comes a few milliseconds after the last move, where it was
    [Fact]
    public void Release_just_after_the_last_drag_where_it_was_uses_the_drags_speed()
    {
        var drag = PressedAt(400);
        drag.Drag(0, 380, Y, 0.47);
        drag.Drag(0, 300, Y, 0.52);

        Assert.Equal(PageTurn.Forward, drag.Release(0, 300, Y, 0.523));
    }

    // A move and the lift handled in one input flush are microseconds apart: a unit's wobble must not read as a flick
    [Fact]
    public void Release_a_unit_along_just_after_a_slow_drag_stays()
    {
        var drag = PressedAt(400);
        drag.Drag(0, 340, Y, 1);
        drag.Drag(0, 300, Y, 2);

        Assert.Equal(PageTurn.Stay, drag.Release(0, 299, Y, 2.0005));
    }

    [Fact]
    public void Release_after_holding_still_stays()
    {
        var drag = PressedAt(400);
        drag.Drag(0, 380, Y, 0.47);
        drag.Drag(0, 300, Y, 0.52);

        Assert.Equal(PageTurn.Stay, drag.Release(0, 300, Y, 1));
    }

    [Fact]
    public void Release_keeps_the_offset_at_the_lift()
    {
        var drag = PressedAt(400);
        drag.Drag(0, 340, Y, 0.5);

        drag.Release(0, 300, Y, 1.5);

        Assert.Equal((false, -60f), (drag.Following, drag.Offset));
    }

    [Fact]
    public void Release_without_following_stays()
    {
        var drag = PressedAt(400);

        Assert.Equal(PageTurn.Stay, drag.Release(0, 390, Y, 0.1));
    }

    [Fact]
    public void Release_of_the_second_finger_stays()
    {
        var drag = PressedAt(500);
        drag.Drag(0, 300, Y, 1);
        drag.Press(1, 200, Y, 1.1, BothNeighbours);

        Assert.Equal(PageTurn.Stay, drag.Release(1, 100, Y, 1.2));
    }

    [Fact]
    public void Reset_forgets_the_gesture()
    {
        var drag = PressedAt(400);
        drag.Drag(0, 300, Y, 0.1);

        drag.Reset();

        Assert.Equal((false, 0f, false), (drag.Following, drag.Offset, drag.Touching));
    }

    [Fact]
    public void Press_is_touching_before_any_drag()
    {
        var drag = PressedAt(400);

        Assert.True(drag.Touching);
    }

    [Fact]
    public void Touching_lasts_until_the_last_finger_lifts()
    {
        var drag = PressedAt(400);
        drag.Press(1, 200, Y, 0.1, BothNeighbours);

        drag.Release(0, 400, Y, 0.2);

        Assert.True(drag.Touching);
    }

    [Fact]
    public void Release_of_the_last_finger_ends_touching()
    {
        var drag = PressedAt(400);

        drag.Release(0, 400, Y, 0.1);

        Assert.False(drag.Touching);
    }
}
