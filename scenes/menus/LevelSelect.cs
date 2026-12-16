using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MergedCells.Core;

namespace MergedCells;

// Every open chapter's page side by side on a strip, with the star total above. A sideways drag pulls the strip with the
// finger, the neighbour coming in beside the page, and Core's PageDrag decides on release whether it turns; the chevrons,
// Left and Right play the same slide from rest.
public partial class LevelSelect : CanvasLayer, IScreen
{
    private static readonly PackedScene PageScene = GD.Load<PackedScene>("res://scenes/menus/chapter_page.tscn");

    private readonly List<ChapterPage> pages = [];
    private Control root;
    private MenuBackdrop backdrop;
    private Control layout;
    private Label totalLabel;
    private Control clip;
    private Control strip;
    private Button previous;
    private Button next;
    private PageDots dots;
    private SettingsSheet settings;
    private LevelSelectConfig config;
    private PageDrag drag;
    private Campaign campaign;
    private CampaignProgress progress;
    private int index;
    // How far the strip is pulled from the current page's rest
    private float offset;
    private PageSlide slide;
    private int slideTarget;
    private double slideElapsed;
    private bool dark;

    // Set by a drag that followed the finger or scrolled the page, so the tile it started on doesn't open on release. Godot
    // sends the tile its own emulated mouse release, so marking the touch handled wouldn't stop it.
    private bool swiped;

    public event Action<Level> LevelChosen;

    public event Action BackPressed;

    [Export] public AppLooks Looks { get; set; }

    public SettingsSheet Settings => settings;

    // The moving boards behind the pages, which Main opens with one for each open chapter
    public MenuBackdrop Backdrop => backdrop;

    public bool Dark
    {
        set
        {
            dark = value;
            ApplyLook();
        }
    }

    private static double Now => Time.GetTicksUsec() / 1e6;

    public override void _Ready()
    {
        root = GetNode<Control>("Root");
        backdrop = GetNode<MenuBackdrop>("Root/Backdrop");
        layout = GetNode<Control>("Root/Layout");
        totalLabel = GetNode<Label>("Root/Layout/TopBar/Row/Total/TotalLabel");
        clip = GetNode<Control>("Root/Layout/Pages/Clip");
        strip = GetNode<Control>("Root/Layout/Pages/Clip/Strip");
        previous = GetNode<Button>("Root/Layout/Pages/Previous");
        next = GetNode<Button>("Root/Layout/Pages/Next");
        dots = GetNode<PageDots>("Root/Layout/Dots");
        settings = GetNode<SettingsSheet>("Root/Settings");
        config = GameConfigFile.Current.LevelSelect;
        drag = new PageDrag(GameConfigFile.Current.Input.SwipeThreshold, config);

        GetNode<StarsView>("Root/Layout/TopBar/Row/Total/Star").Looks = [StarLook.Earned];
        // Every button here ignores a press at the end of a swipe, not only the tiles: a drag can start and end on one
        GetNode<Button>("Root/Layout/TopBar/Row/Back").Pressed += () => Unswiped(() => BackPressed?.Invoke());
        GetNode<Button>("Root/Layout/TopBar/Row/SettingsButton").Pressed += () => Unswiped(settings.Open);
        previous.Pressed += () => Unswiped(() => Page(-1));
        next.Pressed += () => Unswiped(() => Page(1));
        clip.Resized += LayPages;
        // Its player weaves behind the tiles
        backdrop.Resized += () => backdrop.PlayerY = backdrop.Size.Y / 2;
        backdrop.PlayerY = backdrop.Size.Y / 2;
        GetViewport().SizeChanged += ApplySafeArea;
        ApplyLook();
        ApplySafeArea();
    }

    public void Open(Campaign shown, CampaignProgress current, Chapter page)
    {
        campaign = shown;
        progress = current;
        totalLabel.Text = progress.TotalStars.ToString();
        foreach (var old in pages)
        {
            strip.RemoveChild(old);
            old.QueueFree();
        }
        pages.Clear();
        var open = progress.OpenChapters;
        for (var i = 0; i < open.Count; i++)
        {
            var chapterPage = PageScene.Instantiate<ChapterPage>();
            strip.AddChild(chapterPage);
            chapterPage.Show(campaign, progress, open[i], i == open.Count - 1);
            chapterPage.LevelChosen += OnTilePressed;
            pages.Add(chapterPage);
        }
        pages[0].Header.Resized += PlaceChevrons;
        index = Math.Max(IndexOf(page), 0);
        LayPages();
        Settle();
    }

    public bool CloseOverlay() => settings.Back();

    public override void _Input(InputEvent @event)
    {
        if (settings is null || settings.IsOpen || pages.Count == 0)
        {
            return;
        }
        switch (@event)
        {
            // The system took the touch (an edge swipe, a palm): it springs back, never turns
            case InputEventScreenTouch { Canceled: true }:
                SpringBack();
                break;
            case InputEventScreenTouch { Pressed: true } touch:
                OnPress(touch.Index, touch.Position);
                break;
            case InputEventScreenTouch touch:
                OnRelease(touch.Index, touch.Position);
                break;
            // A real mouse press starts a new gesture too. Touches' emulated presses arrive with their touch, already cleared.
            case InputEventMouseButton { Pressed: true } click when click.Device != InputEvent.DeviceIdEmulation:
                swiped = false;
                break;
            case InputEventScreenDrag moved:
                drag.Drag(moved.Index, moved.Position.X, moved.Position.Y, Now);
                if (drag.Following)
                {
                    swiped = true;
                    offset = drag.Offset;
                    Place();
                }
                else if (drag.Scrolled)
                {
                    swiped = true;
                }
                break;
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        // Not while a finger is down: a slide from a key would fight a drag that starts after it. The chevrons can't check
        // this, as a touch's emulated mouse release presses them before the touch's own release arrives
        if (@event is not InputEventKey { Echo: false } key || settings.IsOpen || drag.Touching)
        {
            return;
        }
        if (key.IsActionPressed("move_left"))
        {
            GetViewport().SetInputAsHandled();
            Page(-1);
        }
        else if (key.IsActionPressed("move_right"))
        {
            GetViewport().SetInputAsHandled();
            Page(1);
        }
    }

    public override void _Process(double delta)
    {
        if (slide is null)
        {
            return;
        }
        slideElapsed += delta;
        SetStrip(slide.At(slideElapsed));
        if (slide.IsDone(slideElapsed))
        {
            FinishSlide();
        }
    }

    public override void _Notification(int what)
    {
        // The OS may never send the releases for touches held while the app loses focus
        if ((what == NotificationApplicationFocusOut || what == NotificationApplicationPaused) && drag is not null)
        {
            SpringBack();
        }
    }

    // Forgets every finger, and a pulled strip slides back to rest
    private void SpringBack()
    {
        drag.Reset();
        if (offset != 0 && slide is null)
        {
            StartSlide(index);
        }
    }

    private void OnPress(int finger, Vector2 at)
    {
        var wasFollowing = drag.Following;
        if (!wasFollowing)
        {
            swiped = false;
        }
        // The next press always acts on a settled page
        FinishSlide();
        drag.Press(finger, at.X, at.Y, Now, new PageEdges(clip.Size.X, index > 0, index < pages.Count - 1));
        // A second finger: back to rest
        if (wasFollowing && !drag.Following)
        {
            StartSlide(index);
        }
    }

    private void OnRelease(int finger, Vector2 at)
    {
        var turn = drag.Release(finger, at.X, at.Y, Now);
        // The strip may still be pulled from before the finger came back inside the threshold
        if (turn == PageTurn.Stay && drag.Offset == 0 && offset == 0)
        {
            return;
        }
        swiped = true;
        offset = drag.Offset;
        StartSlide(index + (int)turn);
    }

    private void Page(int step)
    {
        if (pages.Count == 0 || drag.Following)
        {
            return;
        }
        FinishSlide();
        var target = index + step;
        if (target >= 0 && target < pages.Count)
        {
            StartSlide(target);
        }
    }

    private void StartSlide(int target)
    {
        var width = clip.Size.X;
        slideTarget = Math.Clamp(target, 0, pages.Count - 1);
        slide = new PageSlide(-index * width + offset, -slideTarget * width, config.PageSeconds);
        slideElapsed = 0;
        // Reduced motion: straight to the page. A finger dragging the strip is the player's own motion and stays
        if (Motion.Reduced)
        {
            FinishSlide();
        }
    }

    private void FinishSlide()
    {
        if (slide is null)
        {
            return;
        }
        var turned = slideTarget != index;
        index = slideTarget;
        offset = 0;
        slide = null;
        Place();
        if (turned)
        {
            Settle();
        }
    }

    // Each page fills the clip; a new size keeps the current page in place
    private void LayPages()
    {
        FinishSlide();
        drag.Reset();
        offset = 0;
        var size = clip.Size;
        for (var i = 0; i < pages.Count; i++)
        {
            pages[i].Position = new Vector2(i * size.X, 0);
            pages[i].Size = size;
        }
        Place();
        PlaceChevrons();
    }

    private void Place() => SetStrip(-index * clip.Size.X + offset);

    // The boards stay put and mix by how far the strip has moved
    private void SetStrip(float x)
    {
        strip.Position = new Vector2(x, 0);
        if (clip.Size.X > 0)
        {
            backdrop.PagePosition = -x / clip.Size.X;
        }
    }

    // From the screen's edge to past the icon, level with the heading; the icon stays where it was beside the heading
    private void PlaceChevrons()
    {
        var width = clip.GetThemeConstant("width", "PageChevron");
        var height = clip.GetThemeConstant("height", "PageChevron");
        var top = pages.Count > 0 ? (pages[0].Header.Size.Y - height) / 2 : 0;
        previous.OffsetLeft = 0;
        previous.OffsetRight = width;
        next.OffsetLeft = -width;
        next.OffsetRight = 0;
        foreach (var chevron in new[] { previous, next })
        {
            chevron.OffsetTop = top;
            chevron.OffsetBottom = top + height;
        }
    }

    // The page now at rest: chevrons, dots and the log line
    private void Settle()
    {
        var open = progress.OpenChapters;
        var chapter = open[index];
        // Hidden but still taking their space, as the heading's width allows for them
        SetChevron(previous, index > 0);
        SetChevron(next, index + 1 < open.Count);
        dots.Visible = open.Count > 1;
        dots.Set(open.Count, index);
        GD.Print($"Screen: chapter {chapter.Number} ({chapter.Name}), {progress.TotalStars} stars");
    }

    private int IndexOf(Chapter page) => progress.OpenChapters.ToList().FindIndex(open => open.Number == page.Number);

    private static void SetChevron(Button chevron, bool shown)
    {
        chevron.Disabled = !shown;
        chevron.Modulate = shown ? Colors.White : Colors.Transparent;
    }

    private void OnTilePressed(Level level)
    {
        if (!settings.IsOpen)
        {
            Unswiped(() => LevelChosen?.Invoke(level));
        }
    }

    private void Unswiped(Action press)
    {
        if (!swiped)
        {
            press();
        }
    }

    private void ApplyLook()
    {
        if (root is null)
        {
            return;
        }
        root.Theme = Looks.Ui(dark);
        backdrop.Wear(Looks, dark);
        RenderingServer.SetDefaultClearColor(Looks.Board(dark).Background);
    }

    private void ApplySafeArea()
    {
        var (top, bottom) = SafeArea.Insets(this);
        layout.OffsetTop = top;
        layout.OffsetBottom = -bottom;
    }
}
