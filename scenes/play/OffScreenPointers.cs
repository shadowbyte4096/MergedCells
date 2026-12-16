using Godot;
using MergedCells.Core;

namespace MergedCells;

// Badges at the band's edge for the player and the end when either is off screen, faded in and out. Sizes come from the
// UI theme's OffScreenPointer constants, colours from the worn board theme and player look
public partial class OffScreenPointers : Control
{
    private PointerBadge endBadge;
    private PointerBadge playerBadge;
    private PointerFade endFade;
    private PointerFade playerFade;
    private float inset;

    public BoardTheme Board
    {
        set
        {
            endBadge.Board = value;
            playerBadge.Board = value;
        }
    }

    public PlayerLook Look
    {
        set
        {
            endBadge.Look = value;
            playerBadge.Look = value;
            playerBadge.QueueRedraw();
        }
    }

    public override void _Ready()
    {
        var seconds = GameConfigFile.Current.Camera.PointerFadeSeconds;
        endFade = new PointerFade(seconds);
        playerFade = new PointerFade(seconds);
        // The player's badge last, so it's on top where the two meet
        endBadge = new PointerBadge { IsEnd = true, Visible = false };
        playerBadge = new PointerBadge { Visible = false };
        AddChild(endBadge);
        AddChild(playerBadge);
        ApplySizes();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationThemeChanged && endBadge is not null)
        {
            ApplySizes();
        }
    }

    // A new map: both gone at once, with no fade
    public void HideAtOnce()
    {
        endFade.HideAtOnce();
        playerFade.HideAtOnce();
        endBadge.Visible = false;
        playerBadge.Visible = false;
    }

    // In this control's units, which are the viewport's. shown false fades both out
    public void Follow(Rect2 band, Vector2 player, Vector2 end, bool shown, double delta)
    {
        var area = new BoardRect(band.Position.X, band.Position.Y, band.Size.X, band.Size.Y);
        Place(endBadge, endFade, area, end, shown, delta);
        Place(playerBadge, playerFade, area, player, shown, delta);
    }

    private void Place(PointerBadge badge, PointerFade fade, BoardRect band, Vector2 target, bool shown, double delta)
    {
        var mark = EdgePointer.Place(band, new System.Numerics.Vector2(target.X, target.Y), inset);
        // A badge fading out stays where it was last placed
        if (mark is { } placed)
        {
            badge.Position = new Vector2(placed.Centre.X, placed.Centre.Y);
            badge.Angle = placed.Angle;
        }
        var wanted = shown && mark is not null;
        if (Motion.Reduced ? fade.Snap(wanted) : fade.Step(wanted, delta))
        {
            badge.Modulate = new Color(1, 1, 1, fade.Alpha);
        }
        badge.Visible = fade.Alpha > 0;
    }

    private void ApplySizes()
    {
        var radius = GetThemeConstant("radius", "OffScreenPointer");
        var tip = GetThemeConstant("tip", "OffScreenPointer");
        // The margin runs to the tip's point, which is the badge's furthest reach when it points straight at an edge
        inset = GetThemeConstant("margin", "OffScreenPointer") + radius + tip;
        foreach (var badge in new[] { endBadge, playerBadge })
        {
            badge.Radius = radius;
            badge.Outline = GetThemeConstant("outline", "OffScreenPointer");
            badge.Tip = tip;
            badge.TipHalfAngle = Mathf.DegToRad(GetThemeConstant("tip_degrees", "OffScreenPointer")) / 2;
            badge.Shape = radius * GetThemeConstant("shape_percent", "OffScreenPointer") / 100f;
            badge.QueueRedraw();
        }
    }
}
