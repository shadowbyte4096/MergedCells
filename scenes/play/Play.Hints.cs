using System.Collections.Generic;
using System.Globalization;
using Godot;
using MergedCells.Core;

namespace MergedCells;

// The Hint button: the best move from where the player stands, shown as a ghost slide until the player moves. At 0 hints left it
// offers one more
public partial class Play
{
    private Control hint;
    private Button hintButton;
    private Button hintCaption;
    private Label hintCount;
    private HintView hintView;
    private HintSheet hintSheet;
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
        hintCount = GetNode<Label>("Hud/Root/BottomBar/Row/Hint/HintButton/Badge/Count");
        hintButton.Pressed += ShowHint;
        hintCaption.Pressed += ShowHint;
        hintSheet = GetNode<HintSheet>("Hud/Root/HintSheet");
        hintSheet.Closed += OnSheetClosed;
        hintSheet.Paid += ShowHint;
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
        if (setup?.Hints is not { } hints || !Playing || SheetOpen || waiting || sliding is not null || hintView.Showing)
        {
            return;
        }
        var from = session.Position;
        // Before anything is offered, so nobody pays where there's no way on
        if (guide.BestMove(from) is not { } move)
        {
            GD.Print($"Hint: no way to the end from {Format(from)}");
            return;
        }
        var paid = paidSquares.Contains(from);
        if (!paid && hints.Left() == 0)
        {
            OfferHint(hints.Deal);
            return;
        }
        if (!paid && !hints.Use())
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

    private void OfferHint(HintDeal deal)
    {
        GD.Print("Hint: none left, offering one");
        DisarmNewMap();
        hintSheet.Open(deal);
        camera.InputEnabled = false;
    }

    // With none left, the badge's "+" says there's more to be had
    private void RefreshHints()
    {
        if (setup.Hints is { } hints)
        {
            var left = hints.Left();
            hintCount.Text = left == 0 ? "+" : left.ToString(CultureInfo.InvariantCulture);
        }
    }
}
