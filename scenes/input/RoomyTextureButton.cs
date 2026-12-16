using Godot;

namespace MergedCells;

// A picture button answering a fingertip-sized touch; see RoomyButton
public partial class RoomyTextureButton : TextureButton
{
    [Export] public NodePath Bounds { get; set; }

    public override bool _HasPoint(Vector2 point) => TapPadding.Hit(this, Bounds, point);
}
