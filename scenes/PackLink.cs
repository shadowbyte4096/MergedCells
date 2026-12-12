using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MergedCells.Core;
using Reply = Godot.Collections.Dictionary;

namespace MergedCells;

// Carries PackStore's requests to Google Play and its answers back, through the Godot team's Android plugin in
// addons/GodotGooglePlayBilling. The plugin's names are Java's, called on its singleton: its own GDScript wrapper isn't used
public partial class PackLink : Node
{
    private const string Plugin = "GodotGooglePlayBilling";

    // Google's name for anything that isn't a subscription
    private const string OneTime = "inapp";

    // An answer without a code, which would be a fault in the plugin: Google's own code for a fatal error
    private const int NoCode = 6;

    // The purchase option whose price is shown, so it's also the one bought
    private readonly Dictionary<string, string> options = new();
    private PackStore store;
    private GodotObject plugin;

    public static bool IsAvailable => Engine.HasSingleton(Plugin);

    public void Start(PackStore packStore)
    {
        store = packStore;
        plugin = Engine.GetSingleton(Plugin);
        plugin.Call("initPlugin");
        plugin.Connect("connected", Callable.From(() => Later(store.Connected)));
        plugin.Connect("disconnected", Callable.From(() => Later(store.ConnectionLost)));
        plugin.Connect("connect_error", Callable.From((int code, string _) => Later(() => store.ConnectFailed(code))));
        plugin.Connect("query_product_details_response", Callable.From((Reply reply) => Later(() => OnPrices(reply))));
        plugin.Connect("query_purchases_response", Callable.From((Reply reply) => Later(() => store.PurchasesRead(Code(reply), Purchases(reply)))));
        plugin.Connect("on_purchase_updated", Callable.From((Reply reply) => Later(() => store.PurchasesUpdated(Code(reply), Purchases(reply)))));
        plugin.Connect("consume_purchase_response", Callable.From((Reply reply) => Later(() => store.Consumed(Code(reply), Text(reply, "token")))));
    }

    public override void _Process(double delta)
    {
        while (store?.Next() is { } request)
        {
            Send(request);
        }
    }

    // The plugin can answer from inside the call that asked, and nothing promises which thread it answers on
    private static void Later(Action handle) => Callable.From(handle).CallDeferred();

    private void Send(PackRequest request)
    {
        switch (request)
        {
            case PackRequest.Connect:
                plugin.Call("startConnection");
                break;
            case PackRequest.ReadPrices prices:
                plugin.Call("queryProductDetails", prices.Ids.ToArray(), OneTime);
                break;
            case PackRequest.ReadPurchases:
                plugin.Call("queryPurchases", OneTime, false);
                break;
            case PackRequest.Buy buy:
                // No offer, and the price isn't one made for this player
                var started = plugin.Call("purchase", buy.Id, options.GetValueOrDefault(buy.Id, ""), "", false).AsGodotDictionary();
                if (Code(started) is var code and not BillingCode.Ok)
                {
                    store.BuyRefused(code);
                }
                break;
            case PackRequest.Consume consume:
                plugin.Call("consumePurchase", consume.Token);
                break;
        }
    }

    private void OnPrices(Reply reply)
    {
        var prices = new Dictionary<string, string>();
        foreach (var product in Items(reply, "product_details"))
        {
            // An entry with an offer is a discount, which the packs don't have
            var price = Items(product, "one_time_purchase_offer_details_list").FirstOrDefault(entry => Text(entry, "offer_id").Length == 0);
            var id = Text(product, "product_id");
            if (price is not null && Text(price, "formatted_price") is { Length: > 0 } text)
            {
                prices[id] = text;
                options[id] = Text(price, "purchase_option_id");
            }
        }
        store.PricesRead(Code(reply), prices);
    }

    private static PackPurchase[] Purchases(Reply reply) => Items(reply, "purchases")
        .Select(purchase => new PackPurchase(
            Text(purchase, "purchase_token"),
            purchase.TryGetValue("product_ids", out var ids) ? ids.AsStringArray() : [],
            StateOf(purchase),
            purchase.TryGetValue("quantity", out var quantity) ? quantity.AsInt32() : 1))
        .ToArray();

    // Google's numbers for a purchase's state
    private static PackPaymentState StateOf(Reply purchase) =>
        (purchase.TryGetValue("purchase_state", out var state) ? state.AsInt32() : 0) switch
        {
            1 => PackPaymentState.Paid,
            2 => PackPaymentState.Pending,
            _ => PackPaymentState.Unknown,
        };

    private static int Code(Reply reply) => reply.TryGetValue("response_code", out var code) ? code.AsInt32() : NoCode;

    private static string Text(Reply reply, string key) =>
        reply.TryGetValue(key, out var text) && text.VariantType == Variant.Type.String ? text.AsString() : "";

    private static IEnumerable<Reply> Items(Reply reply, string key) =>
        reply.TryGetValue(key, out var items) && items.VariantType == Variant.Type.Array
            ? items.AsGodotArray().Where(item => item.VariantType == Variant.Type.Dictionary).Select(item => item.AsGodotDictionary())
            : [];
}
