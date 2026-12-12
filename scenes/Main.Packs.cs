using Godot;
using MergedCells.Core;

namespace MergedCells;

// Coin packs bought through Google Play. Off everywhere but Android, where the shop then shows no section for them
public partial class Main
{
    private static PackStore packs;

    private void StartPacks()
    {
        if (!PackLink.IsAvailable)
        {
            GD.Print("Packs: off (no Google Play billing)");
            return;
        }
        // Coins that can't be kept mustn't be sold
        if (!SaveGameFile.CanWrite)
        {
            GD.Print("Packs: off (the save can't be written)");
            return;
        }
        packs = new PackStore(GameConfigFile.Current.CoinPacks, Wallet, SaveGameFile.Save, line => GD.Print($"Packs: {line}"));
        packs.Changed += OnPacksChanged;
        // On any screen, as a slow payment can clear anywhere
        packs.Delivered += _ => Feedback.Play(Sounds.Coins);
        var link = new PackLink { Name = "PackLink" };
        AddChild(link);
        link.Start(packs);
        GD.Print("Packs: on");
        WakePacks();
    }

    private static void WakePacks() => packs?.Wake();

    private static void WirePacks(ShopScreen shop)
    {
        if (packs is null)
        {
            return;
        }
        shop.BuyPackPressed += packs.Buy;
        shop.RestorePressed += packs.Restore;
        shop.PackOpened += packs.NoticeSeen;
        shop.TreeExited += packs.NoticeSeen;
        shop.ShowPacks(packs.Shelf, Wallet.Balance);
        WakePacks();
    }

    // A slow payment can clear on any screen; only the two that show the balance or the packs have anything to change
    private void OnPacksChanged()
    {
        // A screen on its way out still hears the notice it showed being cleared
        if (screen is not { } current || !current.IsInsideTree())
        {
            return;
        }
        switch (current)
        {
            case ShopScreen shop:
                shop.ShowPacks(packs.Shelf, Wallet.Balance);
                break;
            case ModeSelect menu:
                menu.ShowCoins(Wallet.Balance);
                break;
        }
    }
}
