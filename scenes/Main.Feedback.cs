using Godot;
using MergedCells.Core;

namespace MergedCells;

// The Sound and Vibration settings. Turning one on gives a sample, so the player knows it worked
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

    private static void OnVibrationChosen(bool on)
    {
        SaveGameFile.Current.Vibration = on;
        SaveGameFile.Save();
        GD.Print($"Setting: vibration {(on ? "on" : "off")}");
        Feedback.Vibrate(GameConfigFile.Current.Feedback.Vibration.Stop);
    }
}
