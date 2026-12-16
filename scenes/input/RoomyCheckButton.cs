using Godot;

namespace MergedCells;

// A switch row answering a fingertip-sized touch; see RoomyButton
public partial class RoomyCheckButton : CheckButton
{
    [Export] public NodePath Bounds { get; set; }

    public override bool _HasPoint(Vector2 point) => TapPadding.Hit(this, Bounds, point);
}
