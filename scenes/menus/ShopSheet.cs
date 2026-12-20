using System;
using Godot;
using MergedCells.Core;

namespace MergedCells;

// One shop item: its name, a big preview on the real board, one line and Close beside its action (Buy, Use, or a greyed
// In use). Opening it was the confirmation, so Buy buys at once
public partial class ShopSheet : EditorSheet
{
    private Label title;
    private BoardPreview preview;
    private Label line;
    private Button action;
    private ShopOffer offer;

    public event Action<ShopOffer> ActionPressed;

    internal PreviewTiles Tiles { set => preview.Tiles = value; }

    public override void _Ready()
    {
        base._Ready();
        title = GetNode<Label>("Sheet/Column/Title");
        preview = GetNode<BoardPreview>("Sheet/Column/Preview");
        line = GetNode<Label>("Sheet/Column/Line");
        action = GetNode<Button>("Sheet/Column/Buttons/Action");
        GetNode<Button>("Sheet/Column/Buttons/Close").Pressed += Close;
        action.Pressed += () =>
        {
            // EmitSignal and same-frame presses get past Disabled
            if (IsOpen && !action.Disabled)
            {
                ActionPressed?.Invoke(offer);
            }
        };
    }

    public void Open(ShopOffer shown, long balance, SheetPreview board)
    {
        offer = shown;
        title.Text = shown.Name;
        ShowBalance(balance);
        Show();
        preview.ShowBoard(board);
    }

    // Also when coins arrive while the sheet is open
    public void ShowBalance(long balance)
    {
        var shortBy = ShopOffers.ShortBy(offer, balance);
        (line.Text, action.Text, action.Disabled) = offer.State switch
        {
            OfferState.ForSale when shortBy > 0 => (ShopWords.Short(shortBy), ShopWords.Buy(offer.Price ?? 0), true),
            OfferState.ForSale => (ShopWords.Balance(balance), ShopWords.Buy(offer.Price ?? 0), false),
            OfferState.Owned => (ShopWords.Owned, ShopWords.Use, false),
            OfferState.Free => (ShopWords.Free, ShopWords.Use, false),
            _ => (ShopWords.InUse, ShopWords.InUse, true),
        };
    }

    // A theme or appearance change while the sheet is open: the preview follows
    public void Restyle(SheetPreview board)
    {
        if (IsOpen)
        {
            preview.ShowBoard(board);
        }
    }
}
