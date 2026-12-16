using Godot;
using MergedCells.Core;

namespace MergedCells;

// Whether animations are skipped. Every animation asks when it would start, so one already running finishes as it began.
// Main refreshes it at start-up, when the game comes back to the front and when the player flips the switch
internal static class Motion
{
    public static bool Reduced { get; private set; }

    public static void Refresh()
    {
        var saved = SaveGameFile.Current.ReducedMotion;
        // Asked only while the player hasn't chosen: it's a call into Android
        var reduced = MotionChoice.Reduced(saved, saved is null && DeviceMotion.RemovesAnimations());
        if (reduced != Reduced)
        {
            Reduced = reduced;
            GD.Print($"Motion: reduced {(reduced ? "on" : "off")} ({(saved is null ? "phone" : "saved")})");
        }
    }
}
