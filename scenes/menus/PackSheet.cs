using System;
using System.Linq;
using Godot;
using MergedCells.Core;

namespace MergedCells;

// One coin pack: how many coins, what buying it means, and Close beside Buy with Google's price. Buy opens Google's own
// sheet, which is the confirmation
public partial class PackSheet : EditorSheet
{
    private Label title;
    private Label problem;
    private Button action;
    private string id;

    public event Action<string> BuyPressed;

    public override void _Ready()
    {
        base._Ready();
        title = GetNode<Label>("Sheet/Column/Title");
        problem = GetNode<Label>("Sheet/Column/Problem");
        action = GetNode<Button>("Sheet/Column/Buttons/Action");
        GetNode<Label>("Sheet/Column/Terms").Text = PackWords.Terms;
        GetNode<Button>("Sheet/Column/Buttons/Close").Pressed += Close;
        action.Pressed += () =>
        {
            // EmitSignal and same-frame presses get past Disabled
            if (IsOpen && !action.Disabled)
            {
                BuyPressed?.Invoke(id);
            }
        };
    }

    public void Open(PackOffer offer, PackShelf shelf)
    {
        id = offer.Id;
        Fill(offer, shelf);
        Show();
    }

    // Google's answers arrive while it's open: a new price shows, and a pack no longer for sale closes it
    public void Follow(PackShelf shelf)
    {
        if (!IsOpen)
        {
            return;
        }
        if (shelf?.Offers.FirstOrDefault(offer => offer.Id == id) is { } offer)
        {
            Fill(offer, shelf);
        }
        else
        {
            Close();
        }
    }

    private void Fill(PackOffer offer, PackShelf shelf)
    {
        title.Text = PackWords.Amount(offer.Coins);
        action.Text = PackWords.Buy(offer.Price);
        action.Disabled = shelf.IsBuying || offer.State != PackOfferState.ForSale;
        problem.Text = offer.State == PackOfferState.Waiting ? PackWords.WaitingNotice : shelf.Problem ?? "";
        problem.Visible = problem.Text.Length > 0;
    }
}
