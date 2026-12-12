using Godot;

namespace MergedCells;

// The light and dark theme files every screen reads, in one place, so all screens switch together
[GlobalClass]
public partial class AppLooks : Resource
{
    [Export] public BoardTheme LightBoard { get; set; }

    [Export] public BoardTheme DarkBoard { get; set; }

    [Export] public PlayerLook LightLook { get; set; }

    [Export] public PlayerLook DarkLook { get; set; }

    // The par route's trail is always the free strip (chunk 28b): null where the worn trail already is
    [Export] public PlayerLook LightRouteLook { get; set; }

    [Export] public PlayerLook DarkRouteLook { get; set; }

    // The worn wall style and background; null in the shipped file: plain
    [Export] public BoardDecor Decor { get; set; }

    [Export] public Theme LightUi { get; set; }

    [Export] public Theme DarkUi { get; set; }

    public BoardTheme Board(bool dark) => dark ? DarkBoard : LightBoard;

    public PlayerLook Look(bool dark) => dark ? DarkLook : LightLook;

    public PlayerLook RouteLook(bool dark) => (dark ? DarkRouteLook : LightRouteLook) ?? Look(dark);

    public Theme Ui(bool dark) => dark ? DarkUi : LightUi;
}
