using System;
using Godot;
using MergedCells.Core;

namespace MergedCells;

// The settings card over a wash, in the results card's style, with a second page, "Privacy and data", swapped in place.
// Main wires every screen's sheet (IScreen.Settings): it supplies the values the sheet opens on and hears each choice. A
// choice applies at once and leaves the sheet open; Done or a tap on the wash closes it, and Back or Esc goes back a page.
public partial class SettingsSheet : Control
{
    private const string ArmedDelete = "Tap again to delete";
    private const string CopyIdText = "Copy player ID";

    private Control mainPage;
    private Control privacyPage;
    private Control card;
    private ScrollContainer privacyScroll;
    private Control privacyBody;
    private float topInset;
    private Button system;
    private Button light;
    private Button dark;
    private CheckButton gapsSwitch;
    private CheckButton soundSwitch;
    private CheckButton musicSwitch;
    private CheckButton vibrationSwitch;
    private CheckButton reducedMotionSwitch;
    private CheckButton playDataSwitch;
    private Label playDataNote;
    private string playDataText;
    private CheckButton leaderboardsSwitch;
    private Label leaderboardsNote;
    private CheckButton librarySwitch;
    private Label libraryNote;
    private Button terms;
    private Label offline;
    private string offlineText;
    private Button checkRegion;
    // The kind whose switch was tapped off once: the second tap does it, as it deletes what was sent
    private ConsentKind? armedOff;
    private Label cantChange;
    private string cantChangeText;
    private Button delete;
    private string deleteText;
    private Label deleteResult;
    private Label playerId;
    private Button copyId;
    private Button saveMapRow;
    private string saveMapText;
    private Guid? player;
    private Appearance current;
    private readonly SecondTap deleteTap = new(GameConfigFile.Current.Privacy.AskGuardSeconds);
    private readonly SecondTap offTap = new(GameConfigFile.Current.Privacy.AskGuardSeconds);

    public event Action<Appearance> AppearanceChosen;

    public event Action<bool> BackgroundInGapsChosen;

    public event Action<bool> SoundChosen;

    public event Action<bool> MusicChosen;

    public event Action<bool> VibrationChosen;

    public event Action<bool> ReducedMotionChosen;

    public event Action<ConsentWording, bool> ConsentChosen;

    public event Action CheckRegionPressed;

    // After the second press: the first only asks
    public event Action DeleteConfirmed;

    public event Action Closed;

    // Set by Main when the screen opens
    public Func<SheetValues> Current { get; set; }

    // Set by Play for each map: null hides the row
    public Func<string> SaveMap { get; set; }

    public bool IsOpen => Visible;

    public override void _Ready()
    {
        mainPage = GetNode<Control>("Sheet/Column");
        privacyPage = GetNode<Control>("Sheet/Privacy");
        card = GetNode<Control>("Sheet");
        privacyScroll = GetNode<ScrollContainer>("Sheet/Privacy/Scroll");
        privacyBody = GetNode<Control>("Sheet/Privacy/Scroll/Body");
        system = GetNode<Button>("Sheet/Column/Switch/System");
        light = GetNode<Button>("Sheet/Column/Switch/Light");
        dark = GetNode<Button>("Sheet/Column/Switch/Dark");
        gapsSwitch = GetNode<CheckButton>("Sheet/Column/GapsSwitch");
        soundSwitch = GetNode<CheckButton>("Sheet/Column/SoundSwitch");
        musicSwitch = GetNode<CheckButton>("Sheet/Column/MusicSwitch");
        vibrationSwitch = GetNode<CheckButton>("Sheet/Column/VibrationSwitch");
        vibrationSwitch.Visible = OS.HasFeature("mobile");
        reducedMotionSwitch = GetNode<CheckButton>("Sheet/Column/ReducedMotionSwitch");
        playDataSwitch = GetNode<CheckButton>("Sheet/Privacy/Scroll/Body/PlayDataSwitch");
        playDataNote = GetNode<Label>("Sheet/Privacy/Scroll/Body/PlayDataNote");
        leaderboardsSwitch = GetNode<CheckButton>("Sheet/Privacy/Scroll/Body/LeaderboardsSwitch");
        leaderboardsNote = GetNode<Label>("Sheet/Privacy/Scroll/Body/LeaderboardsNote");
        librarySwitch = GetNode<CheckButton>("Sheet/Privacy/Scroll/Body/LibrarySwitch");
        libraryNote = GetNode<Label>("Sheet/Privacy/Scroll/Body/LibraryNote");
        terms = GetNode<Button>("Sheet/Privacy/Scroll/Body/Links/Terms");
        offline = GetNode<Label>("Sheet/Privacy/Scroll/Body/Offline");
        offlineText = offline.Text;
        checkRegion = GetNode<Button>("Sheet/Privacy/Scroll/Body/CheckRegion");
        checkRegion.Pressed += () => CheckRegionPressed?.Invoke();
        cantChange = GetNode<Label>("Sheet/Privacy/Scroll/Body/CantChange");
        cantChangeText = cantChange.Text;
        delete = GetNode<Button>("Sheet/Privacy/Scroll/Body/Delete");
        deleteText = delete.Text;
        deleteResult = GetNode<Label>("Sheet/Privacy/Scroll/Body/DeleteResult");
        playerId = GetNode<Label>("Sheet/Privacy/Scroll/Body/PlayerId");
        copyId = GetNode<Button>("Sheet/Privacy/Scroll/Body/CopyId");
        saveMapRow = GetNode<Button>("Sheet/Column/SaveMapRow");
        saveMapText = saveMapRow.Text;
        saveMapRow.Pressed += () => saveMapRow.Text = SaveMap?.Invoke() ?? saveMapText;

        // The texts that go with each kind's answer live with its wording version in Core
        playDataSwitch.Text = ConsentWordings.PlayData.SwitchLabel;
        leaderboardsSwitch.Text = ConsentWordings.Leaderboards.SwitchLabel;
        leaderboardsNote.Text = ConsentWordings.Leaderboards.SwitchNote;
        librarySwitch.Text = ConsentWordings.Library.SwitchLabel;
        libraryNote.Text = ConsentWordings.Library.SwitchNote;

        system.Pressed += () => Choose(Appearance.System);
        light.Pressed += () => Choose(Appearance.Light);
        dark.Pressed += () => Choose(Appearance.Dark);
        gapsSwitch.Toggled += on => BackgroundInGapsChosen?.Invoke(on);
        soundSwitch.Toggled += on => SoundChosen?.Invoke(on);
        musicSwitch.Toggled += on => MusicChosen?.Invoke(on);
        vibrationSwitch.Toggled += on => VibrationChosen?.Invoke(on);
        reducedMotionSwitch.Toggled += on => ReducedMotionChosen?.Invoke(on);
        GetNode<Button>("Sheet/Column/PrivacyRow").Pressed += () => ShowPage(privacy: true);
        GetNode<Button>("Sheet/Privacy/Header/Back").Pressed += () => ShowPage(privacy: false);
        GetNode<Button>("Sheet/Column/DiscordRow").Pressed += () => OS.ShellOpen(Community.DiscordUrl);
        playDataSwitch.Toggled += on => Choose(ConsentWordings.PlayData, on);
        leaderboardsSwitch.Toggled += on => Choose(ConsentWordings.Leaderboards, on);
        librarySwitch.Toggled += on => Choose(ConsentWordings.Library, on);
        delete.Pressed += OnDeletePressed;
        copyId.Pressed += OnCopyIdPressed;
        terms.Pressed += () =>
        {
            Disarm();
            OS.ShellOpen(ConsentWordings.TermsUrl);
        };
        GetNode<Button>("Sheet/Privacy/Scroll/Body/Links/Policy").Pressed += () =>
        {
            Disarm();
            OS.ShellOpen(ConsentWordings.PolicyUrl);
        };
        GetNode<Button>("Sheet/Column/Done").Pressed += Close;
        GetNode<Button>("Sheet/Privacy/Done").Pressed += Close;
        GetNode<Control>("Wash").GuiInput += OnWashInput;
    }

    // Always on the main page
    public void Open()
    {
        saveMapRow.Visible = SaveMap is not null;
        saveMapRow.Text = saveMapText;
        ShowPage(privacy: false);
        Refresh();
        Show();
    }

    // Reads the values again, as after a choice or a deletion
    public void Refresh()
    {
        var values = Current();
        current = values.Appearance;
        // Without the signal, so opening never counts as a choice
        system.SetPressedNoSignal(values.Appearance == Appearance.System);
        light.SetPressedNoSignal(values.Appearance == Appearance.Light);
        dark.SetPressedNoSignal(values.Appearance == Appearance.Dark);
        soundSwitch.SetPressedNoSignal(values.Sound);
        musicSwitch.SetPressedNoSignal(values.Music);
        vibrationSwitch.SetPressedNoSignal(values.Vibration);
        reducedMotionSwitch.SetPressedNoSignal(values.ReducedMotion);
        gapsSwitch.SetPressedNoSignal(values.BackgroundInGaps);
        // It changes nothing while the background is plain
        gapsSwitch.Disabled = !values.HasBackground;
        ShowKind(playDataSwitch, playDataNote, values.Online && ConsentWordings.PlayData.Offered);
        ShowKind(leaderboardsSwitch, leaderboardsNote, values.Online && ConsentWordings.Leaderboards.Offered);
        ShowKind(librarySwitch, libraryNote, values.Online && ConsentWordings.Library.Offered);
        // Turning the library on accepts its terms, so they sit on the page too
        terms.Visible = values.Online && ConsentWordings.Library.Offered;
        offline.Text = offlineText;
        offline.Visible = !values.Online;
        checkRegion.Visible = !values.Online;
        checkRegion.Disabled = !values.CanChange;
        playDataSwitch.SetPressedNoSignal(values.PlayData);
        leaderboardsSwitch.SetPressedNoSignal(values.Leaderboards);
        librarySwitch.SetPressedNoSignal(values.Library);
        playDataSwitch.Disabled = !values.CanChange;
        leaderboardsSwitch.Disabled = !values.CanChange;
        librarySwitch.Disabled = !values.CanChange;
        var waiting = values.Waiting switch
        {
            0 => "",
            1 => " 1 map is waiting to be sent.",
            _ => $" {values.Waiting} maps are waiting to be sent.",
        };
        playDataText = ConsentWordings.PlayData.SwitchNote + waiting;
        // A save that can't be written at all, or the last write that failed: an answer or deletion then isn't kept
        cantChange.Text = values.CanChange ? values.SaveProblem : cantChangeText;
        cantChange.Visible = !values.CanChange || values.SaveProblem != null;
        delete.Visible = values.HasData;
        delete.Disabled = !values.CanChange;
        // Without accounts the ID is the only way to name a player's data in an email; "Delete my data" drops it
        player = values.Player;
        playerId.Text = player is { } id ? $"Your player ID: {id:D}" : "";
        playerId.Visible = player is not null;
        copyId.Visible = player is not null;
        copyId.Text = CopyIdText;
        Disarm();
    }

    public void ShowStillOffline() => offline.Text = "Online features still aren't available in your region.";

    public void ShowDeleteResult(string sentence)
    {
        deleteResult.Text = sentence;
        deleteResult.Show();
    }

    // The server's answer after the line was shown; nothing once the line has gone (the page left or the sheet closed)
    public void UpdateDeleteResult(string sentence)
    {
        if (deleteResult.Visible)
        {
            deleteResult.Text = sentence;
        }
    }

    // Back and Esc: the privacy page goes back to the main page, the main page closes. False when the sheet isn't open
    public bool Back()
    {
        if (!Visible)
        {
            return false;
        }
        if (privacyPage.Visible)
        {
            ShowPage(privacy: false);
        }
        else
        {
            Close();
        }
        return true;
    }

    // From either page
    public void Close()
    {
        if (!Visible)
        {
            return;
        }
        Disarm();
        Hide();
        Closed?.Invoke();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (Visible && @event.IsActionPressed("ui_cancel"))
        {
            GetViewport().SetInputAsHandled();
            Back();
        }
    }

    private void ShowPage(bool privacy)
    {
        Disarm();
        deleteResult.Hide();
        copyId.Text = CopyIdText;
        mainPage.Visible = !privacy;
        privacyPage.Visible = privacy;
        if (privacy)
        {
            topInset = SafeArea.Insets(this).Top;
            privacyScroll.ScrollVertical = 0;
        }
    }

    // With three kinds of data the page can be taller than the screen, so its middle scrolls and the card stops a gap below
    // the top of the safe area. Worked out every frame the page shows, because the notes rewrap and the result lines come
    // and go
    public override void _Process(double delta)
    {
        if (!Visible || !privacyPage.Visible)
        {
            return;
        }
        const float TopGap = 24;
        var others = card.GetCombinedMinimumSize().Y - privacyScroll.CustomMinimumSize.Y;
        var available = GetViewportRect().Size.Y - topInset - TopGap - others;
        var height = Mathf.Max(0, Mathf.Min(privacyBody.GetCombinedMinimumSize().Y, available));
        if (!Mathf.IsEqualApprox(privacyScroll.CustomMinimumSize.Y, height))
        {
            privacyScroll.CustomMinimumSize = new Vector2(0, height);
        }
    }

    private static void ShowKind(CheckButton toggle, Label note, bool shown)
    {
        toggle.Visible = shown;
        note.Visible = shown;
    }

    private void OnDeletePressed()
    {
        if (deleteTap.Press() != TapResult.Confirmed)
        {
            delete.Text = ArmedDelete;
            return;
        }
        Disarm();
        DeleteConfirmed?.Invoke();
    }

    private void OnCopyIdPressed()
    {
        Disarm();
        if (player is { } id)
        {
            DisplayServer.ClipboardSet(id.ToString("D"));
            copyId.Text = "Copied";
        }
    }

    private void Disarm()
    {
        deleteTap.Disarm();
        offTap.Disarm();
        delete.Text = deleteText;
        armedOff = null;
        playDataNote.Text = playDataText;
        leaderboardsNote.Text = ConsentWordings.Leaderboards.SwitchNote;
        libraryNote.Text = ConsentWordings.Library.SwitchNote;
    }

    // On release rather than press: closing on the press would let the same touch's drag reach the board as a move
    private void OnWashInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false })
        {
            Close();
        }
    }

    private void Choose(Appearance appearance)
    {
        if (appearance == current)
        {
            return;
        }
        current = appearance;
        AppearanceChosen?.Invoke(appearance);
    }

    private void Choose(ConsentWording wording, bool on)
    {
        if (armedOff != wording.Kind)
        {
            Disarm();
        }
        if (!on && offTap.Press() != TapResult.Confirmed)
        {
            armedOff = wording.Kind;
            var (toggle, note) = wording.Kind switch
            {
                ConsentKind.PlayData => (playDataSwitch, playDataNote),
                ConsentKind.Leaderboards => (leaderboardsSwitch, leaderboardsNote),
                _ => (librarySwitch, libraryNote),
            };
            toggle.SetPressedNoSignal(true);
            note.Text = wording.OffWarning;
            return;
        }
        Disarm();
        ConsentChosen?.Invoke(wording, on);
    }
}
