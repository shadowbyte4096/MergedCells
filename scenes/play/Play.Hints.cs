using System.Collections.Generic;
using System.Globalization;
using Godot;
using MergedCells.Core;

namespace MergedCells;

// The Hint button: the best move from where the player stands, shown as a ghost slide until the player moves
public partial class Play
{
    private Control hint;
    private Button hintButton;
    private Button hintCaption;
    private PanelContainer hintBadge;
    private Label hintCount;
    private HintView hintView;
    // Built when a map with hints starts, so a press never waits on a search
    private RouteGuide guide;
    // Squares a hint was paid for on this map: showing it there again is free, as the ghost clears at Undo, Restart and the sheet
    private readonly HashSet<Cell> paidSquares = [];

    private void ReadyHints()
    {
        hintView = board.GetNode<HintView>("Hint");
        hint = GetNode<Control>("Hud/Root/BottomBar/Row/Hint");
        hintButton = GetNode<Button>("Hud/Root/BottomBar/Row/Hint/HintButton");
        hintCaption = GetNode<Button>("Hud/Root/BottomBar/Row/Hint/Caption");
        hintBadge = GetNode<PanelContainer>("Hud/Root/BottomBar/Row/Hint/HintButton/Badge");
        hintCount = GetNode<Label>("Hud/Root/BottomBar/Row/Hint/HintButton/Badge/Count");
        hintButton.Pressed += ShowHint;
        hintCaption.Pressed += ShowHint;
        hintButton.GuiInput += OnGreyedHintInput;
        hintCaption.GuiInput += OnGreyedHintInput;
    }

    private void StartHints()
    {
        hint.Visible = setup.Hints is not null;
        guide = setup.Hints is null ? null : RouteGuide.Of(session.Map);
        paidSquares.Clear();
        hintView.Clear();
        RefreshHints();
    }

    private void ShowHint()
    {
        if (setup?.Hints is not { } hints || !Playing || settings.IsOpen || waiting || sliding is not null || hintView.Showing)
        {
            return;
        }
        var from = session.Position;
        var paid = paidSquares.Contains(from);
        if (!paid && hints.Left() == 0)
        {
            GD.Print("Hint: none left");
            return;
        }
        if (guide.BestMove(from) is not { } move || (!paid && !hints.Use()))
        {
            return;
        }
        paidSquares.Add(from);
        recorder?.Hint(ActiveMs);
        var trace = session.Map.Trace(from, move);
        hintView.ShowMove(new PlayerSlide(move, trace.Runs, trace.Result.Stop, trace.Result.ReachedEnd));
        RefreshHints();
        GD.Print(paid ? $"Hint: {move} from {Format(from)} again" : $"Hint: {move} from {Format(from)} ({hints.Left()} left)");
    }

    // A disabled button sends no Pressed, so a tap on the greyed Hint is caught here, for its "none left" log line
    private void OnGreyedHintInput(InputEvent @event)
    {
        if (hintButton.Disabled && @event is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false })
        {
            ShowHint();
        }
    }

    // With none left for the chapter, Hint greys out with a 0 badge
    private void RefreshHints()
    {
        if (setup.Hints is not { } hints)
        {
            return;
        }
        var left = hints.Left();
        var empty = left == 0;
        hintButton.Disabled = empty;
        hintCaption.Disabled = empty;
        hintCount.Text = left.ToString(CultureInfo.InvariantCulture);
        hintBadge.ThemeTypeVariation = empty ? "UndoBadgeEmpty" : "UndoBadge";
        hintCount.ThemeTypeVariation = empty ? "UndoBadgeTextEmpty" : "UndoBadgeText";
    }
}
