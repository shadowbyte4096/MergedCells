using System;
using Godot;

namespace MergedCells;

// Whether the phone's "Remove animations" is on (Android's animator duration scale at 0). False on desktop and whenever it
// can't be told
internal static class DeviceMotion
{
    public static bool RemovesAnimations()
    {
        if (!OS.HasFeature("android"))
        {
            return false;
        }
        try
        {
            var context = Engine.GetSingleton("AndroidRuntime").Call("getApplicationContext").AsGodotObject();
            var resolver = context.Call("getContentResolver").AsGodotObject();
            var settings = JavaClassWrapper.Wrap("android.provider.Settings$Global");
            // The three-argument form: a phone that never changed the setting has no value, which the two-argument one throws on
            var scale = settings.Call("getFloat", resolver, "animator_duration_scale", 1f).AsSingle();
            return scale == 0;
        }
        catch (Exception problem)
        {
            GD.Print($"Motion: can't read the phone's animation setting ({problem.Message})");
            return false;
        }
    }
}
