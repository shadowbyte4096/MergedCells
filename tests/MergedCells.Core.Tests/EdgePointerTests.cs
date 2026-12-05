using System.Numerics;

namespace MergedCells.Core.Tests;

public class EdgePointerTests
{
    // Its middle is (360, 700); shrunk by the inset it runs from (44, 144) to (676, 1256)
    private static readonly BoardRect Band = new(0, 100, 720, 1200);
    private const float Inset = 44;

    [Fact]
    public void Target_inside_the_band_has_no_pointer()
    {
        Assert.Null(EdgePointer.Place(Band, new Vector2(360, 700), Inset));
    }

    [Fact]
    public void Target_on_the_bands_edge_has_no_pointer()
    {
        Assert.Null(EdgePointer.Place(Band, new Vector2(720, 700), Inset));
    }

    [Theory]
    [InlineData(1000, 700, 676, 700, 0)]
    [InlineData(-50, 700, 44, 700, MathF.PI)]
    [InlineData(360, 0, 360, 144, -MathF.PI / 2)]
    [InlineData(360, 2000, 360, 1256, MathF.PI / 2)]
    public void Target_straight_off_a_side_sits_on_that_side(float x, float y, float centreX, float centreY, float angle)
    {
        var mark = EdgePointer.Place(Band, new Vector2(x, y), Inset)!.Value;

        Assert.Equal((centreX, centreY, Round(angle)), (Round(mark.Centre.X), Round(mark.Centre.Y), Round(mark.Angle)));
    }

    [Fact]
    public void Target_off_a_corner_sits_on_the_ray_from_the_middle()
    {
        var target = new Vector2(1720, 2500);

        var mark = EdgePointer.Place(Band, target, Inset)!.Value;

        // The ray from (360, 700) climbs 1800 for every 1360 across, and meets the right side first
        var expectedY = 700 + (676 - 360) * 1800f / 1360;
        Assert.Equal((676f, Round(expectedY)), (Round(mark.Centre.X), Round(mark.Centre.Y)));
    }

    [Fact]
    public void Band_narrower_than_twice_the_inset_puts_the_badge_on_the_middle_line()
    {
        var mark = EdgePointer.Place(new BoardRect(0, 100, 60, 1200), new Vector2(500, 700), Inset)!.Value;

        Assert.Equal(30, mark.Centre.X, 3);
    }

    // Shrunk, the band is the line x = 30 from y 144 to 1256: the badge moves along it with the ray's direction, so it
    // neither covers the middle nor jumps as the target passes level with it
    [Fact]
    public void Band_narrower_than_twice_the_inset_slides_the_badge_along_the_middle_line_toward_the_target()
    {
        var mark = EdgePointer.Place(new BoardRect(0, 100, 60, 1200), new Vector2(500, 0), Inset)!.Value;

        var ray = new Vector2(470, -700);
        Assert.Equal(Round(700 + 556 * ray.Y / ray.Length()), Round(mark.Centre.Y));
    }

    [Fact]
    public void Band_smaller_than_twice_the_inset_both_ways_puts_the_badge_on_its_middle()
    {
        var mark = EdgePointer.Place(new BoardRect(0, 100, 60, 60), new Vector2(500, 0), Inset)!.Value;

        Assert.Equal((30f, 130f), (Round(mark.Centre.X), Round(mark.Centre.Y)));
    }

    private static float Round(float value) => MathF.Round(value, 3);
}
