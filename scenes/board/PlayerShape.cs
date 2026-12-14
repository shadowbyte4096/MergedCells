using Godot;

namespace MergedCells;

// The player's shape from its look, for the board's player and the shop's pictures, so both draw it the same way
public static class PlayerShape
{
    // Godot smooths a circle's edge over a fixed width in its own units, so a circle is drawn larger and scaled back to
    // look as sharp as the other shapes
    private const float CircleScale = 3;

    // cell: a square's side in the item's units. flat: the zoomed-out form, where an outline would vanish, so the shape
    // fills in with its own corner and turn. alpha scales the look's colour, for the hint's ghost
    public static void Draw(CanvasItem item, PlayerLook look, Vector2 centre, float cell, bool flat, float alpha = 1) =>
        Draw(item, look, centre, cell, flat, alpha, new StyleBoxFlat());

    // box: one a caller drawing every frame keeps, so nothing is allocated per frame. Every property the shape uses is set
    // here, so the same box can switch between the outline and the flat form
    public static void Draw(CanvasItem item, PlayerLook look, Vector2 centre, float cell, bool flat, float alpha, StyleBoxFlat box)
    {
        var side = look.SideFraction * cell;
        var color = new Color(look.Color, look.Color.A * alpha);
        // A box with corners of half its side overlaps itself where they meet: dark ticks on a faint ghost
        if (look.CornerFraction * 2 >= look.SideFraction)
        {
            DrawCircle(item, centre, side, look.Filled || flat ? 0 : Mathf.Round(look.StrokeFraction * cell), color);
            return;
        }
        box.AntiAliasing = true;
        box.SetCornerRadiusAll(Mathf.RoundToInt(look.CornerFraction * cell));
        if (look.Filled || flat)
        {
            box.DrawCenter = true;
            box.BgColor = color;
            box.SetBorderWidthAll(0);
        }
        else
        {
            box.DrawCenter = false;
            box.BorderColor = color;
            box.SetBorderWidthAll(Mathf.RoundToInt(look.StrokeFraction * cell));
        }
        var turned = look.TurnDegrees != 0;
        if (turned)
        {
            item.DrawSetTransform(centre, Mathf.DegToRad(look.TurnDegrees));
        }
        var origin = turned ? Vector2.Zero : centre;
        item.DrawStyleBox(box, new Rect2(origin.X - side / 2, origin.Y - side / 2, side, side));
        if (turned)
        {
            item.DrawSetTransform(Vector2.Zero);
        }
    }

    // stroke: 0 fills it
    private static void DrawCircle(CanvasItem item, Vector2 centre, float side, float stroke, Color color)
    {
        item.DrawSetTransform(centre, 0, Vector2.One / CircleScale);
        if (stroke > 0)
        {
            item.DrawCircle(
                Vector2.Zero, (side - stroke) / 2 * CircleScale, color, filled: false, width: stroke * CircleScale, antialiased: true);
        }
        else
        {
            item.DrawCircle(Vector2.Zero, side / 2 * CircleScale, color, antialiased: true);
        }
        item.DrawSetTransform(Vector2.Zero);
    }
}
