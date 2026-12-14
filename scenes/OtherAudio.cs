using System;
using Godot;

namespace MergedCells;

// Whether another app is playing music, a podcast or a video. Android 8 and later; false whenever it can't be told
internal static class OtherAudio
{
    // AudioAttributes' usages: unknown, media and game. Alarms, calls and touch sounds aren't something to listen to
    private static readonly int[] ListeningUsages = [0, 1, 14];

    public static bool Playing()
    {
        if (!OS.HasFeature("android"))
        {
            return false;
        }
        try
        {
            var context = Engine.GetSingleton("AndroidRuntime").Call("getApplicationContext").AsGodotObject();
            var manager = context.Call("getSystemService", "audio").AsGodotObject();
            // Not isMusicActive: the game's own output keeps that true
            var players = manager.Call("getActivePlaybackConfigurations").AsGodotObject();
            var listening = 0;
            // Not the list's get: in a release build Godot's own Object.get answers instead, with nothing
            foreach (var player in players.Call("toArray").AsGodotArray())
            {
                var usage = player.AsGodotObject().Call("getAudioAttributes").AsGodotObject().Call("getUsage").AsInt32();
                if (Array.IndexOf(ListeningUsages, usage) >= 0)
                {
                    listening++;
                }
            }
            // Godot's one output is on the list for as long as the game is in front, even when silent
            return listening > 1;
        }
        catch (Exception problem)
        {
            GD.Print($"Music: can't tell what other apps play ({problem.Message})");
            return false;
        }
    }
}
