using Godot;
using MergedCells.Core;

namespace MergedCells;

// The Sound, Music, Vibration and Reduce motion settings. Turning sound, music or vibration on gives a sample, so the
// player knows it worked
public partial class Main
{
    private static void OnSoundChosen(bool on)
    {
        SaveGameFile.Current.Sound = on;
        SaveGameFile.Save();
        GD.Print($"Setting: sound {(on ? "on" : "off")}");
        if (on)
        {
            Feedback.Play(Sounds.Stop(Sounds.Notes / 2));
        }
        else
        {
            Feedback.Silence();
        }
    }

    private void OnMusicChosen(bool on)
    {
        SaveGameFile.Current.Music = on;
        SaveGameFile.Save();
        GD.Print($"Setting: music {(on ? "on" : "off")}");
        music.Choose(on);
    }

    private static void OnVibrationChosen(bool on)
    {
        SaveGameFile.Current.Vibration = on;
        SaveGameFile.Save();
        GD.Print($"Setting: vibration {(on ? "on" : "off")}");
        Feedback.Vibrate(GameConfigFile.Current.Feedback.Vibration.Stop);
    }

    // Once chosen, the player's answer wins over the phone's "Remove animations" for good
    private static void OnReducedMotionChosen(bool on)
    {
        SaveGameFile.Current.ReducedMotion = on;
        SaveGameFile.Save();
        GD.Print($"Setting: reduced motion {(on ? "on" : "off")}");
        Motion.Refresh();
    }
}
