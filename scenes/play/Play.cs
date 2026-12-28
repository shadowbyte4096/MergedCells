using System;
using System.Collections.Generic;
using System.Globalization;
using Godot;
using MergedCells.Core;

namespace MergedCells;

// One level on screen: the board, the HUD, the slide animation, and the glue between input and the PlaySession. It also
// waits while the next infinite map is made (Next map's bar on the card, or New map's ring)
public partial class Play : Node2D, IScreen, IMapWait
{
    private BoardView board;
    private PlayerView player;
    private TrailView trail;
    private BoardCamera camera;
    private Control hudRoot;
    private Control topBar;
    private Control bottomBar;
    private BarBackdrop backdrop;
    private OffScreenPointers pointers;
    // Where the board shows between the bars (or the tutorial block), in viewport units
    private Rect2 band;
    private Control resultsTitleBar;
    private Label titleLabel;
    private Label movesLabel;
    private Label runLabel;
    private Button undoButton;
    private Button undoCaption;
    private PanelContainer undoBadge;
    private Label undoCount;
    private Button restartButton;
    private Button restartCaption;
    private Control newMap;
    private Button newMapButton;
    private Button newMapCaption;
    private readonly SecondTap newMapTap = new(GameConfigFile.Current.Privacy.AskGuardSeconds);
    private MakingRing makingRing;
    // From the press that asks for the next map until it arrives (or Cancel), and while the card's par route plays: this map
    // takes no input
    private bool waiting;
    private bool waitShowing;
    private bool waitFromResults;
    private Control tutorialBlock;
    private Label tutorialLine;
    private Label tutorialDetail;
    private SwipeHint swipeHint;
    private LandingView landings;
    // The trap that caught the player, with reduced motion: the catch then shows no movement, so this stays until the next move
    private LandingView caught;
    private ResultsScreen results;
    private SettingsSheet settings;

    private PlaySession session;
    private int par;
    private PlaySetup setup;
    private PlayRecorder recorder;
    // Time with the app in front, for play records
    private readonly ActiveClock clock = new();

    private PlayerSlide? sliding;
    private MoveTimeline timeline;
    private double elapsed;
    // How many of the slide in flight's events have run
    private int eventsRun;
    private IReadOnlyList<SlideCue> cues = [];
    private int cuesRun;

    // Reduced motion when the slide began: it ends in the frame after it starts, sounding only how it ended
    private bool instant;
    private bool dark;

    public event Action NextPressed;

    // The confirming second tap on New map, after this map's play record has ended as given up
    public event Action NewMapPressed;

    // The top bar's back chevron or the results card's Menu
    public event Action MenuPressed;

    public event Action WaitCancelled;

    [Export] public AppLooks Looks { get; set; }

    public SettingsSheet Settings => settings;

    public bool Dark
    {
        get => dark;
        set
        {
            if (value != dark)
            {
                ApplyAppearance(value);
            }
        }
    }

    // Main changed Looks mid-level (the "Background in the gaps" setting): redraw in them, leaving the camera alone
    public void Restyle() => ApplyAppearance(dark);

    public override void _Ready()
    {
        board = GetNode<BoardView>("Board");
        player = board.GetNode<PlayerView>("Player");
        trail = board.GetNode<TrailView>("Trail");
        camera = GetNode<BoardCamera>("Camera");
        hudRoot = GetNode<Control>("Hud/Root");
        topBar = GetNode<Control>("Hud/Root/TopBar");
        bottomBar = GetNode<Control>("Hud/Root/BottomBar");
        backdrop = GetNode<BarBackdrop>("Hud/Root/BarBackdrop");
        pointers = GetNode<OffScreenPointers>("Hud/Root/Pointers");
        resultsTitleBar = GetNode<Control>("Hud/Root/Results/TitleBar");
        titleLabel = GetNode<Label>("Hud/Root/TopBar/Row/Heading/TitleLabel");
        movesLabel = GetNode<Label>("Hud/Root/TopBar/Row/Heading/MovesLabel");
        runLabel = GetNode<Label>("Hud/Root/TopBar/Row/Heading/RunLabel");
        results = GetNode<ResultsScreen>("Hud/Root/Results");
        settings = GetNode<SettingsSheet>("Hud/Root/Settings");
        undoButton = GetNode<Button>("Hud/Root/BottomBar/Row/Undo/UndoButton");
        undoCaption = GetNode<Button>("Hud/Root/BottomBar/Row/Undo/Caption");
        undoBadge = GetNode<PanelContainer>("Hud/Root/BottomBar/Row/Undo/UndoButton/Badge");
        undoCount = GetNode<Label>("Hud/Root/BottomBar/Row/Undo/UndoButton/Badge/Count");
        newMap = GetNode<Control>("Hud/Root/BottomBar/Row/NewMap");
        newMapButton = GetNode<Button>("Hud/Root/BottomBar/Row/NewMap/NewMapButton");
        newMapCaption = GetNode<Button>("Hud/Root/BottomBar/Row/NewMap/Caption");
        tutorialBlock = GetNode<Control>("Hud/Root/Tutorial");
        tutorialLine = GetNode<Label>("Hud/Root/Tutorial/Lines/Line");
        tutorialDetail = GetNode<Label>("Hud/Root/Tutorial/Lines/Detail");
        swipeHint = GetNode<SwipeHint>("Hud/Root/SwipeHint");
        landings = board.GetNode<LandingView>("Landings");
        caught = board.GetNode<LandingView>("Caught");
        ReadyHints();
        ReadyRoute();

        GetNode<MoveInput>("Input").MoveRequested += OnMoveRequested;
        // Each caption is a flat button too, so tapping the word works like tapping the icon
        undoButton.Pressed += Undo;
        undoCaption.Pressed += Undo;
        undoButton.GuiInput += OnGreyedUndoInput;
        undoCaption.GuiInput += OnGreyedUndoInput;
        restartButton = GetNode<Button>("Hud/Root/BottomBar/Row/Restart/RestartButton");
        restartCaption = GetNode<Button>("Hud/Root/BottomBar/Row/Restart/Caption");
        restartButton.Pressed += Restart;
        restartCaption.Pressed += Restart;
        newMapButton.Pressed += OnNewMapPressed;
        newMapCaption.Pressed += OnNewMapPressed;
        makingRing = new MakingRing { Visible = false };
        newMapButton.AddChild(makingRing);
        makingRing.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        results.RetryPressed += Retry;
        results.NextPressed += () =>
        {
            if (!waiting)
            {
                NextPressed?.Invoke();
            }
        };
        results.MenuPressed += () =>
        {
            if (!waiting)
            {
                MenuPressed?.Invoke();
            }
        };
        results.RoutePressed += ShowRouteFromCard;
        results.CancelPressed += () => WaitCancelled?.Invoke();
        GetNode<Button>("Hud/Root/TopBar/Row/Back").Pressed += () => MenuPressed?.Invoke();
        GetNode<Button>("Hud/Root/TopBar/Row/SettingsButton").Pressed += OpenSettings;
        // Never under the results card: a winning move remembered before the sheet opened can finish the level
        settings.Closed += OnSheetClosed;
        topBar.Resized += UpdateInsets;
        bottomBar.Resized += UpdateInsets;
        tutorialBlock.Resized += UpdateInsets;
        GetViewport().SizeChanged += ApplySafeArea;
        board.ThemeChanged += SetClearColor;
        ApplyAppearance(false);
        ApplySafeArea();
    }

    private void ApplyAppearance(bool toDark)
    {
        dark = toDark;
        var look = Looks.Look(dark);
        board.Decor = Looks.Decor;
        board.Theme = Looks.Board(dark);
        board.GetNode<StartMarker>("StartMarker").Look = look;
        hintView.Look = look;
        landings.Look = look;
        caught.Look = look;
        routeTrail.Look = Looks.RouteLook(dark);
        routeNumbers.Look = look;
        routeNumbers.Board = board.Theme;
        trail.Look = look;
        player.Look = look;
        pointers.Board = board.Theme;
        pointers.Look = look;
        GetNode<Control>("Hud/Root").Theme = Looks.Ui(dark);
    }

    public bool CloseOverlay()
    {
        var offered = hintSheet.IsOpen;
        hintSheet.Close();
        return offered || settings.Back();
    }

    // Play never sees level IDs or the save: the setup's delegates record finishes and play data
    public void Start(Map map, int par, PlaySetup setup)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentOutOfRangeException.ThrowIfLessThan(par, 1);
        ArgumentNullException.ThrowIfNull(setup);
        ArgumentException.ThrowIfNullOrEmpty(setup.Title);

        // The map being replaced was left unfinished
        EndRecording(PlayOutcome.Left);
        EndWait();
        EndRoute();
        this.par = par;
        this.setup = setup;
        var title = setup.Title;
        session = new PlaySession(map, setup.Rules);
        StartRecording();
        board.Map = map;
        board.GetNode<StartMarker>("StartMarker").Cell = map.Start;
        StopSlide();
        pointers.HideAtOnce();
        results.Hide();
        settings.Close();
        settings.SaveMap = setup.SaveMap;
        hintSheet.Close();
        newMap.Visible = setup.NewMap;
        DisarmNewMap();
        player.Cell = session.Position;
        titleLabel.Text = title;
        results.Title = title;
        RefreshMoves();
        RefreshRunLine();
        RefreshUndo();
        StartHints();
        ShowTutorial();
        SetClearColor();
        UpdateInsets();
        camera.InputEnabled = true;
        // Open applies the view to the canvas at once, which the board would otherwise read a frame late
        camera.Open(board.EdgeBounds, board.CellCentre(map.Start));
        board.UpdateView();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationApplicationFocusOut || what == NotificationApplicationPaused)
        {
            clock.Pause();
        }
        else if (what == NotificationApplicationFocusIn || what == NotificationApplicationResumed)
        {
            clock.Resume();
            // A hint earned from an ad whose sheet was closed as it opened
            if (setup is not null)
            {
                RefreshHints();
            }
        }
    }

    // Leaving the screen (back, Menu, the app closing on desktop) leaves an unfinished map
    public override void _ExitTree() => EndRecording(PlayOutcome.Left);

    private long ActiveMs => clock.Milliseconds;

    private void StartRecording()
    {
        clock.Reset();
        recorder = setup.Recording?.Invoke();
    }

    private void EndRecording(PlayOutcome outcome)
    {
        recorder?.End(outcome, session.Moves, ActiveMs);
        recorder = null;
    }

    public override void _Process(double delta)
    {
        clock.Tick(delta);
        UpdateSwipeHint();
        UpdateLandings();
        if (session is not null)
        {
            var toView = board.GetGlobalTransformWithCanvas();
            pointers.Follow(
                band, toView * player.Position, toView * board.CellCentre(session.Map.End), Playing && !results.Visible, delta);
        }
        TickRoute(delta);
        if (sliding is null)
        {
            return;
        }

        elapsed += delta;
        // A loop, because a long frame can pass several of a move's events, finish it, and start the remembered one
        while (sliding is { } current)
        {
            if (instant)
            {
                // Read every pass: an event may set a camera wait, which reduced motion keeps at 0 anyway
                elapsed = Math.Max(elapsed, timeline.Seconds);
            }
            // One event per pass, in the timeline's order, so a frame that skips past several still runs them all. A jump's
            // wait moves every later time, so the next event's time is read only after it is set
            if (eventsRun < timeline.Events.Count && elapsed >= timeline.Events[eventsRun].At)
            {
                RunEvent(current, timeline.Events[eventsRun++]);
                continue;
            }
            if (cuesRun < cues.Count && elapsed >= cues[cuesRun].At)
            {
                RunCue(cues[cuesRun++]);
                continue;
            }
            if (elapsed < timeline.Seconds)
            {
                break;
            }
            if (!current.Trapped)
            {
                ActiveTrail?.Stretch(board.CellCentre(current.To));
                ActiveTrail?.Release();
            }
            player.Cell = current.To;
            SetPlayerScale(1);
            var leftover = instant ? 0 : elapsed - timeline.Seconds;
            sliding = null;
            // The map was given up for a new one, or is finished: a remembered move mustn't start, or finish it. Only the par
            // route moves now
            if (waiting)
            {
                if (replay is not null)
                {
                    FinishRouteSlide(current);
                }
                break;
            }
            var caught = current.Trapped;
            var next = session.FinishSlide();
            if (caught)
            {
                recorder?.Restart(ActiveMs);
                RefreshMoves();
                RefreshUndo();
                GD.Print("Caught: attempt restarted");
            }
            if (next is { } remembered)
            {
                Begin(remembered);
                elapsed = leftover;
            }
            else if (session.IsFinished)
            {
                Finish();
            }
        }

        if (sliding is null)
        {
            return;
        }
        var frame = timeline.At(elapsed);
        player.Position = board.CellCentre(frame.From).Lerp(board.CellCentre(frame.To), (float)frame.Progress);
        SetPlayerScale(frame.Scale);
        if (frame.Sliding)
        {
            ActiveTrail?.Stretch(player.Position);
        }
    }

    private IReadOnlyList<SlideCue> CuesFor(MoveTimeline slideTimeline)
    {
        var all = SlideCues.Of(slideTimeline, GameConfigFile.Current.Slide);
        return instant ? SlideCues.Outcome(all) : all;
    }

    // The par route replay is something to watch, so it sounds but doesn't vibrate
    private void RunCue(SlideCue cue)
    {
        var color = board.ColorAt(cue.Cell);
        Feedback.Play(cue.Kind switch
        {
            SlideCueKind.TeleportIn => Sounds.TeleportIn(color),
            SlideCueKind.TeleportOut => Sounds.TeleportOut(color),
            SlideCueKind.Trap => Sounds.Trap,
            _ => Sounds.Stop(color),
        });
        var vibration = GameConfigFile.Current.Feedback.Vibration;
        if (replay is null && cue.Kind is (SlideCueKind.Stop or SlideCueKind.Trap))
        {
            Feedback.Vibrate(cue.Kind == SlideCueKind.Trap ? vibration.Trap : vibration.Stop);
        }
    }

    private void RunEvent(PlayerSlide slide, MoveEvent moveEvent)
    {
        switch (moveEvent.Kind)
        {
            case MoveEventKind.ReachTeleporter:
                ReachTeleporter(slide, moveEvent.Index);
                break;
            case MoveEventKind.BeginRun:
                BeginRun(slide, moveEvent.Index);
                break;
            case MoveEventKind.Catch:
                Catch(slide);
                break;
        }
    }

    // The player has slid into a teleporter: its trail ends there, and the camera may need time to show the partner
    private void ReachTeleporter(PlayerSlide slide, int jump)
    {
        ActiveTrail?.Stretch(board.CellCentre(slide.Runs[jump].To));
        ActiveTrail?.Release();
        timeline = timeline.WithWait(jump, camera.Reveal(board.CellCentre(slide.Runs[jump + 1].From)));
        cues = CuesFor(timeline);
    }

    // The player has grown out of a partner and slides on: a new trail strip, followed like any slide
    private void BeginRun(PlayerSlide slide, int run)
    {
        var from = board.CellCentre(slide.Runs[run].From);
        ActiveTrail?.Begin(from);
        camera.Follow(from, board.CellCentre(slide.Runs[run].To), timeline.RunEnd(run) - timeline.RunStart(run));
    }

    // The slide has reached a trap: the player shrinks into it and grows back on the start, while the camera heads there
    private void Catch(PlayerSlide slide)
    {
        player.Cell = slide.Reached;
        ActiveTrail?.Stretch(board.CellCentre(slide.Reached));
        ActiveTrail?.Release();
        camera.Recentre(board.CellCentre(slide.To));
        if (instant)
        {
            caught.ShowAround(slide.Reached);
        }
    }

    // Hidden at 0: a node scaled to exactly 0 has a singular transform
    private void SetPlayerScale(double scale)
    {
        player.Visible = scale > 0;
        if (scale > 0)
        {
            player.Scale = new Vector2((float)scale, (float)scale);
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Echo: false } key)
        {
            return;
        }
        if (key.IsActionPressed("undo"))
        {
            GetViewport().SetInputAsHandled();
            Undo();
        }
        else if (key.IsActionPressed("restart"))
        {
            GetViewport().SetInputAsHandled();
            Restart();
        }
        else if (key.IsActionPressed("new_map") && newMap.Visible)
        {
            GetViewport().SetInputAsHandled();
            OnNewMapPressed();
        }
        else if (key.IsActionPressed("hint") && hint.Visible)
        {
            GetViewport().SetInputAsHandled();
            ShowHint();
        }
    }

    // The first press arms it and the second gives up on the map; anything else in between disarms it, so there's no timer
    private void OnNewMapPressed()
    {
        if (SkipRoute())
        {
            return;
        }
        if (!Playing || session.IsWon || SheetOpen || waiting)
        {
            return;
        }
        if (newMapTap.Press() != TapResult.Confirmed)
        {
            newMapButton.ThemeTypeVariation = "RoundButtonArmed";
            newMapCaption.Text = "Tap again";
            GD.Print("New map: armed");
            return;
        }
        DisarmNewMap();
        GD.Print("New map");
        EndRecording(PlayOutcome.GaveUp);
        NewMapPressed?.Invoke();
        // The give-up broke the streak, and the next map can take seconds to make
        RefreshRunLine();
        StartRoute();
    }

    private void DisarmNewMap()
    {
        newMapTap.Disarm();
        newMapButton.ThemeTypeVariation = "";
        newMapCaption.Text = "New map";
    }

    private bool Playing => session is not null && !session.IsFinished;

    private bool SheetOpen => settings.IsOpen || hintSheet.IsOpen;

    private void OnMoveRequested(Direction direction)
    {
        if (Playing && !SheetOpen && !waiting && session.Request(direction) is { } slide)
        {
            Begin(slide);
        }
    }

    private void OnSheetClosed()
    {
        if (Playing)
        {
            camera.InputEnabled = true;
        }
    }

    // A finished map would close an open sheet, so the gear waits too
    private void OpenSettings()
    {
        // Once the winning move has started, the results are on their way
        if (session is null || session.IsWon || SheetOpen || waiting)
        {
            return;
        }
        DisarmNewMap();
        hintView.Clear();
        settings.Open();
        camera.InputEnabled = false;
    }

    private void Undo()
    {
        if (!Playing || SheetOpen || waiting)
        {
            return;
        }
        if (session.Undo() is not { } undone)
        {
            if (session.UndosLeft == 0 && !session.IsWon)
            {
                GD.Print("Undo: none left");
            }
            return;
        }
        StopSlide();
        DisarmNewMap();
        hintView.Clear();
        recorder?.Undo(ActiveMs);
        Feedback.Play(Sounds.Undo);
        player.Cell = session.Position;
        camera.Recentre(board.CellCentre(session.Position));
        RefreshMoves();
        RefreshUndo();
        var left = session.UndosLeft is { } count ? $" ({count} left)" : "";
        GD.Print($"Undo {undone}, back to {Format(session.Position)}{left}");
    }

    // A disabled button sends no Pressed, so a tap on the greyed Undo is caught here, for its "none left" log line
    private void OnGreyedUndoInput(InputEvent @event)
    {
        if (undoButton.Disabled && @event is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false })
        {
            Undo();
        }
    }

    private void Restart()
    {
        if (Playing && !SheetOpen && !waiting)
        {
            var moved = session.Moves > 0;
            RestartLevel();
            recorder?.Restart(ActiveMs);
            if (moved)
            {
                Feedback.Play(Sounds.Restart);
            }
        }
    }

    public void BeginWait()
    {
        waiting = true;
        waitFromResults = results.Visible;
        // Next was pressed. Cancel puts back a finished card
        results.EndCelebration();
    }

    public void ShowWait(double progress)
    {
        if (waitFromResults)
        {
            results.ShowMaking(progress);
            return;
        }
        if (!waitShowing)
        {
            waitShowing = true;
            newMapButton.ThemeTypeVariation = "RoundButtonMaking";
            newMapCaption.Text = "Making…";
            makingRing.Visible = true;
            foreach (var button in new[] { undoButton, undoCaption, restartButton, restartCaption })
            {
                button.Disabled = true;
            }
        }
        makingRing.Progress = progress;
    }

    // Also the start of every map, since a new map ends any wait
    public void EndWait()
    {
        waiting = false;
        waitShowing = false;
        results.EndMaking();
        makingRing.Visible = false;
        makingRing.Progress = 0;
        restartButton.Disabled = false;
        restartCaption.Disabled = false;
        DisarmNewMap();
        if (session is not null)
        {
            RefreshUndo();
        }
    }

    // A new visit to the same map, so a new play record
    private void Retry()
    {
        if (waiting)
        {
            return;
        }
        results.Hide();
        tutorialBlock.Modulate = Colors.White;
        camera.InputEnabled = true;
        RestartLevel();
        StartRecording();
    }

    private void RestartLevel()
    {
        session.Restart();
        StopSlide();
        DisarmNewMap();
        hintView.Clear();
        player.Cell = session.Position;
        camera.Recentre(board.CellCentre(session.Position));
        RefreshMoves();
        RefreshUndo();
        GD.Print("Restart");
    }

    private void Begin(PlayerSlide slide)
    {
        // Worked out first, so a throw leaves no half-started slide behind
        timeline = new MoveTimeline(slide, GameConfigFile.Current.Slide);
        instant = Motion.Reduced;
        cues = CuesFor(timeline);
        sliding = slide;
        elapsed = 0;
        eventsRun = 0;
        cuesRun = 0;
        // A route slide plays while the round button shows the map being made
        if (replay is null)
        {
            DisarmNewMap();
        }
        hintView.Clear();
        caught.Hide();
        recorder?.Move(slide.Direction, ActiveMs);
        ActiveTrail?.Begin(board.CellCentre(slide.From));
        camera.Follow(board.CellCentre(slide.From), board.CellCentre(slide.Runs[0].To), timeline.RunEnd(0));
        RefreshMoves();
        var through = "";
        for (var jump = 0; jump < timeline.Jumps; jump++)
        {
            through += $", through {Format(slide.Runs[jump].To)} to {Format(slide.Runs[jump + 1].From)}";
        }
        var won = slide.Wins ? ", won" : "";
        var trapped = slide.Trapped ? $", trapped, back to {Format(slide.To)}" : "";
        GD.Print($"Move {slide.Direction} to {Format(slide.Reached)}{through}{won}{trapped}");
    }

    private void StopSlide()
    {
        sliding = null;
        elapsed = 0;
        SetPlayerScale(1);
        caught.Hide();
        trail.Clear();
    }

    private void Finish()
    {
        // The best and the score first: play data is for tuning, and must never cost a player their result
        var finish = setup.RecordFinish?.Invoke(session.Moves);
        var card = setup.ScoreFinish?.Invoke(session.Moves);
        var paid = setup.PayFinish?.Invoke(session.Moves);
        var coins = finish?.Coins ?? card?.Coins ?? paid ?? 0;
        EndRecording(PlayOutcome.Won);
        // Transparent rather than hidden, so the board's inset, and the board, stay where they are
        tutorialBlock.Modulate = Colors.Transparent;
        settings.Close();
        camera.InputEnabled = false;
        results.ShowNext = setup.HasNext is not null;
        results.NextText = setup.NextText;
        results.ShowLeaderboard(setup.Leaderboard?.Invoke());
        results.ShowLibrary(setup.Library?.Invoke());
        if (setup.HasNext is not null)
        {
            results.HasNext = setup.HasNext();
        }
        results.NextNote = setup.NextNote?.Invoke();
        results.ShowCoins(coins);
        var earnedNote = coins > 0 ? $", {CoinWords.Earned(coins)}" : "";
        if (card is not null)
        {
            RefreshRunLine();
            results.ShowRun(session.Moves, par, card);
            GD.Print($"Results: {Plural(session.Moves, "move")}, par {par}, {card.ParLine}{earnedNote}");
            return;
        }
        var stars = setup.Stars;
        if (stars is null)
        {
            results.ShowPlain(session.Moves, par);
            GD.Print($"Results: {Plural(session.Moves, "move")}, par {par}{earnedNote}");
            return;
        }
        var earned = Stars.Earned(session.Moves, par, stars);
        results.ShowResults(session.Moves, par, earned, Stars.TwoStarLimit(par, stars), Stars.OneStarLimit(par, stars), finish);
        GD.Print($"Results: {Plural(session.Moves, "move")}, par {par}, {Plural(earned, "star")}{earnedNote}");
    }

    private void RefreshMoves()
    {
        var moves = $"{Plural(session.Moves, "move")} · par {par}";
        movesLabel.Text = setup.Detail is null ? moves : $"{setup.Detail} · {moves}";
    }

    private void RefreshRunLine()
    {
        runLabel.Visible = setup.RunLine is not null;
        if (setup.RunLine is { } line)
        {
            runLabel.Text = line();
        }
    }

    // No badge when undo is unlimited. With none left, Undo greys out until a restart.
    private void RefreshUndo()
    {
        var left = session.UndosLeft;
        undoBadge.Visible = left is not null;
        var empty = left == 0;
        undoButton.Disabled = empty;
        undoCaption.Disabled = empty;
        if (left is { } count)
        {
            undoCount.Text = count.ToString(CultureInfo.InvariantCulture);
            undoBadge.ThemeTypeVariation = empty ? "UndoBadgeEmpty" : "UndoBadge";
            undoCount.ThemeTypeVariation = empty ? "UndoBadgeTextEmpty" : "UndoBadgeText";
        }
    }

    // A tutorial's text sits below the top bar, so the board fits below the text
    private void UpdateInsets()
    {
        var top = tutorialBlock.Visible ? tutorialBlock.GetRect().End.Y : topBar.GetRect().End.Y;
        camera.SetInsets(top, hudRoot.Size.Y - bottomBar.Position.Y);
        band = new Rect2(0, top, hudRoot.Size.X, bottomBar.Position.Y - top);
        backdrop.SetEdges(topBar.GetRect().End.Y, bottomBar.Position.Y);
    }

    // Phones get the swipe wording and the ghost finger; desktop gets the keyboard wording
    private void ShowTutorial()
    {
        var tutorial = setup.Tutorial;
        tutorialBlock.Visible = tutorial is not null;
        tutorialBlock.Modulate = Colors.White;
        if (tutorial is null)
        {
            swipeHint.Direction = null;
            return;
        }
        var mobile = OS.HasFeature("mobile");
        var lines = mobile ? tutorial.Lines : tutorial.KeyboardLines;
        tutorialLine.Text = lines[0];
        tutorialDetail.Text = lines.Count > 1 ? lines[1] : "";
        tutorialDetail.Visible = lines.Count > 1;
        swipeHint.Direction = mobile ? tutorial.SwipeHint : null;
    }

    // Shown only before the first move; placed each frame, as zoom and pan move the board
    private void UpdateSwipeHint()
    {
        if (swipeHint.Direction is null)
        {
            return;
        }
        if (!Playing || session.Moves > 0)
        {
            swipeHint.Visible = false;
            return;
        }
        var boardBottom = (board.GetGlobalTransformWithCanvas() * new Vector2(0, board.Bounds.End.Y)).Y;
        swipeHint.Place(boardBottom, bottomBar.Position.Y);
    }

    // While the player stands still. A hint is the same ghost, so it shows alone
    private void UpdateLandings()
    {
        landings.Visible = setup?.Tutorial is { Landings: true }
            && Playing && sliding is null && !waiting && !hintView.Showing;
        if (landings.Visible)
        {
            landings.ShowFrom(session.Map, session.Position);
        }
    }

    // The game draws under Android's camera hole, so the bars move into the safe area. The results sheet stays
    // flush with the bottom edge, as its own padding already clears a gesture bar.
    private void ApplySafeArea()
    {
        var (top, bottom) = SafeArea.Insets(this);
        foreach (var bar in new[] { topBar, resultsTitleBar })
        {
            bar.OffsetTop = top;
            bar.OffsetBottom = top + bar.GetCombinedMinimumSize().Y;
        }
        bottomBar.OffsetBottom = -bottom;
        bottomBar.OffsetTop = -bottom - bottomBar.GetCombinedMinimumSize().Y;
        // Grows down to fit its text from the top bar's bottom edge
        tutorialBlock.OffsetTop = topBar.OffsetBottom;
        tutorialBlock.OffsetBottom = topBar.OffsetBottom;
        UpdateInsets();
    }

    private void SetClearColor()
    {
        RenderingServer.SetDefaultClearColor(board.Theme.Background);
        backdrop.Color = board.Theme.Background;
    }

    private static string Plural(int count, string noun) => count == 1 ? $"1 {noun}" : $"{count} {noun}s";

    private static string Format(Cell cell) => $"[{cell.Row}, {cell.Column}]";
}
