using System.Collections.Generic;
using Godot;

namespace MergedCells;

// The fading strip behind a sliding player, in the look's trail shape (TrailDrawing). Its own node, so the trail never
// redraws the board. Each part fades by the time since the player passed it, so the strip shrinks behind the player
// mid-slide. A kept trail (the par route's) never fades and is always the plain strip.
public partial class TrailView : Node2D
{
    // A still picture's tail, as a share of the fade: the shop's rows show a strip the player has just finished
    private const float StillTailShare = 0.75f;

    private sealed class Strip
    {
        public Vector2 From;
        public double FromTime;
        public Vector2 To;
        public double ToTime;
        public bool Growing = true;
    }

    private readonly List<Strip> strips = [];
    private PlayerLook look;
    private double clock;
    private (Vector2 From, Vector2 To)? still;

    [Export] public bool Keeps { get; set; }

    [Export]
    public PlayerLook Look
    {
        get => look;
        set
        {
            look = value;
            QueueRedraw();
        }
    }

    // Game time, like the slide animation. Processed before Play, which stretches the strip, so a part is stamped
    // with the frame it's drawn in.
    public override void _Ready() => ProcessPriority = -1;

    public void Begin(Vector2 from)
    {
        Release();
        strips.Add(new Strip { From = from, FromTime = clock, To = from, ToTime = clock });
        QueueRedraw();
    }

    public void Stretch(Vector2 to)
    {
        if (GrowingStrip() is { } strip)
        {
            strip.To = to;
            strip.ToTime = clock;
            QueueRedraw();
        }
    }

    public void Release()
    {
        if (GrowingStrip() is { } strip)
        {
            strip.Growing = false;
        }
    }

    public void Clear()
    {
        strips.Clear();
        still = null;
        QueueRedraw();
    }

    // One strip from from to to, drawn as the player reaches to, that never fades: the shop's pictures
    public void ShowStill(Vector2 from, Vector2 to)
    {
        strips.Clear();
        still = (from, to);
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        clock += delta;
        if (look == null || strips.Count == 0 || Keeps)
        {
            return;
        }
        strips.RemoveAll(strip => !strip.Growing && clock - strip.ToTime >= look.TrailFadeSeconds);
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (look == null)
        {
            return;
        }
        if (still is var (from, to))
        {
            TrailDrawing.Draw(this, look, from, look.TrailFadeSeconds * StillTailShare, to, 0, from);
            return;
        }
        var now = clock;
        var half = look.SideFraction * BoardView.CellSize / 2;
        var radius = Mathf.Min(Mathf.Round(look.CornerFraction * BoardView.CellSize), half);
        foreach (var strip in strips)
        {
            DrawStrip(strip, now, half, radius);
        }
    }

    private void DrawStrip(Strip strip, double now, float half, float radius)
    {
        if (Keeps)
        {
            var rect = new Rect2(strip.From, Vector2.Zero).Expand(strip.To).Grow(half);
            DrawColoredPolygon(TrailDrawing.Distinct(TrailDrawing.RoundedRect(rect, radius)), new Color(look.Color, look.TrailAlpha));
            return;
        }
        var fade = look.TrailFadeSeconds;
        var headAge = (float)(now - strip.ToTime);
        var tailAge = (float)(now - strip.FromTime);
        if (headAge >= fade)
        {
            return;
        }
        var tail = strip.From;
        if (tailAge > fade)
        {
            tail = strip.From.Lerp(strip.To, (tailAge - fade) / (tailAge - headAge));
            tailAge = fade;
        }
        TrailDrawing.Draw(this, look, tail, tailAge, strip.To, headAge, strip.From);
    }

    private Strip GrowingStrip() => strips.Count > 0 && strips[^1].Growing ? strips[^1] : null;
}
