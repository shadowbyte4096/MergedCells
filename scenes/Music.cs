using System;
using System.Linq;
using Godot;
using MergedCells.Core;

namespace MergedCells;

// The one place the game plays music. Main adds it once, so a phrase carries on across screens
public partial class Music : Node
{
    private const string Bus = "Music";

    private MusicConfig config;
    private MusicSchedule schedule;
    private AudioStream[] phrases;
    private AudioStreamPlayer player;
    private Tween fade;
    private bool begun;

    public override void _Ready()
    {
        config = GameConfigFile.Current.Music;
        AudioServer.SetBusVolumeDb(AudioServer.GetBusIndex(Bus), Mathf.LinearToDb(config.VolumePercent / 100f));
        // All loaded now, so none holds up a frame later
        phrases = [.. MusicPhrases.All.Select(name => GD.Load<AudioStream>($"res://audio/music/{name}.wav"))];
        schedule = new MusicSchedule(config, phrases.Length, (ulong)DateTime.UtcNow.Ticks);
        player = new AudioStreamPlayer { Bus = Bus };
        // Only when a phrase plays to its end, not on Stop
        player.Finished += schedule.Rest;
        AddChild(player);
    }

    public override void _Process(double delta)
    {
        if (!begun || !SaveGameFile.Current.Music || !schedule.Advance(delta))
        {
            return;
        }
        if (OtherAudio.Playing())
        {
            GD.Print("Music: another app is playing, so a phrase is skipped");
            schedule.Rest();
            return;
        }
        PlayNext();
    }

    // Leaving the app on Android, ads and Google Play's own screens included. The player comes back to a silence
    public override void _Notification(int what)
    {
        if (what == NotificationApplicationPaused && schedule is not null)
        {
            Cut();
        }
    }

    // The intro is over
    public void Begin() => begun = true;

    // The Music setting. Turning it on plays a phrase at once, whatever else is playing: the player just asked for it
    public void Choose(bool on)
    {
        if (on)
        {
            Cut();
            PlayNext();
        }
        else if (player.Playing && fade is null)
        {
            fade = CreateTween();
            fade.TweenProperty(player, "volume_linear", 0f, config.FadeOutSeconds);
            fade.TweenCallback(Callable.From(Cut));
        }
    }

    private void PlayNext()
    {
        var next = schedule.Next();
        if (phrases[next] is not { } phrase)
        {
            GD.PushError($"The music's {MusicPhrases.All[next]} can't be played.");
            schedule.Rest();
            return;
        }
        player.Stream = phrase;
        player.Play();
        GD.Print($"Music: {MusicPhrases.All[next]}");
    }

    private void Cut()
    {
        fade?.Kill();
        fade = null;
        player.Stop();
        player.VolumeLinear = 1;
        schedule.Rest();
    }
}
