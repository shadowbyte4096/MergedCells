using System;
using Godot;
using MergedCells.Core;

namespace MergedCells;

// One open chapter on the level select's strip: its heading, its levels as tiles, and on the last open chapter the next
// locked chapter's card. Each page scrolls on its own
public partial class ChapterPage : VBoxContainer
{
    private MarginContainer header;
    private Label chapterLabel;
    private Label nameLabel;
    private ScrollContainer middle;
    private Control column;
    private GridContainer grid;
    private Control card;
    private Label cardTitle;
    private Label cardLine;

    public event Action<Level> LevelChosen;

    public Control Header => header;

    public override void _Ready()
    {
        header = GetNode<MarginContainer>("Header");
        chapterLabel = GetNode<Label>("Header/Heading/ChapterLabel");
        nameLabel = GetNode<Label>("Header/Heading/NameLabel");
        middle = GetNode<ScrollContainer>("Middle");
        // Godot cancels a tile's press once its page starts scrolling, so a tap that wobbles mustn't start one
        middle.ScrollDeadzone = (int)GameConfigFile.Current.Input.SwipeThreshold;
        column = GetNode<Control>("Middle/Column");
        grid = GetNode<GridContainer>("Middle/Column/GridCentre/Grid");
        card = GetNode<Control>("Middle/Column/CardCentre/LockedCard");
        cardTitle = GetNode<Label>("Middle/Column/CardCentre/LockedCard/Column/CardTitle");
        cardLine = GetNode<Label>("Middle/Column/CardCentre/LockedCard/Column/CardLine");
        ClearChevrons();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationThemeChanged && header is not null)
        {
            ClearChevrons();
        }
    }

    // Called once the page is in the tree
    public void Show(Campaign campaign, CampaignProgress progress, Chapter page, bool lastOpen)
    {
        ArgumentNullException.ThrowIfNull(campaign);
        ArgumentNullException.ThrowIfNull(progress);
        ArgumentNullException.ThrowIfNull(page);
        chapterLabel.Text = $"Chapter {page.Number}";
        nameLabel.Text = page.Name;

        var current = progress.Current(page);
        LevelTile currentTile = null;
        for (var i = 0; i < page.Levels.Count; i++)
        {
            var level = page.Levels[i];
            var tile = new LevelTile();
            grid.AddChild(tile);
            tile.Set(i + 1, progress.Stars(level), current?.Id == level.Id);
            tile.Pressed += () => LevelChosen?.Invoke(level);
            if (current?.Id == level.Id)
            {
                currentTile = tile;
            }
        }
        if (currentTile is not null)
        {
            ScrollTo(currentTile);
        }

        // Always three columns wide, so a short chapter's tiles line up from the left as a full one's do
        var gridWidth = grid.Columns * grid.GetThemeConstant("width", "LevelTile")
            + (grid.Columns - 1) * grid.GetThemeConstant("h_separation");
        grid.CustomMinimumSize = new Vector2(gridWidth, 0);

        card.Visible = lastOpen && page.Number < campaign.Chapters.Count;
        if (card.Visible)
        {
            var locked = campaign.Chapters[page.Number];
            cardTitle.Text = $"Chapter {locked.Number} · {locked.Name}";
            var gate = progress.Gate(locked);
            cardLine.Text = gate == 1 ? "1 star to open" : $"{gate} stars to open";
            card.CustomMinimumSize = new Vector2(gridWidth, 0);
        }
    }

    // Containers size their children at the end of the frame, so the tile's place is read a frame later. The scroll
    // container clamps a value past its end, so a tile in the last row scrolls as far as the page goes
    private async void ScrollTo(LevelTile tile)
    {
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (!IsInstanceValid(this) || !IsInstanceValid(tile))
        {
            return;
        }
        var top = tile.GetGlobalRect().Position.Y - column.GetGlobalRect().Position.Y;
        var share = GameConfigFile.Current.LevelSelect.CurrentTilePercent / 100f * middle.Size.Y;
        middle.ScrollVertical = Mathf.RoundToInt(Math.Max(0, top - share));
    }

    // The chevrons sit over the heading's sides, so it keeps the width it had beside them
    private void ClearChevrons()
    {
        var width = GetThemeConstant("width", "PageChevron");
        header.AddThemeConstantOverride("margin_left", width);
        header.AddThemeConstantOverride("margin_right", width);
    }
}
