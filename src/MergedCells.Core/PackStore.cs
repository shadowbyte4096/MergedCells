namespace MergedCells.Core;

/// <summary>
/// Buying coin packs from Google Play. It decides everything the game asks Google, through <see cref="Next"/>, and what
/// each answer means. A paid pack is added exactly once: the coins and Google's receipt code go in one save write, and
/// only then is Google told it was delivered. Until it's told, Google reports the pack again at every read, so a crash or
/// a failed write loses nothing. Main thread only.
/// </summary>
public sealed class PackStore
{
    private readonly CoinPacksConfig config;
    private readonly Wallet wallet;
    private readonly Func<bool> writeSave;
    private readonly Action<string> log;

    private readonly LinkedList<PackRequest> requests = new();
    private readonly HashSet<string> waiting = new(StringComparer.Ordinal);
    private readonly HashSet<string> consuming = new(StringComparer.Ordinal);
    private IReadOnlyDictionary<string, string> prices = new Dictionary<string, string>();
    private bool connected;
    private bool offline;
    private bool nothingToSell;
    private bool restoring;
    private string? buying;
    private string? notice;
    private string? problem;

    public PackStore(CoinPacksConfig config, Wallet wallet, Func<bool> writeSave, Action<string> log)
    {
        this.config = config ?? throw new ArgumentNullException(nameof(config));
        this.wallet = wallet ?? throw new ArgumentNullException(nameof(wallet));
        this.writeSave = writeSave ?? throw new ArgumentNullException(nameof(writeSave));
        this.log = log ?? throw new ArgumentNullException(nameof(log));
    }

    /// <summary>The shelf changed, and perhaps the balance with it.</summary>
    public event Action? Changed;

    /// <summary>This many bought coins were added and are on disk.</summary>
    public event Action<long>? Delivered;

    public PackShelf Shelf
    {
        get
        {
            var offers = config.Packs
                .Where(pack => prices.ContainsKey(pack.Id))
                .Select(pack => new PackOffer(pack.Id, pack.Coins, prices[pack.Id], StateOf(pack.Id)))
                .ToArray();
            var state = offers.Length > 0 ? PackShelfState.Ready
                : nothingToSell ? PackShelfState.Hidden
                : offline ? PackShelfState.Offline
                : PackShelfState.Loading;
            return new PackShelf(state, offers, buying is not null, notice, problem);
        }
    }

    /// <summary>The next thing to ask Google Play, or null. Several can be under way at once.</summary>
    public PackRequest? Next()
    {
        if (requests.First is not { } first)
        {
            return null;
        }
        requests.RemoveFirst();
        return first.Value;
    }

    /// <summary>
    /// Checks for purchases and the prices of the day, connecting first when needed: at start-up, on returning to the game,
    /// and in the shop.
    /// </summary>
    public void Wake()
    {
        if (connected)
        {
            Read();
            return;
        }
        // Asked even while one is under way, because its answer can be lost for good; Google's library refuses the extra one
        offline = false;
        Ask(new PackRequest.Connect());
        Changed?.Invoke();
    }

    public void Buy(string id)
    {
        if (buying is not null || Shelf.Offers.FirstOrDefault(offer => offer.Id == id) is not { State: PackOfferState.ForSale })
        {
            return;
        }
        buying = id;
        notice = null;
        problem = null;
        log($"buying {id}");
        requests.AddLast(new PackRequest.Buy(id));
        Changed?.Invoke();
    }

    /// <summary>The player asked for packs that were paid for and never arrived, so the answer is shown either way.</summary>
    public void Restore()
    {
        restoring = true;
        notice = null;
        Wake();
        Changed?.Invoke();
    }

    /// <summary>The player has read the last line, or moved on from it.</summary>
    public void NoticeSeen()
    {
        if (notice is null && problem is null)
        {
            return;
        }
        notice = null;
        problem = null;
        Changed?.Invoke();
    }

    // Also when Google's library has reconnected by itself
    public void Connected()
    {
        connected = true;
        offline = false;
        nothingToSell = false;
        Read();
        Changed?.Invoke();
    }

    // Google Play stopped or is updating itself, perhaps before it ever answered
    public void ConnectionLost()
    {
        log("connection lost");
        connected = false;
        offline = true;
        FailRestore();
        Changed?.Invoke();
    }

    public void ConnectFailed(int code)
    {
        // The library reconnects by itself, and reports a try that overlaps another as this
        if (code == BillingCode.DeveloperError)
        {
            return;
        }
        log($"can't connect (code {code})");
        connected = false;
        offline = true;
        nothingToSell = code is BillingCode.Unavailable or BillingCode.NotSupported;
        buying = null;
        FailRestore();
        Changed?.Invoke();
    }

    // prices: Google's text for each product it knows
    public void PricesRead(int code, IReadOnlyDictionary<string, string> read)
    {
        ArgumentNullException.ThrowIfNull(read);
        if (code == BillingCode.Ok)
        {
            prices = read;
            nothingToSell = !config.Packs.Any(pack => read.ContainsKey(pack.Id));
            log($"{config.Packs.Count(pack => read.ContainsKey(pack.Id))} of {config.Packs.Count} packs for sale");
        }
        else
        {
            log($"can't read prices (code {code})");
            offline = true;
            NoteLostConnection(code);
        }
        Changed?.Invoke();
    }

    /// <summary>Every purchase Google still holds: paid and not yet delivered, or waiting for payment.</summary>
    public void PurchasesRead(int code, IReadOnlyList<PackPurchase> purchases)
    {
        ArgumentNullException.ThrowIfNull(purchases);
        // Google's reply to buying can be lost, and this read is what finds the pack then
        buying = null;
        if (code == BillingCode.Ok)
        {
            waiting.Clear();
            var settled = Deliver(purchases);
            if (restoring && !settled)
            {
                notice = waiting.Count > 0 ? PackWords.WaitingNotice : PackWords.NothingToRestore;
            }
            else if (notice == PackWords.CannotReach || (notice == PackWords.WaitingNotice && waiting.Count == 0))
            {
                // No longer true: Google Play answered, or the payment was declined
                notice = null;
            }
            restoring = false;
        }
        else
        {
            log($"can't read purchases (code {code})");
            NoteLostConnection(code);
            FailRestore();
        }
        Changed?.Invoke();
    }

    /// <summary>Google's answer to buying a pack. Purchases made outside the game arrive here too.</summary>
    public void PurchasesUpdated(int code, IReadOnlyList<PackPurchase> purchases)
    {
        ArgumentNullException.ThrowIfNull(purchases);
        buying = null;
        switch (code)
        {
            case BillingCode.Ok:
                if (!Deliver(purchases) && purchases.Any(purchase => purchase.State == PackPaymentState.Pending))
                {
                    notice = PackWords.WaitingNotice;
                }
                break;
            case BillingCode.Cancelled:
                log("cancelled");
                break;
            case BillingCode.AlreadyOwned:
                // A pack Google still holds was paid for and never delivered
                Ask(new PackRequest.ReadPurchases());
                break;
            default:
                log($"couldn't buy (code {code})");
                problem = PackWords.Failed;
                break;
        }
        Changed?.Invoke();
    }

    /// <summary>Google never opened its own sheet.</summary>
    public void BuyRefused(int code) => PurchasesUpdated(code, []);

    public void Consumed(int code, string token)
    {
        consuming.Remove(token);
        if (code != BillingCode.Ok)
        {
            // Google reports the pack again at the next read, and its recorded token means it's only told, never paid again
            log($"couldn't confirm a delivery (code {code})");
        }
    }

    // Adds what's paid and notes what isn't; returns whether there's a line about it to show
    private bool Deliver(IReadOnlyList<PackPurchase> purchases)
    {
        var added = 0L;
        var unsaved = false;
        foreach (var purchase in purchases)
        {
            if (purchase.State != PackPaymentState.Paid)
            {
                continue;
            }
            waiting.ExceptWith(purchase.Products);
            if (CoinsOf(purchase) is not { } coins)
            {
                // Left alone, so Google refunds it after three days
                log($"a purchase of \"{string.Join(", ", purchase.Products)}\" that this build can't add");
                continue;
            }
            if (wallet.CreditPack(purchase.Token, coins))
            {
                if (!writeSave())
                {
                    wallet.TakeBackPack(purchase.Token, coins);
                    log("a pack couldn't be saved, so it waits for the next read");
                    unsaved = true;
                    continue;
                }
                log($"added {CoinWords.Balance(coins)} coins");
                added += coins;
            }
            if (consuming.Add(purchase.Token))
            {
                requests.AddLast(new PackRequest.Consume(purchase.Token));
            }
        }
        waiting.UnionWith(purchases.Where(purchase => purchase.State == PackPaymentState.Pending).SelectMany(purchase => purchase.Products));
        if (unsaved)
        {
            notice = PackWords.NotSaved;
        }
        else if (added > 0)
        {
            notice = PackWords.Added(added);
        }
        if (added > 0)
        {
            Delivered?.Invoke(added);
        }
        return unsaved || added > 0;
    }

    private long? CoinsOf(PackPurchase purchase)
    {
        if (purchase.Token.Length == 0 || purchase.Products.Count == 0)
        {
            return null;
        }
        var total = 0L;
        foreach (var product in purchase.Products)
        {
            if (config.CoinsFor(product) is not { } coins)
            {
                return null;
            }
            total += coins;
        }
        return total * Math.Max(1, purchase.Quantity);
    }

    private PackOfferState StateOf(string id) =>
        id == buying ? PackOfferState.Buying
        : waiting.Contains(id) ? PackOfferState.Waiting
        : PackOfferState.ForSale;

    private void Read()
    {
        // Every time, because the game can stay in memory for days. What's on show stays until the answer comes
        Ask(new PackRequest.ReadPrices(config.Packs.Select(pack => pack.Id).ToArray()));
        Ask(new PackRequest.ReadPurchases());
    }

    // One of each in line is enough, however many reasons there are for it
    private void Ask(PackRequest request)
    {
        if (!requests.Any(waitingRequest => waitingRequest.GetType() == request.GetType()))
        {
            requests.AddLast(request);
        }
    }

    private void NoteLostConnection(int code)
    {
        if (code == BillingCode.Disconnected)
        {
            connected = false;
        }
    }

    private void FailRestore()
    {
        // With no prices the shelf already says Google Play is out of reach
        if (restoring && Shelf.State == PackShelfState.Ready)
        {
            notice = PackWords.CannotReach;
        }
        restoring = false;
    }
}
