using Godot;

namespace MergedCells;

// The player's shape from its look, for the board's player and the shop's pictures, so both draw it the same way
public static class PlayerShape
{
    // Godot smooths a circle's edge over a fixed width in its own units, so a circle is drawn larger and scaled back to
    // look as sharp as the other shapes
    private const float CircleScale = 3;

    // A ghost's dashes: each corner's arms and the dash between them as a share of the side, and a circle's dashes. Thinner
    // than the shape's own stroke, so the dashes stay longer than they are wide
    private const float DashShare = 0.24f;
    private const float DashWidthShare = 0.6f;
    private const int CircleDashes = 8;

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

    // The shape as a mark for where the player would be or was, never where it is: a dashed outline in the look's full
    // colour, which stays readable on every floor. flat: too small for dashes, so the filled form at faint
    public static void DrawGhost(CanvasItem item, PlayerLook look, Vector2 centre, float cell, bool flat, float faint, float alpha, StyleBoxFlat box)
    {
        if (flat)
        {
            Draw(item, look, centre, cell, flat, faint * alpha, box);
            return;
        }
        var color = new Color(look.Color, look.Color.A * alpha);
        var width = look.StrokeFraction * cell * DashWidthShare;
        var side = look.SideFraction * cell - width;
        if (look.CornerFraction * 2 >= look.SideFraction)
        {
            const float Step = Mathf.Tau / CircleDashes;
            for (var i = 0; i < CircleDashes; i++)
            {
                item.DrawArc(centre, side / 2, i * Step, (i + 0.6f) * Step, 8, color, width, antialiased: true);
            }
            return;
        }
        var turn = Mathf.DegToRad(look.TurnDegrees);
        var dash = side * DashShare;
        for (var i = 0; i < 4; i++)
        {
            var along = Vector2.Right.Rotated(turn + i * Mathf.Pi / 2);
            var down = along.Orthogonal() * -1;
            var corner = centre + (along + down) * side / 2;
            item.DrawPolyline([corner - along * dash, corner, corner - down * dash], color, width, antialiased: true);
            var middle = centre + along * side / 2;
            item.DrawLine(middle - down * dash / 2, middle + down * dash / 2, color, width, antialiased: true);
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
