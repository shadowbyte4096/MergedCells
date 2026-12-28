using System.Globalization;

namespace MergedCells.Core;

/// <summary>
/// The player's progress through the campaign, worked out from the saved bests: each level's stars with its chapter's
/// thresholds, the star total, the chapter gates, which levels are current and next, and each chapter's hints left. A snapshot; nothing here is
/// saved. Main thread only, like <see cref="SaveGame"/>.
/// </summary>
public sealed class CampaignProgress
{
    private readonly Campaign campaign;
    private readonly Dictionary<int, int?> starsById;
    private readonly Dictionary<int, int> gateByChapter;
    private readonly Dictionary<int, int> freeHintsByChapter;
    private readonly int extraHints;

    private CampaignProgress(
        Campaign campaign, Dictionary<int, int?> starsById, Dictionary<int, int> gateByChapter, Dictionary<int, int> freeHintsByChapter, int extraHints, int remembered)
    {
        this.freeHintsByChapter = freeHintsByChapter;
        this.extraHints = extraHints;
        this.campaign = campaign;
        this.starsById = starsById;
        this.gateByChapter = gateByChapter;
        TotalStars = starsById.Values.Sum(stars => stars ?? 0);
        OpenChapters = campaign.Chapters
            .TakeWhile((chapter, index) => index < remembered || gateByChapter[chapter.Number] <= TotalStars)
            .ToArray();
    }

    public int TotalStars { get; }

    // Always the first few chapters: a chapter opens only once the one before it has, as a chapter's own gate
    // percentage can make its gate lower than an earlier one's. Chapters the save remembers opening stay open
    public IReadOnlyList<Chapter> OpenChapters { get; }

    public Chapter Furthest => OpenChapters[^1];

    // The levels the player can copy into the editor, in campaign order
    public IReadOnlyList<Level> ThreeStarred =>
        campaign.Chapters.SelectMany(chapter => chapter.Levels).Where(level => starsById[level.Id] == 3).ToArray();

    /// <summary>
    /// Throws <see cref="ArgumentOutOfRangeException"/> when the config's gate percentage, or any chapter's own, is
    /// outside 0 to 100.
    /// </summary>
    public static CampaignProgress Of(Campaign campaign, SaveGame save, GameConfig config)
    {
        ArgumentNullException.ThrowIfNull(campaign);
        ArgumentNullException.ThrowIfNull(save);
        ArgumentNullException.ThrowIfNull(config);
        CheckPercent(config.Campaign.GatePercent, nameof(config.Campaign.GatePercent));
        foreach (var (number, own) in config.Campaign.ChapterGatePercent)
        {
            CheckPercent(own, $"{nameof(config.Campaign.ChapterGatePercent)}[{number}]");
        }

        var starsById = new Dictionary<int, int?>();
        var gateByChapter = new Dictionary<int, int>();
        var freeHintsByChapter = new Dictionary<int, int>();
        var earlierLevels = 0;
        foreach (var chapter in campaign.Chapters)
        {
            var percent = config.Campaign.ChapterGatePercent.TryGetValue(chapter.Number, out var own)
                ? own
                : config.Campaign.GatePercent;
            gateByChapter[chapter.Number] = (percent * 3 * earlierLevels + 99) / 100;
            foreach (var level in chapter.Levels)
            {
                starsById[level.Id] = save.Stars(level, config.StarsFor(level));
            }
            freeHintsByChapter[chapter.Number] = FreeHintsLeft(chapter, save, config.Hints);
            earlierLevels += chapter.Levels.Count;
        }
        return new CampaignProgress(campaign, starsById, gateByChapter, freeHintsByChapter, save.ExtraHints, save.OpenedChapters);
    }

    // ceil(free × levels ÷ perLevels), less the hints used on the chapter's levels
    private static int FreeHintsLeft(Chapter chapter, SaveGame save, HintsConfig hints)
    {
        var free = (hints.Free * chapter.Levels.Count + hints.PerLevels - 1) / hints.PerLevels;
        var used = chapter.Levels.Sum(level => (long)save.HintsUsed(level));
        return (int)Math.Max(0, free - used);
    }

    private static void CheckPercent(int percent, string name)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(percent, name);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(percent, 100, name);
    }

    // Null when the level hasn't been finished as it is now; a 0-star finish is 0
    public int? Stars(Level level)
    {
        ArgumentNullException.ThrowIfNull(level);
        return starsById.TryGetValue(level.Id, out var stars)
            ? stars
            : throw new ArgumentException($"Level {level.Id} isn't in the campaign.", nameof(level));
    }

    public int Gate(Chapter chapter) => gateByChapter[chapter.Number];

    // Free ones, and any paid for and not used yet, which work in every chapter
    public int HintsLeft(Chapter chapter) => (int)Math.Min(int.MaxValue, (long)FreeHintsLeft(chapter) + extraHints);

    public int FreeHintsLeft(Chapter chapter) => freeHintsByChapter[chapter.Number];

    public bool IsOpen(Chapter chapter) => chapter.Number <= OpenChapters.Count;

    // The first level in the chapter's order without a finish, or null when every level in it is finished
    public Level? Current(Chapter chapter) => chapter.Levels.FirstOrDefault(level => starsById[level.Id] is null);

    // The following level in campaign order when its chapter is open, otherwise null
    public Level? Next(Level level)
    {
        var chapter = campaign.ChapterOf(level);
        var index = campaign.NumberInChapter(level);
        if (index < chapter.Levels.Count)
        {
            return chapter.Levels[index];
        }
        if (chapter.Number == campaign.Chapters.Count)
        {
            return null;
        }
        var following = campaign.Chapters[chapter.Number];
        return IsOpen(following) ? following.Levels[0] : null;
    }

    // The locked chapter that stops Next after this level, or null when nothing locked does
    public ChapterInTheWay? InTheWay(Level level)
    {
        var chapter = campaign.ChapterOf(level);
        if (campaign.NumberInChapter(level) < chapter.Levels.Count || chapter.Number == campaign.Chapters.Count)
        {
            return null;
        }
        var following = campaign.Chapters[chapter.Number];
        return IsOpen(following) ? null : new ChapterInTheWay(following, Gate(following) - TotalStars);
    }
}

// Stars: how many more open it
public sealed record ChapterInTheWay(Chapter Chapter, int Stars)
{
    public string Describe() => string.Create(
        CultureInfo.InvariantCulture, $"{Stars} more {(Stars == 1 ? "star opens" : "stars open")} chapter {Chapter.Number}");
}
