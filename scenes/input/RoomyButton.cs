using Godot;
using MergedCells.Core;

namespace MergedCells;

// A button smaller than a fingertip that answers a touch within config's input.tapMinUnits each way, drawn and laid out
// as before. Bounds, when set, keeps the padding inside a bar, so a HUD button never takes a swipe meant for the board;
// unset, the padding stops at the screen's edge
public partial class RoomyButton : Button
{
    [Export] public NodePath Bounds { get; set; }

    public override bool _HasPoint(Vector2 point) => TapPadding.Hit(this, Bounds, point);
}

internal static class TapPadding
{
    // The HUD and menus are never rotated or scaled, so global rectangles subtract to local ones
    public static bool Hit(Control button, NodePath bounds, Vector2 point)
    {
        var limit = bounds is { IsEmpty: false } && button.GetNodeOrNull<Control>(bounds) is { } bar
            ? bar.GetGlobalRect()
            : button.GetViewportRect();
        var origin = button.GlobalPosition;
        var padded = TapArea.Padded(
            new TapBox(0, 0, button.Size.X, button.Size.Y),
            GameConfigFile.Current.Input.TapMinUnits,
            new TapBox(limit.Position.X - origin.X, limit.Position.Y - origin.Y, limit.Size.X, limit.Size.Y));
        return padded.Contains(point.X, point.Y);
    }
}
