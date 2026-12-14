namespace MergedCells.Core.Tests;

public class ShopOffersTests
{
    private static readonly Cosmetics Catalogue = Cosmetics.Parse(Text());

    private static readonly ShopConfig Shop = new()
    {
        Prices = new Dictionary<string, int> { ["ember"] = 300, ["tide"] = 300, ["ring"] = 150, ["line"] = 150, ["ivy"] = 250, ["leafy"] = 250 },
    };

    private readonly SaveGame save = new();

    private static string Text()
    {
        const string palette =
            """{"background":"#e3f1ed","ink":"#235e56","card":"#ffffff","muted":"#3a7068","chart":"#3a7068","placeholder":"#e5eceb","disabled":"#8dafa9","pressed":"#497b74","new":"#349f8b","fills":["#f2f5f5","#e0e8e7","#cfdcda","#bdcfcc","#abc2bf"],"outline":"#235e56","end":"#235e56","wall":"#235e56","wallMiddle":"#a9c5c0","trap":"#235e56","teleporter":"#235e56","player":"#235e56"}""";
        static string Theme(string id, string name) => $$"""{"id":"{{id}}","name":"{{name}}","light":{{palette}},"dark":{{palette}}}""";
        static string Look(string id, string name) => $$"""{"id":"{{id}}","name":"{{name}}","side":0.56,"stroke":0.1,"corner":0.1,"filled":false,"turn":0}""";
        const string kinds =
            """ "trails":[{"id":"strip","name":"Strip","shape":"strip","width":null,"alpha":0.22},{"id":"line","name":"Line","shape":"line","width":0.14,"alpha":0.5}],"walls":[{"id":"rings","name":"Plain","style":"rings"},{"id":"ivy","name":"Ivy","style":"ivy"}],"backgrounds":[{"id":"plain","name":"Plain","pattern":"none"},{"id":"leafy","name":"Leaves","pattern":"leaves"}]""";
        return $$"""{"themes":[{{Theme("teal", "Teal")}},{{Theme("ember", "Ember")}},{{Theme("tide", "Tide")}}],"looks":[{{Look("square", "Square")}},{{Look("ring", "Ring")}}],{{kinds}}}""";
    }

    private IReadOnlyList<ShopOffer> Themes => ShopOffers.For(CosmeticKind.Theme, Catalogue, Shop, save);

    private void Own(string id, bool choose = false)
    {
        save.AddOwned(id);
        if (choose)
        {
            save.ChosenTheme = id;
        }
    }

    [Fact]
    public void Offers_follow_the_catalogue_order()
    {
        Assert.Equal(["teal", "ember", "tide"], Themes.Select(offer => offer.Id));
    }

    [Fact]
    public void Offers_carry_the_names()
    {
        Assert.Equal(["Teal", "Ember", "Tide"], Themes.Select(offer => offer.Name));
    }

    [Fact]
    public void Free_default_with_no_choice_is_in_use()
    {
        Assert.Equal(new ShopOffer("teal", "Teal", null, OfferState.InUse), Themes[0]);
    }

    [Fact]
    public void Free_default_not_chosen_is_free()
    {
        Own("ember", choose: true);

        Assert.Equal(OfferState.Free, Themes[0].State);
    }

    [Fact]
    public void Unowned_priced_item_is_for_sale_at_its_price()
    {
        Assert.Equal(new ShopOffer("ember", "Ember", 300, OfferState.ForSale), Themes[1]);
    }

    [Fact]
    public void Owned_item_not_chosen_is_owned()
    {
        Own("tide");

        Assert.Equal(OfferState.Owned, Themes[2].State);
    }

    [Fact]
    public void Chosen_item_is_in_use()
    {
        Own("tide", choose: true);

        Assert.Equal(OfferState.InUse, Themes[2].State);
    }

    [Fact]
    public void Unknown_chosen_theme_shows_the_default_in_use()
    {
        Own("retired-theme", choose: true);

        Assert.Equal((OfferState.InUse, OfferState.ForSale), (Themes[0].State, Themes[1].State));
    }

    [Fact]
    public void Looks_use_the_chosen_look()
    {
        save.AddOwned("ring");
        save.ChosenLook = "ring";

        Assert.Equal(
            [OfferState.Free, OfferState.InUse],
            ShopOffers.For(CosmeticKind.Look, Catalogue, Shop, save).Select(offer => offer.State));
    }

    [Fact]
    public void ShortBy_is_the_difference_when_short()
    {
        Assert.Equal(60L, ShopOffers.ShortBy(Themes[1], 240));
    }

    [Theory]
    [InlineData(300)]
    [InlineData(1240)]
    public void ShortBy_is_zero_when_affordable(long balance)
    {
        Assert.Equal(0L, ShopOffers.ShortBy(Themes[1], balance));
    }

    [Fact]
    public void ShortBy_is_zero_for_an_item_not_for_sale()
    {
        Assert.Equal(0L, ShopOffers.ShortBy(Themes[0], 0));
    }

    [Theory]
    [InlineData(CosmeticKind.Trail, "strip")]
    [InlineData(CosmeticKind.Walls, "rings")]
    [InlineData(CosmeticKind.Background, "plain")]
    public void Free_default_with_no_choice_is_in_use_for_each_kind(CosmeticKind kind, string id)
    {
        Assert.Equal((id, OfferState.InUse), ShopOffers.For(kind, Catalogue, Shop, save).Select(offer => (offer.Id, offer.State)).First());
    }

    [Fact]
    public void Unowned_trail_is_for_sale_at_its_price()
    {
        Assert.Equal(new ShopOffer("line", "Line", 150, OfferState.ForSale), ShopOffers.For(CosmeticKind.Trail, Catalogue, Shop, save)[1]);
    }

    [Fact]
    public void Owned_trail_not_chosen_is_owned()
    {
        save.AddOwned("line");

        Assert.Equal(OfferState.Owned, ShopOffers.For(CosmeticKind.Trail, Catalogue, Shop, save)[1].State);
    }

    [Fact]
    public void Chosen_background_is_in_use()
    {
        save.AddOwned("leafy");
        save.ChosenBackground = "leafy";

        Assert.Equal(
            [OfferState.Free, OfferState.InUse],
            ShopOffers.For(CosmeticKind.Background, Catalogue, Shop, save).Select(offer => offer.State));
    }

    [Theory]
    [InlineData(CosmeticKind.Theme)]
    [InlineData(CosmeticKind.Look)]
    [InlineData(CosmeticKind.Trail)]
    [InlineData(CosmeticKind.Walls)]
    [InlineData(CosmeticKind.Background)]
    public void Unknown_worn_id_of_each_kind_shows_the_default_in_use(CosmeticKind kind)
    {
        save.AddOwned("retired-item");
        save.Choose(kind, "retired-item");

        Assert.Equal(
            [OfferState.InUse, OfferState.ForSale],
            ShopOffers.For(kind, Catalogue, Shop, save).Take(2).Select(offer => offer.State));
    }

    [Theory]
    [InlineData(CosmeticKind.Theme, "Themes")]
    [InlineData(CosmeticKind.Look, "Player looks")]
    [InlineData(CosmeticKind.Trail, "Trails")]
    [InlineData(CosmeticKind.Walls, "Walls")]
    [InlineData(CosmeticKind.Background, "Backgrounds")]
    public void Section_names_follow_the_shop(CosmeticKind kind, string expected)
    {
        Assert.Equal(expected, ShopWords.Section(kind));
    }

    [Fact]
    public void Worn_is_the_offer_in_use()
    {
        Own("ember", choose: true);

        Assert.Equal("ember", ShopOffers.Worn(Themes).Id);
    }

    [Fact]
    public void Worn_is_the_free_default_with_no_choice()
    {
        Assert.Equal("teal", ShopOffers.Worn(Themes).Id);
    }

    [Fact]
    public void Kinds_are_in_section_order()
    {
        Assert.Equal(
            [CosmeticKind.Theme, CosmeticKind.Look, CosmeticKind.Trail, CosmeticKind.Walls, CosmeticKind.Background],
            ShopOffers.Kinds);
    }
}
