using System;
using System.Linq;
using Godot;
using MergedCells.Core;

namespace MergedCells;

// The card over the faded board when a level is won
public partial class ResultsScreen : Control
{
    private Control wash;
    private Control titleBar;
    private Control sheet;
    private Label titleLabel;
    private StarsView stars;
    private Label movesLabel;
    private Label parLabel;
    private Label bestLabel;
    private Control coinsRow;
    private Label coinsLabel;
    private Control runPanel;
    private TileLabels streakTile;
    private TileLabels runTile;
    private TileLabels efficiencyTile;
    private Control route;
    private Button routeButton;
    private Label routeNote;
    private Control leaderboard;
    private BestMovesChart chart;
    private Control libraryPanel;
    private LibraryBox libraryBox;
    private Button retryButton;
    private Button menuButton;
    private Label nextNote;
    private Button nextButton;
    private MakingBar makingBar;
    private Button cancelButton;
    private bool making;
    private long coins;
    private WinTimeline win;
    private IntroClock clock;
    // Reduced motion when the card opened: shown finished, its sounds and vibrations still at their moments
    private bool still;
    private int eventsRun;
    private Label[] bestValues = [];

    public event Action RetryPressed;

    public event Action NextPressed;

    public event Action MenuPressed;

    // "Show par route" on an infinite map finished over par
    public event Action RoutePressed;

    // Cancel under Next map's bar while the next map is made
    public event Action CancelPressed;

    public string Title
    {
        set => titleLabel.Text = value;
    }

    public bool HasNext
    {
        set => nextButton.Disabled = !value;
    }

    // The line over the buttons that says why Next is grey; null hides it
    public string NextNote
    {
        set
        {
            nextNote.Visible = value is not null;
            nextNote.Text = value ?? "";
        }
    }

    public override void _Ready()
    {
        wash = GetNode<Control>("Wash");
        titleBar = GetNode<Control>("TitleBar");
        sheet = GetNode<Control>("Sheet");
        // The same insets as the HUD's title, so the two coincide over the wash
        titleLabel = GetNode<Label>("TitleBar/Row/TitleLabel");
        stars = GetNode<StarsView>("Sheet/Column/Stars");
        movesLabel = GetNode<Label>("Sheet/Column/MovesLabel");
        parLabel = GetNode<Label>("Sheet/Column/ParLabel");
        bestLabel = GetNode<Label>("Sheet/Column/BestLabel");
        coinsRow = GetNode<Control>("Sheet/Column/Coins");
        coinsLabel = GetNode<Label>("Sheet/Column/Coins/CoinsLabel");
        runPanel = GetNode<Control>("Sheet/Column/Run");
        streakTile = TileLabels.At(runPanel, "Tiles/Streak");
        runTile = TileLabels.At(runPanel, "Tiles/Run");
        efficiencyTile = TileLabels.At(runPanel, "Tiles/Efficiency");
        route = GetNode<Control>("Sheet/Column/Route");
        routeButton = GetNode<Button>("Sheet/Column/Route/Show");
        routeButton.Pressed += () => RoutePressed?.Invoke();
        routeNote = GetNode<Label>("Sheet/Column/Route/Note");
        leaderboard = GetNode<Control>("Sheet/Column/Leaderboard");
        chart = new BestMovesChart();
        leaderboard.AddChild(chart);
        libraryPanel = GetNode<Control>("Sheet/Column/Library");
        libraryBox = new LibraryBox();
        libraryPanel.AddChild(libraryBox);
        nextNote = GetNode<Label>("Sheet/Column/NextNote");
        retryButton = GetNode<Button>("Sheet/Column/Buttons/Retry");
        retryButton.Pressed += () => RetryPressed?.Invoke();
        menuButton = GetNode<Button>("Sheet/Column/Buttons/Menu");
        menuButton.Pressed += () => MenuPressed?.Invoke();
        nextButton = GetNode<Button>("Sheet/Column/Buttons/Next");
        nextButton.Pressed += () => NextPressed?.Invoke();
        BuildMaking();
        SetProcess(false);
    }

    // The bar fills Next's place and Cancel hangs below it inside the card's bottom padding, both outside the row's layout,
    // so the card doesn't move or grow
    private void BuildMaking()
    {
        makingBar = new MakingBar { Visible = false, Text = "Making…" };
        nextButton.AddChild(makingBar);
        makingBar.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        cancelButton = new RoomyButton { Visible = false, Text = "Cancel", ThemeTypeVariation = "CaptionButton", FocusMode = FocusModeEnum.None };
        nextButton.AddChild(cancelButton);
        cancelButton.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomWide);
        cancelButton.OffsetTop = 0;
        cancelButton.OffsetBottom = 0;
        cancelButton.GrowVertical = GrowDirection.End;
        cancelButton.Pressed += () => CancelPressed?.Invoke();
    }

    // Every frame once the next map has taken longer than the delay: Next map becomes its bar, Retry and Menu grey out
    public void ShowMaking(double progress)
    {
        if (!making)
        {
            making = true;
            nextButton.SelfModulate = Colors.Transparent;
            makingBar.Visible = true;
            cancelButton.Visible = true;
            retryButton.Disabled = true;
            menuButton.Disabled = true;
            routeButton.Disabled = true;
        }
        makingBar.Progress = progress;
    }

    public void EndMaking()
    {
        making = false;
        nextButton.SelfModulate = Colors.White;
        makingBar.Visible = false;
        makingBar.Progress = 0;
        cancelButton.Visible = false;
        retryButton.Disabled = false;
        menuButton.Disabled = false;
        routeButton.Disabled = false;
    }

    // Hides Next, for a level with no next one (a custom level), rather than greying it
    public bool ShowNext
    {
        set => nextButton.Visible = value;
    }

    public string NextText
    {
        set => nextButton.Text = value;
    }

    // Retry and a new map hide the card: its chart lets go of the fetch, so one still waiting is never sent, and a
    // celebration still going stops there
    public override void _Notification(int what)
    {
        if (what == NotificationVisibilityChanged && !Visible && chart is not null)
        {
            chart.Watch(null);
            libraryBox.Watch(null);
            EndCelebration();
        }
        else if (what == NotificationExitTree && win is not null)
        {
            Feedback.EndCelebration();
        }
    }

    // The card, the stars and the coins as the celebration has them this frame. A long frame (the save is written as the
    // card opens) slows it rather than skipping ahead
    public override void _Process(double delta)
    {
        var t = clock.Tick(delta);
        while (eventsRun < win.Events.Count && win.Events[eventsRun].At <= t)
        {
            var moment = win.Events[eventsRun++];
            Feedback.Celebrate(moment.Sound);
            if (moment.Kind == WinEventKind.Star)
            {
                Feedback.Vibrate(GameConfigFile.Current.Feedback.Vibration.Star);
            }
        }
        if (t >= win.Seconds)
        {
            Rest();
            return;
        }
        if (!still)
        {
            Pose(t);
        }
    }

    // What the finish paid; 0 hides the line. Called before the Show method, whose celebration counts them up
    public void ShowCoins(long paid)
    {
        coins = paid;
        coinsRow.Visible = paid > 0;
        coinsLabel.Text = paid > 0 ? CoinWords.Earned(paid) : "";
    }

    // Campaign levels only, while leaderboards are shared and the server is on for the run; null hides the area
    public void ShowLeaderboard(LeaderboardSource source)
    {
        leaderboard.Visible = source is not null;
        chart.Watch(source);
    }

    // Null hides "Show par route"
    public string RouteNote
    {
        set
        {
            route.Visible = value is not null;
            routeNote.Text = value ?? "";
        }
    }

    // A library level, while the library is given and the server is on for the run; null hides the box
    public void ShowLibrary(LibraryCardSource source)
    {
        libraryPanel.Visible = source is not null;
        libraryBox.Watch(source);
    }

    // A test board has no finish to compare with, so its stars show as earned or empty and it has no best line
    public void ShowResults(int moves, int par, int earned, int twoStarLimit, int oneStarLimit, LevelFinish finish)
    {
        stars.Visible = true;
        runPanel.Visible = false;
        RouteNote = null;
        stars.Looks = StarLooks.For(earned, finish is null ? earned : finish.PreviousStars ?? 0);
        movesLabel.Text = Plural(moves);
        bestLabel.Visible = finish?.PreviousBest is not null;
        if (finish?.PreviousBest is { } best)
        {
            bestLabel.Text = finish.IsNewBest ? $"New best · was {Plural(best)}" : $"Your best · {Plural(best)}";
        }
        parLabel.Text = earned switch
        {
            3 => $"Par {par}",
            2 => $"Par {par} · 3 stars at {par}",
            1 => $"Par {par} · 2 stars at {twoStarLimit}",
            _ => $"Par {par} · 1 star at {oneStarLimit}",
        };
        Celebrate(earned, atPar: false);
    }

    // A level without stars (a custom level): the moves and par only
    public void ShowPlain(int moves, int par)
    {
        stars.Visible = false;
        runPanel.Visible = false;
        RouteNote = null;
        movesLabel.Text = Plural(moves);
        bestLabel.Visible = false;
        parLabel.Text = $"Par {par}";
        Celebrate(null, moves <= par);
    }

    // An infinite map: the moves, its efficiency on the par line, its best line on a Retry, and the run's three tiles
    public void ShowRun(int moves, int par, InfiniteCard card)
    {
        stars.Visible = false;
        movesLabel.Text = Plural(moves);
        parLabel.Text = card.ParLine;
        bestLabel.Visible = card.BestLine is not null;
        bestLabel.Text = card.BestLine ?? "";
        streakTile.Fill(card.Streak);
        runTile.Fill(card.Run);
        efficiencyTile.Fill(card.Efficiency);
        runPanel.Visible = true;
        RouteNote = card.RouteNote;
        Celebrate(null, moves <= par, Bests((streakTile, card.Streak), (runTile, card.Run), (efficiencyTile, card.Efficiency)));
    }

    private static Label[] Bests(params (TileLabels Labels, StatTile Tile)[] tiles) =>
        [.. tiles.Where(tile => tile.Tile.Best).Select(tile => tile.Labels.Value)];

    private void Celebrate(int? earned, bool atPar, params Label[] bests)
    {
        bestValues = bests;
        win = new WinTimeline(earned, atPar, coins, bests.Length > 0, GameConfigFile.Current.Feedback);
        clock = new IntroClock();
        eventsRun = 0;
        still = Motion.Reduced;
        // Its final width from the start, so the line doesn't shift as the number grows
        coinsLabel.CustomMinimumSize = new Vector2(coinsLabel.GetCombinedMinimumSize().X, 0);
        if (still)
        {
            Pose(win.Seconds);
            stars.Pops = null;
        }
        else
        {
            Pose(0);
        }
        SetProcess(true);
        Show();
        Feedback.Vibrate(GameConfigFile.Current.Feedback.Vibration.Win);
    }

    private void Pose(double t)
    {
        var card = (float)win.Card(t);
        var below = (1 - card) * sheet.GetCombinedMinimumSize().Y;
        sheet.OffsetTop = below;
        sheet.OffsetBottom = below;
        wash.Modulate = new Color(Colors.White, card);
        titleBar.Modulate = new Color(Colors.White, card);
        stars.Pops = [win.Star(0, t), win.Star(1, t), win.Star(2, t)];
        if (coins > 0)
        {
            coinsLabel.Text = CoinWords.Earned(win.Coins(t));
        }
        foreach (var value in bestValues)
        {
            value.PivotOffset = value.Size / 2;
            value.Scale = Vector2.One * (float)win.Pulse(t);
        }
    }

    // The finished card
    private void Rest()
    {
        Pose(win.Seconds);
        stars.Pops = null;
        coinsLabel.CustomMinimumSize = Vector2.Zero;
        SetProcess(false);
    }

    public void EndCelebration()
    {
        if (win is null)
        {
            return;
        }
        Feedback.EndCelebration();
        Rest();
        win = null;
    }

    private static string Plural(int moves) => moves == 1 ? "1 move" : $"{moves} moves";
}

// One tile's three labels; the setup screen's tiles have no note
public sealed record TileLabels(Label Key, Label Value, Label Note)
{
    public static TileLabels At(Node parent, string path) =>
        new(parent.GetNode<Label>($"{path}/Key"), parent.GetNode<Label>($"{path}/Value"), parent.GetNodeOrNull<Label>($"{path}/Note"));

    public void Fill(StatTile tile)
    {
        Key.Text = tile.Key;
        Value.Text = tile.Value;
        if (Note is not null)
        {
            Note.Text = tile.Note;
            Note.ThemeTypeVariation = tile.Strong ? "StatNoteStrong" : "StatNote";
        }
    }
}
