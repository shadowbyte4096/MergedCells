using System;
using System.Collections.Generic;
using System.Linq;
using MergedCells.Core;

namespace MergedCells;

// The moving boards behind the main menu and the level select: the supply they share, kept for the whole run so either
// opens on a board made earlier, and each chapter's twists
public partial class Main
{
    private readonly Dictionary<int, ChapterTwists> chapterTwists = [];
    private MenuBoardSupply menuBoards;

    // Built on first use from the config
    private MenuBoardSupply MenuBoardSupply => menuBoards ??= new MenuBoardSupply(
        new MenuBoards(GameConfigFile.Current.MenuBoard, GameConfigFile.Current.Generator).Make,
        () => MapSeeds.From(DateTime.UtcNow.Ticks, seedCounter++));

    // The last unlocked chapter's board. While the intro plays it's only searched for, so building it can't hold the intro up
    private void ShowBoard(ModeSelect menu)
    {
        menu.Backdrop.Held = intro is not null;
        menu.Backdrop.Open(MenuBoardSupply, [TwistsOf(Progress().Furthest)], 0);
    }

    // One for each page, opening on the chapter asked for
    private void ShowBoards(LevelSelect select, CampaignProgress progress, Chapter chapter)
    {
        var open = progress.OpenChapters.ToList();
        var page = Math.Max(0, open.FindIndex(shown => shown.Number == chapter.Number));
        select.Backdrop.Open(MenuBoardSupply, open.Select(TwistsOf).ToArray(), page);
    }

    private ChapterTwists TwistsOf(Chapter chapter)
    {
        if (!chapterTwists.TryGetValue(chapter.Number, out var twists))
        {
            twists = ChapterTwists.Of(chapter.Levels);
            chapterTwists[chapter.Number] = twists;
        }
        return twists;
    }
}
