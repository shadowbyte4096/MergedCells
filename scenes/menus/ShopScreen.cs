using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MergedCells.Core;

namespace MergedCells;

// The shop: one list in a section per kind (ShopOffers.Kinds), each row opening a sheet to buy or use it. While a theme's
// sheet is open the whole screen wears that theme, so the player sees its menus before buying (the developer's choice).
// Every other item is shown on a board in what the player wears. Holds no save: Main buys, chooses and hands the new rows
// back through Refresh
public partial class ShopScreen : CanvasLayer, IScreen
{
    private const string PictureType = "LevelPicture";

    // Room round a background's boards, in squares, so the pattern shows
    private const float RowPadding = 0.75f;
    private const float SheetPadding = 1;

    private readonly List<(Control Picture, CosmeticKind Kind, string Id)> pictures = new();
    private Control root;
    private Control topBar;
    private Control bottomPad;
    private VBoxContainer list;
    private Label balanceLabel;
    private ShopSheet sheet;
    private PackSheet packSheet;
    private VBoxContainer packs;
    private PackShelf packShelf;
    private bool dark;
    private bool dragged;
    private Vector2 pressedAt;
    private Cosmetics catalogue;
    private IReadOnlyDictionary<CosmeticKind, IReadOnlyList<ShopOffer>> offers = new Dictionary<CosmeticKind, IReadOnlyList<ShopOffer>>();
    private long balance;
    private bool inGaps;
    private ShopOffer sheetOffer;
    private CosmeticKind sheetKind;
    // The theme whose sheet is open, which the screen wears until the sheet closes
    private CosmeticTheme trying;
    // What the row pictures were last drawn in. Each board row bakes textures and grows ivy, so they're redrawn only when
    // this changes, never for a sheet opening or closing over the same theme
    private string picturesShownIn;

    public event Action BackPressed;

    public event Action<string> BuyPressed;

    public event Action<string> UsePressed;

    public event Action<string> BuyPackPressed;

    public event Action RestorePressed;

    public event Action PackOpened;

    [Export] public AppLooks Looks { get; set; }

    public bool Dark
    {
        set
        {
            dark = value;
            ApplyLook();
        }
    }

    private CosmeticTheme WornTheme => catalogue.ThemeFor(Worn(CosmeticKind.Theme));

    private CosmeticLook WornLook => catalogue.LookFor(Worn(CosmeticKind.Look));

    private CosmeticTrail WornTrail => catalogue.TrailFor(Worn(CosmeticKind.Trail));

    private CosmeticWalls WornWalls => catalogue.WallsFor(Worn(CosmeticKind.Walls));

    private CosmeticBackground WornBackground => catalogue.BackgroundFor(Worn(CosmeticKind.Background));

    public override void _Ready()
    {
        root = GetNode<Control>("Root");
        topBar = GetNode<Control>("Root/Layout/TopBar");
        bottomPad = GetNode<Control>("Root/Layout/BottomPad");
        LevelRows.SetDeadzone(GetNode<ScrollContainer>("Root/Layout/Scroll"));
        list = GetNode<VBoxContainer>("Root/Layout/Scroll/Margin/List");
        balanceLabel = GetNode<Label>("Root/Layout/TopBar/Row/Balance/BalanceLabel");
        sheet = GetNode<ShopSheet>("Root/Sheet");
        packSheet = GetNode<PackSheet>("Root/PackSheet");
        packSheet.BuyPressed += id => BuyPackPressed?.Invoke(id);
        GetNode<Button>("Root/Layout/TopBar/Row/Back").Pressed += () => BackPressed?.Invoke();
        sheet.ActionPressed += offer =>
        {
            if (offer.State == OfferState.ForSale)
            {
                BuyPressed?.Invoke(offer.Id);
            }
            else
            {
                UsePressed?.Invoke(offer.Id);
            }
        };
        sheet.Closed += () =>
        {
            trying = null;
            sheetOffer = null;
            ApplyLook();
        };
        GetViewport().SizeChanged += ApplySafeArea;
        ApplyLook();
        ApplySafeArea();
    }

    public void Open(Cosmetics shopCatalogue, IReadOnlyDictionary<CosmeticKind, IReadOnlyList<ShopOffer>> kindOffers, long coins, bool backgroundInGaps)
    {
        catalogue = shopCatalogue;
        inGaps = backgroundInGaps;
        Refresh(kindOffers, coins);
        GD.Print("Screen: shop");
    }

    // After a purchase or a choice: the sheet closes, putting the screen in what the player now wears (Main sets Looks first)
    public void Refresh(IReadOnlyDictionary<CosmeticKind, IReadOnlyList<ShopOffer>> kindOffers, long coins)
    {
        offers = kindOffers;
        balance = coins;
        balanceLabel.Text = CoinWords.Balance(coins);
        foreach (var child in list.GetChildren())
        {
            child.QueueFree();
        }
        pictures.Clear();
        picturesShownIn = null;
        // After the old rows are let go, so closing the sheet redraws none of them
        sheet.Close();
        foreach (var kind in ShopOffers.Kinds)
        {
            list.AddChild(Section(ShopWords.Section(kind)));
            foreach (var offer in offers[kind])
            {
                list.AddChild(Row(offer, kind));
            }
        }
        // Last, so nobody has to scroll past them
        packs = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        packs.AddThemeConstantOverride("separation", list.GetThemeConstant("separation"));
        list.AddChild(packs);
        DrawPacks();
        ApplyLook();
    }

    // Coin packs, in a box of their own under the cosmetics: prices and purchases arrive while the shop is open, and
    // Refresh would redraw every picture and close the sheet. shelf: null or hidden where nothing is sold for money
    public void ShowPacks(PackShelf shelf, long coins)
    {
        // Something just arrived or was answered, and its line is in the section, under any open sheet
        var news = shelf?.Notice is { } notice && notice != packShelf?.Notice;
        packShelf = shelf;
        balance = coins;
        balanceLabel.Text = CoinWords.Balance(coins);
        DrawPacks();
        if (news)
        {
            packSheet.Close();
        }
        else
        {
            packSheet.Follow(shelf);
        }
    }

    public bool CloseOverlay()
    {
        var open = sheet.IsOpen || packSheet.IsOpen;
        sheet.Close();
        packSheet.Close();
        return open;
    }

    // Read before the rows, so a touch that scrolled the list doesn't also open the row it ends on (the custom levels
    // list's rule: Godot sends the button its own emulated mouse release)
    public override void _Input(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventScreenTouch { Pressed: true } touch:
                Down(touch.Position);
                break;
            case InputEventScreenDrag drag:
                Moved(drag.Position);
                break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } press
                when press.Device != InputEvent.DeviceIdEmulation:
                Down(press.Position);
                break;
            case InputEventMouseMotion motion
                when motion.Device != InputEvent.DeviceIdEmulation && motion.ButtonMask.HasFlag(MouseButtonMask.Left):
                Moved(motion.Position);
                break;
        }
    }

    private string Worn(CosmeticKind kind) =>
        offers.TryGetValue(kind, out var rows) ? rows.FirstOrDefault(offer => offer.State == OfferState.InUse)?.Id : null;

    private void Down(Vector2 at)
    {
        pressedAt = at;
        dragged = false;
    }

    private void Moved(Vector2 at) => dragged = dragged || pressedAt.DistanceTo(at) > GameConfigFile.Current.Input.SwipeThreshold;

    private static Label Section(string text) => new()
    {
        Text = text,
        Uppercase = true,
        ThemeTypeVariation = "ShopSection",
        MouseFilter = Control.MouseFilterEnum.Ignore,
    };

    // Themes and looks keep their level pictures; trails, wall styles and backgrounds need the real board drawing
    private MarginContainer Row(ShopOffer offer, CosmeticKind kind)
    {
        Control picture = kind switch
        {
            CosmeticKind.Theme => new LevelPictureView
            {
                Map = ShopBoards.Preview,
                Player = ShopBoards.PreviewPlayer,
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            },
            CosmeticKind.Look => new LevelPictureView
            {
                Map = ShopBoards.CloseUp,
                Player = ShopBoards.CloseUpPlayer,
                ShowMarkers = false,
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            },
            _ => new BoardPreview { SizeFlagsVertical = Control.SizeFlags.ShrinkCenter },
        };
        pictures.Add((picture, kind, offer.Id));

        var column = new VBoxContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
        };
        column.AddChild(Text(offer.Name, "RowName", clip: true));
        var note = offer.State switch
        {
            OfferState.Free => ShopWords.Free,
            OfferState.Owned => ShopWords.Owned,
            OfferState.InUse when catalogue.IsFree(offer.Id) => ShopWords.Free,
            _ => null,
        };
        if (note is not null)
        {
            column.AddChild(Text(note, "RowMeta"));
        }

        var content = new HBoxContainer { ThemeTypeVariation = "PictureRow", MouseFilter = Control.MouseFilterEnum.Ignore };
        content.AddChild(picture);
        content.AddChild(column);
        content.AddChild(Tag(offer));
        var panel = new PanelContainer { ThemeTypeVariation = "ListRowPanel", MouseFilter = Control.MouseFilterEnum.Ignore };
        panel.AddChild(content);
        return LevelRows.Pressable(panel, () => OpenSheet(offer, kind), () => dragged);
    }

    // The price with a coin while for sale, a solid "Use" tag when it can be put on, "In use" for the one worn
    private static Control Tag(ShopOffer offer)
    {
        if (offer.State == OfferState.ForSale)
        {
            var price = new HBoxContainer
            {
                ThemeTypeVariation = "TotalRow",
                MouseFilter = Control.MouseFilterEnum.Ignore,
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            };
            price.AddChild(new CoinView { ThemeType = "PriceCoin", MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter });
            price.AddChild(Text(CoinWords.Balance(offer.Price ?? 0), "RowStats"));
            return price;
        }
        var tag = offer.State == OfferState.InUse ? Text(ShopWords.InUse, "RowMeta") : Text(ShopWords.Use, "YoursTag");
        tag.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        return tag;
    }

    private void DrawPacks()
    {
        foreach (var child in packs.GetChildren())
        {
            child.QueueFree();
        }
        // A hidden box takes no space in the list, so a shop without packs looks as it did before there were any
        packs.Visible = packShelf is { State: not PackShelfState.Hidden };
        if (!packs.Visible)
        {
            return;
        }
        packs.AddChild(Section(PackWords.Section));
        var state = packShelf.State switch
        {
            PackShelfState.Loading => PackWords.Checking,
            PackShelfState.Offline => PackWords.CannotReach,
            _ => null,
        };
        foreach (var line in new[] { state, packShelf.Notice })
        {
            if (line is not null)
            {
                var label = Text(line, "RowMeta");
                label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                packs.AddChild(label);
            }
        }
        foreach (var offer in packShelf.Offers)
        {
            packs.AddChild(PackRow(offer));
        }
        if (packShelf.State == PackShelfState.Loading)
        {
            return;
        }
        var restore = new Button
        {
            Text = PackWords.Restore,
            ThemeTypeVariation = "PillButton",
            FocusMode = Control.FocusModeEnum.None,
            // Passed on, so a drag that starts on it still scrolls the list
            MouseFilter = Control.MouseFilterEnum.Pass,
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter,
        };
        restore.Pressed += () =>
        {
            if (!dragged)
            {
                RestorePressed?.Invoke();
            }
        };
        packs.AddChild(restore);
    }

    private Control PackRow(PackOffer offer)
    {
        var column = new VBoxContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
        };
        column.AddChild(Text(PackWords.Amount(offer.Coins), "RowName", clip: true));
        if (offer.State == PackOfferState.Waiting)
        {
            column.AddChild(Text(PackWords.Waiting, "RowMeta"));
        }
        var price = Text(offer.Price, "RowStats");
        price.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;

        var content = new HBoxContainer { ThemeTypeVariation = "PictureRow", MouseFilter = Control.MouseFilterEnum.Ignore };
        // As big as the other rows' pictures, so the names line up and every row is as easy to tap
        var side = root.GetThemeConstant("size", PictureType);
        content.AddChild(new CoinView { ThemeType = "PackCoin", CustomMinimumSize = new Vector2(side, side), MouseFilter = Control.MouseFilterEnum.Ignore });
        content.AddChild(column);
        content.AddChild(price);
        var panel = new PanelContainer { ThemeTypeVariation = "ListRowPanel", MouseFilter = Control.MouseFilterEnum.Ignore };
        panel.AddChild(content);
        return LevelRows.Pressable(panel, () => OpenPack(offer.Id), () => dragged);
    }

    // PackOpened first: it clears the last purchase's line, so the sheet opens on a shelf without it
    private void OpenPack(string id)
    {
        PackOpened?.Invoke();
        if (packShelf.Offers.FirstOrDefault(offer => offer.Id == id) is { } offer)
        {
            packSheet.Open(offer, packShelf);
        }
    }

    // Only the name clips: a tag that clips has no minimum width, and its box shrinks to nothing
    private static Label Text(string text, string variation, bool clip = false) => new()
    {
        Text = text,
        ThemeTypeVariation = variation,
        MouseFilter = Control.MouseFilterEnum.Ignore,
        ClipText = clip,
        TextOverrunBehavior = clip ? TextServer.OverrunBehavior.TrimEllipsis : TextServer.OverrunBehavior.NoTrimming,
    };

    private void OpenSheet(ShopOffer offer, CosmeticKind kind)
    {
        sheetOffer = offer;
        sheetKind = kind;
        trying = kind == CosmeticKind.Theme ? catalogue.ThemeFor(offer.Id) : null;
        ApplyLook();
        sheet.Open(offer, balance, SheetBoard());
    }

    private BoardDecor Decor(CosmeticWalls walls, CosmeticBackground background) => CosmeticLooks.Decor(walls, background, inGaps);

    // An item's sheet: it, with everything else the player wears; a theme's sheet shows the theme being tried
    private SheetPreview SheetBoard()
    {
        var theme = trying ?? WornTheme;
        var board = CosmeticLooks.Board(theme, dark);
        var look = CosmeticLooks.Look(theme, WornLook, WornTrail, dark);
        var decor = Decor(WornWalls, WornBackground);
        var padding = WornBackground != catalogue.DefaultBackground ? SheetPadding : 0;
        var id = sheetOffer.Id;
        return sheetKind switch
        {
            CosmeticKind.Look => new SheetPreview(
                ShopBoards.Preview, ShopBoards.PreviewPlayer, board, CosmeticLooks.Look(theme, catalogue.LookFor(id), WornTrail, dark), decor, padding),
            CosmeticKind.Trail => new SheetPreview(
                ShopBoards.TrailStrip, ShopBoards.TrailStripFrom, board, CosmeticLooks.Look(theme, WornLook, catalogue.TrailFor(id), dark), decor,
                padding, (ShopBoards.TrailStripFrom, ShopBoards.TrailStripTo), LoopTrail: true),
            CosmeticKind.Walls => new SheetPreview(
                ShopBoards.Walls, ShopBoards.WallsPlayer, board, look, Decor(catalogue.WallsFor(id), WornBackground), padding),
            CosmeticKind.Background => new SheetPreview(
                ShopBoards.Preview, ShopBoards.PreviewPlayer, board, look, Decor(WornWalls, catalogue.BackgroundFor(id)), SheetPadding),
            _ => new SheetPreview(ShopBoards.Preview, ShopBoards.PreviewPlayer, board, look, decor, padding),
        };
    }

    // A row's board: the item in the theme on screen, with what else the player wears
    private SheetPreview RowBoard(CosmeticKind kind, string id, CosmeticTheme theme)
    {
        var board = CosmeticLooks.Board(theme, dark);
        var look = CosmeticLooks.Look(theme, WornLook, WornTrail, dark);
        return kind switch
        {
            CosmeticKind.Trail => new SheetPreview(
                ShopBoards.TrailStrip, ShopBoards.TrailStripTo, board, CosmeticLooks.Look(theme, WornLook, catalogue.TrailFor(id), dark),
                Decor(WornWalls, WornBackground), 0, (ShopBoards.TrailStripFrom, ShopBoards.TrailStripTo)),
            CosmeticKind.Walls => new SheetPreview(
                ShopBoards.WallsCloseUp, ShopBoards.WallsCloseUpPlayer, board, look, Decor(catalogue.WallsFor(id), WornBackground)),
            _ => new SheetPreview(
                ShopBoards.CloseUp, ShopBoards.CloseUpPlayer, board, look, Decor(WornWalls, catalogue.BackgroundFor(id)), RowPadding),
        };
    }

    private void ApplyLook()
    {
        if (root is null)
        {
            return;
        }
        root.Theme = trying is null ? Looks.Ui(dark) : CosmeticLooks.Menu(trying, dark);
        RenderingServer.SetDefaultClearColor(trying is null ? Looks.Board(dark).Background : CosmeticLooks.Board(trying, dark).Background);
        if (catalogue is null)
        {
            return;
        }
        var shown = trying ?? WornTheme;
        var side = root.GetThemeConstant("size", PictureType);
        var shownIn = string.Join(" ", shown.Id, dark, WornLook.Id, WornTrail.Id, WornWalls.Id, WornBackground.Id, inGaps);
        foreach (var (picture, kind, id) in shownIn == picturesShownIn ? Enumerable.Empty<(Control, CosmeticKind, string)>() : pictures)
        {
            switch (picture)
            {
                case LevelPictureView level when kind == CosmeticKind.Theme:
                    var theme = catalogue.ThemeFor(id);
                    level.Board = CosmeticLooks.Board(theme, dark);
                    level.Look = CosmeticLooks.Look(theme, WornLook, WornTrail, dark);
                    break;
                case LevelPictureView level:
                    level.Board = CosmeticLooks.Board(shown, dark);
                    level.Look = CosmeticLooks.Look(shown, catalogue.LookFor(id), WornTrail, dark);
                    break;
                case BoardPreview board:
                    board.CustomMinimumSize = new Vector2(side, side);
                    board.ShowBoard(RowBoard(kind, id, shown));
                    break;
            }
        }
        picturesShownIn = pictures.Count > 0 ? shownIn : null;
        if (sheetOffer is not null)
        {
            sheet.Restyle(SheetBoard());
        }
    }

    private void ApplySafeArea()
    {
        var (top, bottom) = SafeArea.Insets(this);
        topBar.GetParent<Control>().OffsetTop = top;
        bottomPad.CustomMinimumSize = new Vector2(0, bottom);
    }
}
