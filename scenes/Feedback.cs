using System.Collections.Generic;
using Godot;
using MergedCells.Core;

namespace MergedCells;

// The one place the game makes a sound or vibrates, checking the player's two settings. Main adds it before the first
// screen. Celebrations (stars, coins, a chapter) have a voice of their own, so one cut short fades without the rest
public partial class Feedback : Node
{
    private const string Bus = "Sounds";
    private const int Voices = 8;

    private static Feedback current;

    private readonly Dictionary<string, AudioStream> sounds = [];
    private AudioStreamPlayer ordinary;
    private AudioStreamPlayer celebration;
    private Tween fade;

    public override void _Ready()
    {
        // All loaded now, so the first of each isn't late
        foreach (var name in Sounds.All)
        {
            sounds[name] = GD.Load<AudioStream>($"res://audio/{name}.wav");
        }
        AudioServer.SetBusVolumeDb(AudioServer.GetBusIndex(Bus), Mathf.LinearToDb(GameConfigFile.Current.Feedback.VolumePercent / 100f));
        ordinary = NewPlayer();
        celebration = NewPlayer();
        current = this;
    }

    public override void _ExitTree()
    {
        if (current == this)
        {
            current = null;
        }
    }

    public static void Play(string sound) => current?.Start(current.ordinary, sound);

    public static void Celebrate(string sound) => current?.StartCelebration(sound);

    // Cut short: what's ringing fades, and nothing that comes after is affected
    public static void EndCelebration() => current?.FadeCelebration();

    public static void Silence()
    {
        current?.ordinary.Stop();
        current?.celebration.Stop();
    }

    public static void Vibrate(VibrationPulse pulse)
    {
        if (SaveGameFile.Current.Vibration && pulse.Milliseconds > 0 && OS.HasFeature("mobile"))
        {
            Input.VibrateHandheld(pulse.Milliseconds, pulse.Percent / 100f);
        }
    }

    private AudioStreamPlayer NewPlayer()
    {
        var player = new AudioStreamPlayer { Bus = Bus, Stream = new AudioStreamPolyphonic { Polyphony = Voices } };
        AddChild(player);
        return player;
    }

    private void Start(AudioStreamPlayer player, string sound)
    {
        if (!SaveGameFile.Current.Sound)
        {
            return;
        }
        // A polyphonic player has to be playing before it takes a sound
        if (!player.Playing)
        {
            player.Play();
        }
        if (player.GetStreamPlayback() is AudioStreamPlaybackPolyphonic playback)
        {
            playback.PlayStream(sounds[sound]);
        }
    }

    private void StartCelebration(string sound)
    {
        if (fade is not null)
        {
            StopFaded();
        }
        Start(celebration, sound);
    }

    private void FadeCelebration()
    {
        if (!celebration.Playing || fade is not null)
        {
            return;
        }
        fade = CreateTween();
        fade.TweenProperty(celebration, "volume_linear", 0f, GameConfigFile.Current.Feedback.FadeOutSeconds);
        fade.TweenCallback(Callable.From(StopFaded));
    }

    private void StopFaded()
    {
        fade.Kill();
        fade = null;
        celebration.Stop();
        celebration.VolumeLinear = 1;
    }
}
