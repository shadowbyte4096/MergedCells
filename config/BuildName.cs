using Godot;

namespace MergedCells;

// The build's name on play records: the version in project.godot, which the CI makes "playtest-<run>", or "dev" for the editor
// and debug exports
public static class BuildName
{
    public static string Current
    {
        get
        {
            var version = ProjectSettings.GetSetting("application/config/version").AsString();
            return OS.IsDebugBuild() || string.IsNullOrEmpty(version) ? "dev" : version;
        }
    }
}
