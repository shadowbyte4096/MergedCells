using System;
using System.Linq;
using Godot;
using MergedCells.Core;

namespace MergedCells;

// Between two chapters, when Next carries the player out of a chapter's last level: the chapter just finished, the new
// one's number and name, its intro lines from the chapter file, and Start
public partial class ChapterCard : CanvasLayer, IScreen
{
    // How far below its place a line starts, in viewport units
    private const float Rise = 16;

    private Control root;
    private Control topBar;
    private bool dark;
    private Container column;
    private Container intro;
    private Label[] lines = [];
    private float[] below = [];
    private LineTimeline timeline;
    private IntroClock clock;
    // Reduced motion when the card opened: every line in place from the first frame
    private bool still;

    public event Action StartPressed;

    // The top bar's back chevron and "All chapters" both lead to the new chapter's page
    public event Action AllChaptersPressed;

    [Export] public AppLooks Looks { get; set; }

    public bool Dark
    {
        set
        {
            dark = value;
            ApplyLook();
        }
    }

    public override void _Ready()
    {
        root = GetNode<Control>("Root");
        topBar = GetNode<Control>("Root/TopBar");
        column = GetNode<Container>("Root/Centre/Column");
        intro = GetNode<Container>("Root/Centre/Column/Intro");
        // A container puts its lines back in their places whenever it lays them out
        column.SortChildren += () => Settled(column);
        intro.SortChildren += () => Settled(intro);
        SetProcess(false);
        GetNode<Button>("Root/Centre/Column/Start").Pressed += () => StartPressed?.Invoke();
        GetNode<Button>("Root/Centre/Column/AllChapters").Pressed += () => AllChaptersPressed?.Invoke();
        GetNode<Button>("Root/TopBar/Row/Back").Pressed += () => AllChaptersPressed?.Invoke();
        GetViewport().SizeChanged += ApplySafeArea;
        ApplyLook();
        ApplySafeArea();
    }

    public void Open(Chapter finished, Chapter next)
    {
        ArgumentNullException.ThrowIfNull(finished);
        ArgumentNullException.ThrowIfNull(next);
        GetNode<Label>("Root/Centre/Column/Completed").Text = $"Chapter {finished.Number} complete";
        GetNode<Label>("Root/Centre/Column/Number").Text = $"Chapter {next.Number}";
        GetNode<Label>("Root/Centre/Column/ChapterName").Text = next.Name;
        GetNode<Button>("Root/Centre/Column/Start").Text = $"Start chapter {next.Number}";
        foreach (var line in next.Intro)
        {
            intro.AddChild(new Label
            {
                Text = line,
                ThemeTypeVariation = "TutorialDetail",
                HorizontalAlignment = HorizontalAlignment.Center,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            });
        }
        lines = [.. column.GetChildren().Concat(intro.GetChildren()).OfType<Label>()];
        below = new float[lines.Length];
        timeline = new LineTimeline(lines.Length, GameConfigFile.Current.Feedback);
        clock = new IntroClock();
        still = Motion.Reduced;
        Pose(still ? timeline.Seconds : 0);
        SetProcess(true);
        Feedback.Celebrate(Sounds.Chapter);
        GD.Print($"Screen: chapter card, {finished.Number} complete, {next.Number} ({next.Name}) next");
    }

    public override void _Process(double delta)
    {
        var t = still ? timeline.Seconds : clock.Tick(delta);
        Pose(t);
        if (t >= timeline.Seconds)
        {
            // The exact places, which adding and taking away could miss by a rounding
            column.QueueSort();
            intro.QueueSort();
            SetProcess(false);
        }
    }

    public override void _ExitTree() => Feedback.EndCelebration();

    private void Settled(Container container)
    {
        for (var i = 0; i < lines.Length; i++)
        {
            if (lines[i].GetParent() == container)
            {
                below[i] = 0;
            }
        }
    }

    // The buttons are there from the first frame; only the words come in
    private void Pose(double t)
    {
        for (var i = 0; i < lines.Length; i++)
        {
            var shown = (float)timeline.Shown(i, t);
            var drop = (1 - shown) * Rise;
            lines[i].Position += new Vector2(0, drop - below[i]);
            lines[i].Modulate = new Color(Colors.White, shown);
            below[i] = drop;
        }
    }

    public bool CloseOverlay() => false;

    private void ApplyLook()
    {
        if (root is null)
        {
            return;
        }
        root.Theme = Looks.Ui(dark);
        RenderingServer.SetDefaultClearColor(Looks.Board(dark).Background);
    }

    private void ApplySafeArea()
    {
        var (top, _) = SafeArea.Insets(this);
        topBar.OffsetTop = top;
        topBar.OffsetBottom = top + topBar.GetCombinedMinimumSize().Y;
    }
}
