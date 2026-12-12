using Godot;
using MergedCells.Core;

namespace MergedCells;

// One straight part of a trail, in any shape, for TrailView and the shop's still pictures. Each point fades by its age
// (the time since the player passed it), from the look's TrailAlpha at the player to nothing at TrailFadeSeconds. Dots
// and the wave are placed from the strip's start, so they stay put on the board while the tail fades.
public static class TrailDrawing
{
    private const int ArcSegments = 6;

    // Drawing details matched to the mockup: dots every half square, shrinking to 40% at the tail; the wave's height
    private const float DotSpacing = 0.5f;
    private const float TailDotScale = 0.4f;
    private const float WaveAmplitude = 0.12f;
    private const float WaveStep = 2f;

    public static void Draw(CanvasItem canvas, PlayerLook look, Vector2 tail, float tailAge, Vector2 head, float headAge, Vector2 start)
    {
        var half = look.SideFraction * BoardView.CellSize / 2;
        switch (look.TrailShape)
        {
            case TrailShape.Line:
                Band(canvas, look, tail, tailAge, head, headAge, Vector2.Zero, look.TrailWidth * BoardView.CellSize / 2);
                break;
            case TrailShape.Rails:
                var width = look.TrailWidth * BoardView.CellSize / 2;
                var across = Across(tail, head, start) * (half - width);
                Band(canvas, look, tail, tailAge, head, headAge, across, width);
                Band(canvas, look, tail, tailAge, head, headAge, -across, width);
                break;
            case TrailShape.Dots:
                Dots(canvas, look, tail, tailAge, head, headAge, start);
                break;
            case TrailShape.Comet:
                Comet(canvas, look, tail, tailAge, head, headAge, start, half);
                break;
            case TrailShape.Wave:
                Wave(canvas, look, tail, tailAge, head, headAge, start);
                break;
            default:
                Strip(canvas, look, tail, tailAge, head, headAge, half);
                break;
        }
    }

    public static Vector2[] RoundedRect(Rect2 rect, float radius)
    {
        var segments = radius > 0 ? ArcSegments : 0;
        (Vector2 Centre, float Start)[] corners =
        [
            (rect.Position + new Vector2(radius, radius), Mathf.Pi),
            (new Vector2(rect.End.X - radius, rect.Position.Y + radius), Mathf.Pi * 1.5f),
            (rect.End - new Vector2(radius, radius), 0),
            (new Vector2(rect.Position.X + radius, rect.End.Y - radius), Mathf.Pi * 0.5f),
        ];
        var points = new Vector2[corners.Length * (segments + 1)];
        var index = 0;
        foreach (var (centre, start) in corners)
        {
            for (var step = 0; step <= segments; step++)
            {
                var angle = segments == 0 ? start : start + Mathf.Pi / 2 * step / segments;
                points[index++] = centre + radius * Vector2.FromAngle(angle);
            }
        }
        return points;
    }

    // Today's trail: as wide as the look, with its corner. The player moves at a constant speed along a strip, so a
    // part's age, and with it its alpha, is linear along it
    private static void Strip(CanvasItem canvas, PlayerLook look, Vector2 tail, float tailAge, Vector2 head, float headAge, float half)
    {
        var radius = Mathf.Min(Mathf.Round(look.CornerFraction * BoardView.CellSize), half);
        var axis = head - tail;
        var length = axis.Length();
        // A look whose corner is half its side (Ring) makes the arcs meet: drop the repeated points, which triangulation refuses
        var points = Distinct(RoundedRect(new Rect2(tail, Vector2.Zero).Expand(head).Grow(half), radius));
        var colors = new Color[points.Length];
        for (var i = 0; i < points.Length; i++)
        {
            // Past either end of the strip, a part is as old as that end
            var along = length > 0 ? Mathf.Clamp((points[i] - tail).Dot(axis) / (length * length), 0, 1) : 1;
            colors[i] = Faded(look, Mathf.Lerp(tailAge, headAge, along));
        }
        canvas.DrawPolygon(points, colors);
    }

    // A rounded band of half-thickness radius along the strip, shifted sideways by offset
    private static void Band(CanvasItem canvas, PlayerLook look, Vector2 tail, float tailAge, Vector2 head, float headAge, Vector2 offset, float radius)
    {
        var axis = head - tail;
        var length = axis.Length();
        // A radius of half the band's thickness makes each pair of arcs meet at a point, which triangulation refuses twice
        var points = Distinct(RoundedRect(new Rect2(tail + offset, Vector2.Zero).Expand(head + offset).Grow(radius), radius));
        var colors = new Color[points.Length];
        for (var i = 0; i < points.Length; i++)
        {
            var along = length > 0 ? Mathf.Clamp((points[i] - offset - tail).Dot(axis) / (length * length), 0, 1) : 1;
            colors[i] = Faded(look, Mathf.Lerp(tailAge, headAge, along));
        }
        canvas.DrawPolygon(points, colors);
    }

    private static void Dots(CanvasItem canvas, PlayerLook look, Vector2 tail, float tailAge, Vector2 head, float headAge, Vector2 start)
    {
        var run = head - start;
        var runLength = run.Length();
        if (runLength <= 0)
        {
            return;
        }
        var direction = run / runLength;
        var spacing = DotSpacing * BoardView.CellSize;
        var from = (tail - start).Dot(direction);
        var to = runLength;
        var largest = look.TrailWidth * BoardView.CellSize / 2;
        for (var distance = Mathf.Ceil(from / spacing) * spacing; distance < to; distance += spacing)
        {
            var along = to > from ? (distance - from) / (to - from) : 1;
            var age = Mathf.Lerp(tailAge, headAge, along);
            var life = 1 - age / look.TrailFadeSeconds;
            canvas.DrawCircle(start + direction * distance, largest * Mathf.Lerp(TailDotScale, 1, life), Faded(look, age), antialiased: true);
        }
    }

    // A point at the tail widening to the look's side at the player
    private static void Comet(CanvasItem canvas, PlayerLook look, Vector2 tail, float tailAge, Vector2 head, float headAge, Vector2 start, float half)
    {
        if ((head - tail).LengthSquared() <= 0)
        {
            return;
        }
        var across = Across(tail, head, start) * half;
        canvas.DrawPolygon([tail, head + across, head - across], [Faded(look, tailAge), Faded(look, headAge), Faded(look, headAge)]);
    }

    private static void Wave(CanvasItem canvas, PlayerLook look, Vector2 tail, float tailAge, Vector2 head, float headAge, Vector2 start)
    {
        var run = head - start;
        var runLength = run.Length();
        var from = runLength > 0 ? (tail - start).Dot(run / runLength) : 0;
        if (runLength - from <= 0)
        {
            return;
        }
        var direction = run / runLength;
        var across = Across(tail, head, start);
        var amplitude = WaveAmplitude * BoardView.CellSize;
        var count = Mathf.Max(2, Mathf.CeilToInt((runLength - from) / WaveStep) + 1);
        var points = new Vector2[count];
        var colors = new Color[count];
        for (var i = 0; i < count; i++)
        {
            var distance = Mathf.Lerp(from, runLength, (float)i / (count - 1));
            points[i] = start + direction * distance + across * amplitude * Mathf.Sin(Mathf.Tau * distance / BoardView.CellSize);
            colors[i] = Faded(look, Mathf.Lerp(tailAge, headAge, (float)i / (count - 1)));
        }
        canvas.DrawPolylineColors(points, colors, look.TrailWidth * BoardView.CellSize, antialiased: true);
    }

    // The unit vector across the strip; a strip with no length yet lies along its run from the start, or across
    private static Vector2 Across(Vector2 tail, Vector2 head, Vector2 start)
    {
        var axis = head - tail;
        if (axis.LengthSquared() <= 0)
        {
            axis = head - start;
        }
        return axis.LengthSquared() > 0 ? axis.Normalized().Orthogonal() : Vector2.Down;
    }

    public static Vector2[] Distinct(Vector2[] points)
    {
        var kept = new System.Collections.Generic.List<Vector2>(points.Length);
        foreach (var point in points)
        {
            if (kept.Count == 0 || !point.IsEqualApprox(kept[^1]))
            {
                kept.Add(point);
            }
        }
        while (kept.Count > 1 && kept[^1].IsEqualApprox(kept[0]))
        {
            kept.RemoveAt(kept.Count - 1);
        }
        return kept.ToArray();
    }

    private static Color Faded(PlayerLook look, float age) => new(look.Color, look.TrailAlpha * (1 - age / look.TrailFadeSeconds));
}
