using System;
using Godot;
using MergedCells.Core;

namespace MergedCells;

// One more hint once the chapter's free ones are used up, for an ad or coins. It asks for its contents every frame, as an
// ad can become ready or be watched at any moment
public partial class HintSheet : EditorSheet
{
    private Label problem;
    private Button watch;
    private Label adLine;
    private Button buy;
    private Label coinsLine;
    private HintDeal deal;
    private HintOffer shown;

    // A hint was paid for, and the sheet has closed
    public event Action Paid;

    public override void _Ready()
    {
        base._Ready();
        GetNode<Label>("Sheet/Column/Title").Text = HintWords.Title;
        GetNode<Label>("Sheet/Column/Why").Text = HintWords.Why;
        problem = GetNode<Label>("Sheet/Column/Problem");
        watch = GetNode<Button>("Sheet/Column/Watch");
        adLine = GetNode<Label>("Sheet/Column/AdLine");
        buy = GetNode<Button>("Sheet/Column/Buy");
        coinsLine = GetNode<Label>("Sheet/Column/CoinsLine");
        GetNode<Button>("Sheet/Column/NotNow").Pressed += Close;
        // EmitSignal and same-frame presses get past Disabled
        watch.Pressed += () =>
        {
            if (IsOpen && !watch.Disabled)
            {
                deal.Watch();
            }
        };
        buy.Pressed += () =>
        {
            if (IsOpen && !buy.Disabled)
            {
                deal.Buy();
            }
        };
    }

    public void Open(HintDeal hintDeal)
    {
        deal = hintDeal;
        deal.Opened();
        Fill(deal.Offer());
        Show();
    }

    public override void _Process(double delta)
    {
        if (!IsOpen)
        {
            return;
        }
        var offer = deal.Offer();
        if (offer.Paid)
        {
            Close();
            Paid?.Invoke();
        }
        else if (offer != shown)
        {
            Fill(offer);
        }
    }

    private void Fill(HintOffer offer)
    {
        shown = offer;
        problem.Text = offer.Problem ?? "";
        problem.Visible = offer.Problem is not null;
        watch.Text = offer.AdButton ?? "";
        watch.Visible = offer.AdButton is not null;
        watch.Disabled = !offer.CanWatch;
        adLine.Text = offer.AdLine ?? "";
        adLine.Visible = offer.AdLine is not null;
        buy.Text = offer.CoinsButton;
        buy.Disabled = !offer.CanBuy;
        coinsLine.Text = offer.CoinsLine;
    }
}
