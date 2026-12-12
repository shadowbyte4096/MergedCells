using System.Collections.Generic;
using System.Linq;
using Godot;
using MergedCells.Core;

namespace MergedCells;

// Everything the player wears, handed to every screen, the shop that changes it, and the "Background in the gaps" setting
public partial class Main
{
    private AppLooks wornLooks;

    [Export] public PackedScene ShopScene { get; set; }

    public void ShowShop() => Swap(() =>
    {
        var shop = Open<ShopScreen>(ShopScene);
        shop.BackPressed += ShowModeSelect;
        shop.BuyPressed += id => Buy(shop, id);
        shop.UsePressed += id => Use(shop, id);
        var save = SaveGameFile.Current;
        shop.Open(CosmeticsFile.Current, Offers(save), save.Coins, save.BackgroundInGaps);
        WirePacks(shop);
        back = ShowModeSelect;
    });

    // Every section's rows, from the catalogue, the prices and the save
    private static IReadOnlyDictionary<CosmeticKind, IReadOnlyList<ShopOffer>> Offers(SaveGame save) =>
        ShopOffers.Kinds.ToDictionary(kind => kind, kind => ShopOffers.For(kind, CosmeticsFile.Current, GameConfigFile.Current.Shop, save));

    // From the save; an ID this build doesn't have (a retired item) wears the default
    private void WearCosmetics()
    {
        var catalogue = CosmeticsFile.Current;
        var save = SaveGameFile.Current;
        var choice = new CosmeticChoice(
            catalogue.ThemeFor(save.ChosenTheme),
            catalogue.LookFor(save.ChosenLook),
            catalogue.TrailFor(save.ChosenTrail),
            catalogue.WallsFor(save.ChosenWalls),
            catalogue.BackgroundFor(save.ChosenBackground),
            save.BackgroundInGaps);
        wornLooks = CosmeticLooks.For(choice);
        GD.Print($"Wearing: {choice.Theme.Id}, {choice.Look.Id}, {choice.Trail.Id}, {choice.Walls.Id}, {choice.Background.Id}, "
            + $"gaps {(choice.InGaps ? "on" : "off")}");
    }

    // The settings sheet's "Background in the gaps": a board on screen redraws at once, its camera left where it is
    private void OnBackgroundInGapsChosen(bool on)
    {
        SaveGameFile.Current.BackgroundInGaps = on;
        SaveGameFile.Save();
        GD.Print($"Setting: background in the gaps {(on ? "on" : "off")}");
        WearCosmetics();
        if (screen is IScreen current)
        {
            current.Looks = wornLooks;
        }
        if (screen is Play play)
        {
            play.Restyle();
        }
    }

    // A second press of Buy in the same frame finds the item owned, so the wallet refuses it and nothing is spent twice
    private void Buy(ShopScreen shop, string id)
    {
        if (GameConfigFile.Current.Shop.PriceOf(id) is not { } price || !Wallet.Buy(id, price))
        {
            return;
        }
        Choose(id);
        SaveGameFile.Save();
        GD.Print($"Shop: bought {id} for {CoinWords.Balance(price)} ({CoinWords.Balance(Wallet.Balance)} left)");
        Feedback.Play(Sounds.Coins);
        Rewear(shop);
    }

    private void Use(ShopScreen shop, string id)
    {
        var catalogue = CosmeticsFile.Current;
        if (!catalogue.IsFree(id) && !SaveGameFile.Current.Owned.Contains(id))
        {
            return;
        }
        Choose(id);
        SaveGameFile.Save();
        GD.Print($"Shop: using {id}");
        Rewear(shop);
    }

    // The save names a free default as null
    private static void Choose(string id)
    {
        var catalogue = CosmeticsFile.Current;
        if (catalogue.KindOf(id) is { } kind)
        {
            SaveGameFile.Current.Choose(kind, catalogue.IsFree(id) ? null : id);
        }
    }

    private void Rewear(ShopScreen shop)
    {
        WearCosmetics();
        shop.Looks = wornLooks;
        var save = SaveGameFile.Current;
        shop.Refresh(Offers(save), save.Coins);
    }
}
