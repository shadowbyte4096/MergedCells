using AutoFixture;
using AutoFixture.Xunit3;

namespace MergedCells.Core.Tests;

public class PackStoreTests
{
    private const string Small = "coins_small";
    private const string Large = "coins_large";

    // Google's code for a lost network, standing for any failure the rules don't name
    private const int NetworkError = 12;

    private static readonly Fixture Fixture = new();

    private static readonly int SmallCoins = Fixture.Create<byte>() + 1;

    private static readonly CoinPacksConfig Config = new()
    {
        Packs = [new CoinPack { Id = Small, Coins = SmallCoins }, new CoinPack { Id = Large, Coins = SmallCoins * 5 }],
    };

    private static readonly Dictionary<string, string> Prices = new() { [Small] = "£0.99", [Large] = "£3.99" };

    private static PackPurchase Paid(string token, string product = Small, int quantity = 1) =>
        new(token, [product], PackPaymentState.Paid, quantity);

    private static PackPurchase Pending(string token, string product = Small) =>
        new(token, [product], PackPaymentState.Pending, 1);

    // A store over a real save and wallet, with every save write and request in one list, so their order shows
    private sealed class Rig
    {
        private static readonly CoinsConfig Coins = new() { PerStar = 10, Daily = 20, PerPar = 1, PercentPerScore = 5, MinPerMap = 0 };

        public Rig()
        {
            Store = new PackStore(
                Config,
                new Wallet(Save, Coins),
                () =>
                {
                    Steps.Add("write");
                    return Writable;
                },
                Log.Add);
            Store.Delivered += Delivered.Add;
            Store.Changed += () => Changes++;
        }

        public SaveGame Save { get; } = new();

        public PackStore Store { get; }

        public bool Writable { get; set; } = true;

        public List<string> Steps { get; } = [];

        public List<long> Delivered { get; } = [];

        public List<string> Log { get; } = [];

        public int Changes { get; private set; }

        public string[] Asked()
        {
            var asked = new List<string>();
            while (Store.Next() is { } request)
            {
                asked.Add(request switch
                {
                    PackRequest.Connect => "connect",
                    PackRequest.ReadPrices prices => "prices " + string.Join(",", prices.Ids),
                    PackRequest.ReadPurchases => "purchases",
                    PackRequest.Buy buy => "buy " + buy.Id,
                    PackRequest.Consume consume => "consume " + consume.Token,
                    _ => throw new InvalidOperationException($"Unknown request {request}."),
                });
            }
            Steps.AddRange(asked);
            return [.. asked];
        }

        public PackOffer Offer(string id) => Store.Shelf.Offers.Single(offer => offer.Id == id);

        // Connected, with both prices read and no purchases outstanding
        public static Rig Ready()
        {
            var rig = new Rig();
            rig.Store.Wake();
            rig.Store.Connected();
            rig.Store.PricesRead(BillingCode.Ok, Prices);
            rig.Store.PurchasesRead(BillingCode.Ok, []);
            rig.Asked();
            rig.Steps.Clear();
            return rig;
        }
    }

    private readonly Rig rig = Rig.Ready();

    // Asking

    [Fact]
    public void Nothing_is_asked_before_the_first_wake()
    {
        Assert.Empty(new Rig().Asked());
    }

    [Fact]
    public void First_wake_connects()
    {
        var fresh = new Rig();
        fresh.Store.Wake();

        Assert.Equal(["connect"], fresh.Asked());
    }

    // The answer to connecting can be lost for good, and Google's library refuses a try that overlaps another
    [Fact]
    public void Wake_while_connecting_connects_again()
    {
        var fresh = new Rig();
        fresh.Store.Wake();
        fresh.Asked();

        fresh.Store.Wake();

        Assert.Equal(["connect"], fresh.Asked());
    }

    [Fact]
    public void Wakes_before_the_first_request_is_sent_connect_once()
    {
        var fresh = new Rig();

        fresh.Store.Wake();
        fresh.Store.Wake();

        Assert.Equal(["connect"], fresh.Asked());
    }

    [Fact]
    public void Connection_lost_while_connecting_is_offline()
    {
        var fresh = new Rig();
        fresh.Store.Wake();

        fresh.Store.ConnectionLost();

        Assert.Equal(PackShelfState.Offline, fresh.Store.Shelf.State);
    }

    [Fact]
    public void Connection_lost_later_connects_again_at_the_next_wake()
    {
        rig.Store.ConnectionLost();

        rig.Store.Wake();

        Assert.Equal(["connect"], rig.Asked());
    }

    [Fact]
    public void Connection_lost_while_restoring_says_so_beside_the_prices()
    {
        rig.Store.Restore();

        rig.Store.ConnectionLost();

        Assert.Equal(PackWords.CannotReach, rig.Store.Shelf.Notice);
    }

    [Fact]
    public void Connected_reads_prices_and_purchases()
    {
        var fresh = new Rig();
        fresh.Store.Wake();
        fresh.Asked();

        fresh.Store.Connected();

        Assert.Equal([$"prices {Small},{Large}", "purchases"], fresh.Asked());
    }

    // Google's library reconnects by itself and says "connected" each time
    [Fact]
    public void Connected_twice_reads_each_once()
    {
        var fresh = new Rig();
        fresh.Store.Wake();
        fresh.Asked();

        fresh.Store.Connected();
        fresh.Store.Connected();

        Assert.Equal([$"prices {Small},{Large}", "purchases"], fresh.Asked());
    }

    // Prices too: the game can stay in memory for days, and Google sells at the price it last gave
    [Fact]
    public void Wake_when_connected_reads_prices_and_purchases()
    {
        rig.Store.Wake();

        Assert.Equal([$"prices {Small},{Large}", "purchases"], rig.Asked());
    }

    [Fact]
    public void Wake_keeps_the_prices_on_show_until_the_new_ones_come()
    {
        rig.Store.Wake();

        Assert.Equal(("£0.99", "£3.99"), (rig.Offer(Small).Price, rig.Offer(Large).Price));
    }

    [Fact]
    public void Wake_after_a_failed_connection_connects_again()
    {
        var fresh = new Rig();
        fresh.Store.Wake();
        fresh.Asked();
        fresh.Store.ConnectFailed(NetworkError);

        fresh.Store.Wake();

        Assert.Equal(["connect"], fresh.Asked());
    }

    [Fact]
    public void Lost_connection_connects_again_at_the_next_wake()
    {
        rig.Store.PurchasesRead(BillingCode.Disconnected, []);

        rig.Store.Wake();

        Assert.Equal(["connect"], rig.Asked());
    }

    // Delivering

    [Theory]
    [AutoData]
    public void Paid_purchase_is_written_then_consumed(string token)
    {
        rig.Store.PurchasesUpdated(BillingCode.Ok, [Paid(token)]);
        rig.Asked();

        Assert.Equal(["write", $"consume {token}"], rig.Steps);
    }

    [Theory]
    [AutoData]
    public void Paid_purchase_adds_the_pack_s_coins(string token)
    {
        rig.Store.PurchasesUpdated(BillingCode.Ok, [Paid(token)]);

        Assert.Equal((long)SmallCoins, rig.Save.Coins);
    }

    [Theory]
    [AutoData]
    public void Purchase_found_at_a_read_adds_the_pack_s_coins(string token)
    {
        rig.Store.PurchasesRead(BillingCode.Ok, [Paid(token)]);

        Assert.Equal((long)SmallCoins, rig.Save.Coins);
    }

    [Theory]
    [AutoData]
    public void Failed_write_leaves_the_balance(string token)
    {
        rig.Writable = false;

        rig.Store.PurchasesUpdated(BillingCode.Ok, [Paid(token)]);

        Assert.Equal(0L, rig.Save.Coins);
    }

    [Theory]
    [AutoData]
    public void Failed_write_records_no_token(string token)
    {
        rig.Writable = false;

        rig.Store.PurchasesUpdated(BillingCode.Ok, [Paid(token)]);

        Assert.Empty(rig.Save.DeliveredPacks);
    }

    [Theory]
    [AutoData]
    public void Failed_write_asks_for_no_consume(string token)
    {
        rig.Writable = false;

        rig.Store.PurchasesUpdated(BillingCode.Ok, [Paid(token)]);

        Assert.Empty(rig.Asked());
    }

    [Theory]
    [AutoData]
    public void Failed_write_is_delivered_at_the_next_read(string token)
    {
        rig.Writable = false;
        rig.Store.PurchasesUpdated(BillingCode.Ok, [Paid(token)]);
        rig.Writable = true;

        rig.Store.PurchasesRead(BillingCode.Ok, [Paid(token)]);

        Assert.Equal((SmallCoins, $"consume {token}"), (rig.Save.Coins, Assert.Single(rig.Asked())));
    }

    // The game stopped after the save was written and before Google heard
    [Theory]
    [AutoData]
    public void Recorded_token_is_consumed_without_paying(string token)
    {
        rig.Save.AddDeliveredPack(token);

        rig.Store.PurchasesRead(BillingCode.Ok, [Paid(token)]);

        Assert.Equal((0L, $"consume {token}"), (rig.Save.Coins, Assert.Single(rig.Asked())));
    }

    [Theory]
    [AutoData]
    public void Purchase_reported_twice_pays_once(string token)
    {
        rig.Store.PurchasesUpdated(BillingCode.Ok, [Paid(token)]);
        rig.Store.PurchasesRead(BillingCode.Ok, [Paid(token)]);

        Assert.Equal((long)SmallCoins, rig.Save.Coins);
    }

    [Theory]
    [AutoData]
    public void Consume_under_way_is_not_asked_twice(string token)
    {
        rig.Store.PurchasesUpdated(BillingCode.Ok, [Paid(token)]);
        rig.Store.PurchasesRead(BillingCode.Ok, [Paid(token)]);

        Assert.Equal([$"consume {token}"], rig.Asked());
    }

    [Theory]
    [AutoData]
    public void Failed_consume_is_asked_again_at_the_next_read(string token)
    {
        rig.Store.PurchasesUpdated(BillingCode.Ok, [Paid(token)]);
        rig.Asked();
        rig.Store.Consumed(NetworkError, token);

        rig.Store.PurchasesRead(BillingCode.Ok, [Paid(token)]);

        Assert.Equal([$"consume {token}"], rig.Asked());
    }

    [Theory]
    [AutoData]
    public void The_same_pack_bought_again_pays_again(string first, string second)
    {
        rig.Store.PurchasesUpdated(BillingCode.Ok, [Paid(first)]);
        rig.Store.Consumed(BillingCode.Ok, first);

        rig.Store.PurchasesUpdated(BillingCode.Ok, [Paid(second)]);

        Assert.Equal(SmallCoins * 2L, rig.Save.Coins);
    }

    [Theory]
    [AutoData]
    public void Quantity_multiplies_the_coins(string token, byte quantity)
    {
        rig.Store.PurchasesUpdated(BillingCode.Ok, [Paid(token, quantity: quantity + 1)]);

        Assert.Equal(SmallCoins * (quantity + 1L), rig.Save.Coins);
    }

    [Theory]
    [AutoData]
    public void Unknown_product_is_not_consumed(string token)
    {
        rig.Store.PurchasesUpdated(BillingCode.Ok, [Paid(token, "coins_retired")]);

        Assert.Empty(rig.Asked());
    }

    [Theory]
    [AutoData]
    public void Unknown_product_records_no_token(string token)
    {
        rig.Store.PurchasesUpdated(BillingCode.Ok, [Paid(token, "coins_retired")]);

        Assert.Empty(rig.Save.DeliveredPacks);
    }

    [Theory]
    [AutoData]
    public void Purchase_naming_no_product_is_left_alone(string token)
    {
        rig.Store.PurchasesRead(BillingCode.Ok, [new PackPurchase(token, [], PackPaymentState.Paid, 1)]);

        Assert.Equal((0, 0), (rig.Save.DeliveredPacks.Count, rig.Asked().Length));
    }

    // Without its receipt code a pack can't be told from one already added
    [Fact]
    public void Purchase_without_a_token_is_left_alone()
    {
        rig.Store.PurchasesRead(BillingCode.Ok, [Paid("")]);

        Assert.Equal((0L, 0), (rig.Save.Coins, rig.Asked().Length));
    }

    [Theory]
    [AutoData]
    public void Purchase_in_an_unknown_state_is_left_alone(string token)
    {
        rig.Store.PurchasesRead(BillingCode.Ok, [new PackPurchase(token, [Small], PackPaymentState.Unknown, 1)]);

        Assert.Equal((0L, 0), (rig.Save.Coins, rig.Asked().Length));
    }

    [Theory]
    [AutoData]
    public void Delivered_says_how_many_coins_arrived(string first, string second)
    {
        rig.Store.PurchasesRead(BillingCode.Ok, [Paid(first), Paid(second, Large)]);

        Assert.Equal([SmallCoins * 6L], rig.Delivered);
    }

    // A receipt code is as good as the purchase to anyone who reads it in a shared log
    [Theory]
    [AutoData]
    public void Log_never_holds_a_token(string token)
    {
        rig.Store.PurchasesUpdated(BillingCode.Ok, [Paid(token), Paid(token + "2", "coins_retired")]);
        rig.Store.Consumed(NetworkError, token);

        Assert.DoesNotContain(rig.Log, line => line.Contains(token, StringComparison.Ordinal));
    }

    // Waiting for a payment

    [Theory]
    [AutoData]
    public void Pending_purchase_pays_nothing(string token)
    {
        rig.Store.PurchasesUpdated(BillingCode.Ok, [Pending(token)]);

        Assert.Equal(0L, rig.Save.Coins);
    }

    [Theory]
    [AutoData]
    public void Pending_purchase_is_not_consumed(string token)
    {
        rig.Store.PurchasesUpdated(BillingCode.Ok, [Pending(token)]);

        Assert.Empty(rig.Asked());
    }

    [Theory]
    [AutoData]
    public void Pending_purchase_shows_as_waiting(string token)
    {
        rig.Store.PurchasesUpdated(BillingCode.Ok, [Pending(token)]);

        Assert.Equal((PackOfferState.Waiting, PackOfferState.ForSale), (rig.Offer(Small).State, rig.Offer(Large).State));
    }

    [Theory]
    [AutoData]
    public void Pending_purchase_says_when_the_coins_arrive(string token)
    {
        rig.Store.PurchasesUpdated(BillingCode.Ok, [Pending(token)]);

        Assert.Equal(PackWords.WaitingNotice, rig.Store.Shelf.Notice);
    }

    [Theory]
    [AutoData]
    public void Pending_purchase_pays_once_paid(string token)
    {
        rig.Store.PurchasesUpdated(BillingCode.Ok, [Pending(token)]);

        rig.Store.PurchasesRead(BillingCode.Ok, [Paid(token)]);

        Assert.Equal((SmallCoins, PackOfferState.ForSale), (rig.Save.Coins, rig.Offer(Small).State));
    }

    [Theory]
    [AutoData]
    public void Pending_purchase_that_disappears_is_for_sale_again(string token)
    {
        rig.Store.PurchasesUpdated(BillingCode.Ok, [Pending(token)]);

        rig.Store.PurchasesRead(BillingCode.Ok, []);

        Assert.Equal(PackOfferState.ForSale, rig.Offer(Small).State);
    }

    [Theory]
    [AutoData]
    public void Failed_read_keeps_a_pack_waiting(string token)
    {
        rig.Store.PurchasesUpdated(BillingCode.Ok, [Pending(token)]);

        rig.Store.PurchasesRead(NetworkError, []);

        Assert.Equal(PackOfferState.Waiting, rig.Offer(Small).State);
    }

    // Buying

    [Fact]
    public void Buy_asks_google_for_the_pack()
    {
        rig.Store.Buy(Small);

        Assert.Equal([$"buy {Small}"], rig.Asked());
    }

    [Fact]
    public void Buy_shows_the_pack_as_being_bought()
    {
        rig.Store.Buy(Small);

        Assert.Equal((true, PackOfferState.Buying), (rig.Store.Shelf.IsBuying, rig.Offer(Small).State));
    }

    [Fact]
    public void Buy_while_buying_asks_nothing()
    {
        rig.Store.Buy(Small);
        rig.Asked();

        rig.Store.Buy(Large);

        Assert.Empty(rig.Asked());
    }

    [Theory]
    [AutoData]
    public void Buy_of_a_waiting_pack_asks_nothing(string token)
    {
        rig.Store.PurchasesUpdated(BillingCode.Ok, [Pending(token)]);

        rig.Store.Buy(Small);

        Assert.Empty(rig.Asked());
    }

    [Fact]
    public void Buy_of_a_pack_without_a_price_asks_nothing()
    {
        var fresh = new Rig();
        fresh.Store.Wake();
        fresh.Store.Connected();
        fresh.Store.PricesRead(BillingCode.Ok, new Dictionary<string, string> { [Small] = "£0.99" });
        fresh.Asked();

        fresh.Store.Buy(Large);

        Assert.Empty(fresh.Asked());
    }

    [Theory]
    [InlineData(BillingCode.Ok)]
    [InlineData(BillingCode.Cancelled)]
    [InlineData(BillingCode.AlreadyOwned)]
    [InlineData(NetworkError)]
    public void Every_answer_ends_buying(int code)
    {
        rig.Store.Buy(Small);

        rig.Store.PurchasesUpdated(code, []);

        Assert.False(rig.Store.Shelf.IsBuying);
    }

    // Google's reply can be lost; the check on returning to the game stands in for it
    [Fact]
    public void Purchases_read_ends_buying()
    {
        rig.Store.Buy(Small);

        rig.Store.PurchasesRead(BillingCode.Ok, []);

        Assert.False(rig.Store.Shelf.IsBuying);
    }

    [Fact]
    public void Cancelled_buy_shows_no_problem()
    {
        rig.Store.Buy(Small);

        rig.Store.PurchasesUpdated(BillingCode.Cancelled, []);

        Assert.Null(rig.Store.Shelf.Problem);
    }

    [Fact]
    public void Failed_buy_shows_the_problem()
    {
        rig.Store.Buy(Small);

        rig.Store.PurchasesUpdated(NetworkError, []);

        Assert.Equal(PackWords.Failed, rig.Store.Shelf.Problem);
    }

    [Fact]
    public void Refused_buy_shows_the_problem()
    {
        rig.Store.Buy(Small);

        rig.Store.BuyRefused(NetworkError);

        Assert.Equal((PackWords.Failed, false), (rig.Store.Shelf.Problem, rig.Store.Shelf.IsBuying));
    }

    [Fact]
    public void Buying_again_clears_the_problem()
    {
        rig.Store.Buy(Small);
        rig.Store.BuyRefused(NetworkError);

        rig.Store.Buy(Small);

        Assert.Null(rig.Store.Shelf.Problem);
    }

    // A pack Google still holds was paid for and never arrived
    [Fact]
    public void Already_owned_reads_purchases()
    {
        rig.Store.Buy(Small);
        rig.Asked();

        rig.Store.PurchasesUpdated(BillingCode.AlreadyOwned, []);

        Assert.Equal(["purchases"], rig.Asked());
    }

    [Theory]
    [AutoData]
    public void Bought_pack_says_what_was_added(string token)
    {
        rig.Store.Buy(Small);

        rig.Store.PurchasesUpdated(BillingCode.Ok, [Paid(token)]);

        Assert.Equal(PackWords.Added(SmallCoins), rig.Store.Shelf.Notice);
    }

    [Theory]
    [AutoData]
    public void Failed_write_says_the_coins_were_not_saved(string token)
    {
        rig.Writable = false;

        rig.Store.PurchasesUpdated(BillingCode.Ok, [Paid(token)]);

        Assert.Equal(PackWords.NotSaved, rig.Store.Shelf.Notice);
    }

    // Restoring

    [Fact]
    public void Restore_reads_purchases()
    {
        rig.Store.Restore();

        Assert.Contains("purchases", rig.Asked());
    }

    [Theory]
    [AutoData]
    public void Restore_that_finds_a_pack_says_what_was_added(string token)
    {
        rig.Store.Restore();

        rig.Store.PurchasesRead(BillingCode.Ok, [Paid(token)]);

        Assert.Equal(PackWords.Added(SmallCoins), rig.Store.Shelf.Notice);
    }

    [Fact]
    public void Restore_that_finds_nothing_says_so()
    {
        rig.Store.Restore();

        rig.Store.PurchasesRead(BillingCode.Ok, []);

        Assert.Equal(PackWords.NothingToRestore, rig.Store.Shelf.Notice);
    }

    [Theory]
    [AutoData]
    public void Restore_that_finds_a_slow_payment_says_it_is_waiting(string token)
    {
        rig.Store.Restore();

        rig.Store.PurchasesRead(BillingCode.Ok, [Pending(token)]);

        Assert.Equal(PackWords.WaitingNotice, rig.Store.Shelf.Notice);
    }

    [Fact]
    public void Restore_whose_read_fails_says_google_play_is_out_of_reach()
    {
        rig.Store.Restore();

        rig.Store.PurchasesRead(NetworkError, []);

        Assert.Equal(PackWords.CannotReach, rig.Store.Shelf.Notice);
    }

    [Fact]
    public void Restore_offline_connects_again()
    {
        var fresh = new Rig();
        fresh.Store.Wake();
        fresh.Store.ConnectFailed(NetworkError);
        fresh.Asked();

        fresh.Store.Restore();

        Assert.Equal(["connect"], fresh.Asked());
    }

    // The shelf's own state already says it, so a second line would repeat it
    [Fact]
    public void Restore_that_cannot_connect_leaves_the_offline_line_to_say_so()
    {
        var fresh = new Rig();
        fresh.Store.Wake();
        fresh.Store.ConnectFailed(NetworkError);
        fresh.Store.Restore();

        fresh.Store.ConnectFailed(NetworkError);

        Assert.Equal((PackShelfState.Offline, (string?)null), (fresh.Store.Shelf.State, fresh.Store.Shelf.Notice));
    }

    [Fact]
    public void Restore_that_cannot_connect_says_so_beside_the_prices()
    {
        rig.Store.PurchasesRead(BillingCode.Disconnected, []);
        rig.Store.Restore();

        rig.Store.ConnectFailed(NetworkError);

        Assert.Equal(PackWords.CannotReach, rig.Store.Shelf.Notice);
    }

    [Fact]
    public void Read_nobody_asked_to_restore_says_nothing()
    {
        rig.Store.Wake();

        rig.Store.PurchasesRead(BillingCode.Ok, []);

        Assert.Null(rig.Store.Shelf.Notice);
    }

    // The shelf

    [Fact]
    public void Shelf_is_loading_before_any_answer()
    {
        var fresh = new Rig();
        fresh.Store.Wake();

        Assert.Equal(PackShelfState.Loading, fresh.Store.Shelf.State);
    }

    [Theory]
    [InlineData(BillingCode.Unavailable, PackShelfState.Hidden)]
    [InlineData(BillingCode.NotSupported, PackShelfState.Hidden)]
    [InlineData(NetworkError, PackShelfState.Offline)]
    public void Failed_connection_decides_the_shelf(int code, PackShelfState expected)
    {
        var fresh = new Rig();
        fresh.Store.Wake();

        fresh.Store.ConnectFailed(code);

        Assert.Equal(expected, fresh.Store.Shelf.State);
    }

    // Google's library reconnects by itself and calls each overlapping try a failure (seen on the emulator)
    [Fact]
    public void Already_connecting_is_not_a_failure()
    {
        var fresh = new Rig();
        fresh.Store.Wake();

        fresh.Store.ConnectFailed(BillingCode.DeveloperError);

        Assert.Equal(PackShelfState.Loading, fresh.Store.Shelf.State);
    }

    [Fact]
    public void Failed_prices_are_offline()
    {
        var fresh = new Rig();
        fresh.Store.Wake();
        fresh.Store.Connected();

        fresh.Store.PricesRead(NetworkError, new Dictionary<string, string>());

        Assert.Equal(PackShelfState.Offline, fresh.Store.Shelf.State);
    }

    // Every playtest build: Google Play knows nothing of its package
    [Fact]
    public void No_prices_for_any_pack_hides_the_shelf()
    {
        var fresh = new Rig();
        fresh.Store.Wake();
        fresh.Store.Connected();

        fresh.Store.PricesRead(BillingCode.Ok, new Dictionary<string, string> { ["something_else"] = "£0.99" });

        Assert.Equal(PackShelfState.Hidden, fresh.Store.Shelf.State);
    }

    [Fact]
    public void Shelf_lists_the_packs_in_the_config_s_order()
    {
        Assert.Equal(
            [new PackOffer(Small, SmallCoins, "£0.99", PackOfferState.ForSale), new PackOffer(Large, SmallCoins * 5, "£3.99", PackOfferState.ForSale)],
            rig.Store.Shelf.Offers);
    }

    [Fact]
    public void Shelf_leaves_out_a_pack_without_a_price()
    {
        var fresh = new Rig();
        fresh.Store.Wake();
        fresh.Store.Connected();

        fresh.Store.PricesRead(BillingCode.Ok, new Dictionary<string, string> { [Large] = "£3.99" });

        Assert.Equal((PackShelfState.Ready, Large), (fresh.Store.Shelf.State, Assert.Single(fresh.Store.Shelf.Offers).Id));
    }

    [Fact]
    public void Shelf_stays_ready_when_a_later_connection_fails()
    {
        rig.Store.ConnectFailed(NetworkError);

        Assert.Equal(PackShelfState.Ready, rig.Store.Shelf.State);
    }

    [Theory]
    [AutoData]
    public void Notice_lasts_until_it_is_seen(string token)
    {
        rig.Store.PurchasesRead(BillingCode.Ok, [Paid(token)]);
        rig.Store.PurchasesRead(BillingCode.Ok, []);

        Assert.Equal(PackWords.Added(SmallCoins), rig.Store.Shelf.Notice);
    }

    [Theory]
    [AutoData]
    public void Declined_payment_takes_its_promise_away(string token)
    {
        rig.Store.PurchasesUpdated(BillingCode.Ok, [Pending(token)]);

        rig.Store.PurchasesRead(BillingCode.Ok, []);

        Assert.Null(rig.Store.Shelf.Notice);
    }

    [Theory]
    [AutoData]
    public void Payment_still_waiting_keeps_its_line(string token)
    {
        rig.Store.PurchasesUpdated(BillingCode.Ok, [Pending(token)]);

        rig.Store.PurchasesRead(BillingCode.Ok, [Pending(token)]);

        Assert.Equal(PackWords.WaitingNotice, rig.Store.Shelf.Notice);
    }

    [Fact]
    public void Read_that_works_takes_back_out_of_reach()
    {
        rig.Store.Restore();
        rig.Store.PurchasesRead(NetworkError, []);

        rig.Store.PurchasesRead(BillingCode.Ok, []);

        Assert.Null(rig.Store.Shelf.Notice);
    }

    [Theory]
    [AutoData]
    public void Seen_notice_is_gone(string token)
    {
        rig.Store.PurchasesRead(BillingCode.Ok, [Paid(token)]);

        rig.Store.NoticeSeen();

        Assert.Null(rig.Store.Shelf.Notice);
    }

    [Fact]
    public void Seen_notice_clears_the_problem_too()
    {
        rig.Store.Buy(Small);
        rig.Store.BuyRefused(NetworkError);

        rig.Store.NoticeSeen();

        Assert.Null(rig.Store.Shelf.Problem);
    }

    [Fact]
    public void Reading_the_prices_raises_changed()
    {
        var before = rig.Changes;

        rig.Store.PricesRead(BillingCode.Ok, Prices);

        Assert.Equal(before + 1, rig.Changes);
    }
}
