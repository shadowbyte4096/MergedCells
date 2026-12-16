using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MergedCells.Core;

namespace MergedCells;

// The moving boards behind a menu: one for each of its pages, which stay put and mix as the pages are pulled (Core's
// PageMix). The main menu is a single page. Boards come from the supply Main keeps for the run, are built before they
// show, and each gives way to the next when its player reaches the end, or when a resize leaves it the wrong shape
public partial class MenuBackdrop : Control
{
    private sealed class Page(ChapterTwists twists)
    {
        public ChapterTwists Twists { get; } = twists;

        public MenuBoardView Current { get; set; }

        // How far the current board has faded in, from 0 to 1
        public double Shown { get; set; }

        // The board taking over from it, and how far that has come
        public MenuBoardView Next { get; set; }

        public double NextShown { get; set; }
    }

    private Page[] pages = [];
    private MenuBoardSupply supply;
    private AppLooks looks;
    private bool dark;
    private double position;
    private float playerY;

    // The page the strip rests on, or between two mid-swipe
    public double PagePosition
    {
        set => position = value;
    }

    // Where on the screen the player travels
    public float PlayerY
    {
        set
        {
            if (value != playerY)
            {
                playerY = value;
                PlaceAll();
            }
        }
    }

    // While the startup intro plays: boards are searched for, but none is built or shown
    public bool Held { get; set; }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Resized += OnResized;
    }

    public void Open(MenuBoardSupply boards, IReadOnlyList<ChapterTwists> twists, double at)
    {
        foreach (var page in pages)
        {
            Drop(page);
        }
        supply = boards;
        position = at;
        pages = twists.Select(chapter => new Page(chapter)).ToArray();
        OnResized();
    }

    public void Wear(AppLooks worn, bool isDark)
    {
        looks = worn;
        dark = isDark;
        foreach (var view in Views())
        {
            view.Restyle(looks, dark);
        }
    }

    public override void _Process(double delta)
    {
        if (supply is null)
        {
            return;
        }
        if (supply.Poll() is { } ended)
        {
            GD.Print($"Menu board: {ended}");
        }
        // The nearest page first, and the others don't start on a board while a nearer one's is being built
        var building = false;
        foreach (var index in Enumerable.Range(0, pages.Length).OrderBy(index => PageMix.Away(position, index, pages.Length)))
        {
            if (!PageMix.Keeps(position, index, pages.Length))
            {
                Drop(pages[index]);
            }
            else if (pages[index].Current is not null || PageMix.Wants(position, index, pages.Length))
            {
                Run(pages[index], PageMix.Share(position, index, pages.Length), delta / GameConfigFile.Current.MenuBoard.FadeSeconds, building);
                building |= pages[index].Current is { IsBuilt: false } || pages[index].Next is { IsBuilt: false };
            }
        }
    }

    // One page's frame: fetch a board, fade it in once it's built, and hand over to the next at its end
    private void Run(Page page, double share, double fade, bool wait)
    {
        page.Current ??= Fetch(page.Twists, wait);
        if (page.Current is not { } current)
        {
            return;
        }
        // A board nobody can see yet needs no fade: it's whole when its page comes in
        page.Shown = Faded(current, page.Shown, share, fade);
        if (page.Shown >= 1 && (current.Done || !current.Fits(supply.Shape.Columns, Size.Y)))
        {
            page.Next ??= Fetch(page.Twists, wait);
        }
        if (page.Next is { } next)
        {
            page.NextShown = Faded(next, page.NextShown, share, fade);
            Show(next, share * page.NextShown);
        }
        Show(current, share * page.Shown * (1 - page.NextShown));
        if (page.NextShown >= 1)
        {
            current.QueueFree();
            (page.Current, page.Shown) = (page.Next, 1);
            (page.Next, page.NextShown) = (null, 0);
        }
    }

    private static double Faded(MenuBoardView view, double shown, double share, double fade)
    {
        if (shown <= 0 && !view.IsBuilt)
        {
            return 0;
        }
        return share > 0 ? Math.Min(1, shown + fade) : 1;
    }

    private static void Show(MenuBoardView view, double alpha)
    {
        view.Visible = alpha > 0;
        // Read every frame, so the switch stops or starts the board behind the settings sheet at once. A board that never
        // moves never ends, so it never gives way to another
        view.Moving = alpha > 0 && !Motion.Reduced;
        if (alpha > 0)
        {
            view.BuildsUnseen = false;
            view.Modulate = new Color(1, 1, 1, (float)alpha);
        }
    }

    // The chapter's spare, with another asked for in its place; null while there's none
    private MenuBoardView Fetch(ChapterTwists twists, bool wait)
    {
        var made = Held || wait ? null : supply.Take(twists);
        supply.Want(twists);
        if (made is null)
        {
            return null;
        }
        var view = new MenuBoardView { Visible = false };
        AddChild(view);
        view.Show(made, looks, dark);
        view.Place(Size.X, playerY);
        return view;
    }

    private void OnResized()
    {
        if (supply is null || Size.X <= 0 || Size.Y <= 0)
        {
            return;
        }
        supply.Shape = MenuBoardShape.For(Size.X, Size.Y, GameConfigFile.Current.MenuBoard);
        PlaceAll();
    }

    private void PlaceAll()
    {
        foreach (var view in Views())
        {
            view.Place(Size.X, playerY);
        }
    }

    private static void Drop(Page page)
    {
        page.Current?.QueueFree();
        page.Next?.QueueFree();
        (page.Current, page.Shown, page.Next, page.NextShown) = (null, 0, null, 0);
    }

    private IEnumerable<MenuBoardView> Views() =>
        pages.SelectMany(page => new[] { page.Current, page.Next }).Where(view => view is not null);
}
