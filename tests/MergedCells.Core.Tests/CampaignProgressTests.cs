using AutoFixture.Xunit3;

namespace MergedCells.Core.Tests;

// Par 3 with the shipped thresholds: 3 moves earn 3 stars, 4–5 earn 2, 6–7 earn 1, 8 or more earn 0
public class CampaignProgressTests
{
    private static readonly StarsConfig ShippedStars = new()
    {
        TwoStarMinExtraMoves = 2,
        TwoStarExtraParPercent = 50,
        OneStarMinExtraMoves = 4,
        OneStarExtraParPercent = 100,
    };

    private static GameConfig Config(
        int gatePercent = 55,
        IReadOnlyDictionary<int, StarsConfig>? chapterStars = null,
        IReadOnlyDictionary<int, int>? chapterGatePercent = null,
        IReadOnlyDictionary<int, StarsConfig>? levelStars = null,
        HintsConfig? hints = null) =>
        GameConfig.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "game_config.json"))) with
        {
            Stars = ShippedStars,
            Campaign = new CampaignConfig
            {
                GatePercent = gatePercent,
                ChapterGatePercent = chapterGatePercent ?? new Dictionary<int, int>(),
                ChapterStars = chapterStars ?? new Dictionary<int, StarsConfig>(),
                LevelStars = levelStars ?? new Dictionary<int, StarsConfig>(),
            },
            Hints = hints ?? Hints(5, 15),
        };

    private static HintsConfig Hints(int free, int perLevels) =>
        new() { Free = free, Coins = 1, PerLevels = perLevels, FadeSeconds = 0.2, HoldSeconds = 0.5 };

    private static Level LevelWith(int id, int chapter, int par = 3) => new(id, $"Level {id}", chapter, TestMaps.Example(), par);

    // Chapters of 2, 2 and 1 levels: IDs 1–2, 3–4 and 5
    private static Campaign Campaign(int firstPar = 3) => MergedCells.Core.Campaign.Parse(
        """{"chapters":[{"name":"A","levels":[1,2]},{"name":"B","levels":[3,4]},{"name":"C","levels":[5]}]}""",
        [LevelWith(1, 1, firstPar), LevelWith(2, 1), LevelWith(3, 2), LevelWith(4, 2), LevelWith(5, 3)]);

    private static Level Level(Campaign campaign, int id) => campaign.Levels.Single(level => level.Id == id);

    private static SaveGame Finished(Campaign campaign, params (int Id, int Moves)[] finishes)
    {
        var save = new SaveGame();
        foreach (var (id, moves) in finishes)
        {
            save.RecordFinish(Level(campaign, id), moves, ShippedStars);
        }
        return save;
    }

    private static string Numbers(IEnumerable<Chapter> chapters) => string.Join(",", chapters.Select(chapter => chapter.Number));

    // Level 2 earns 3 stars, level 1 two, level 3 three: campaign order, not the order they were finished in
    [Fact]
    public void Three_starred_lists_only_3_star_levels_in_order()
    {
        var campaign = Campaign();

        var progress = CampaignProgress.Of(campaign, Finished(campaign, (3, 3), (1, 4), (2, 3)), Config());

        Assert.Equal([2, 3], progress.ThreeStarred.Select(level => level.Id));
    }

    // Par is in the fingerprint, so a 3-star best from par 3 doesn't count once level 1's par is 4
    [Fact]
    public void Three_starred_skips_a_stale_best()
    {
        var save = Finished(Campaign(), (1, 3));

        var progress = CampaignProgress.Of(Campaign(firstPar: 4), save, Config());

        Assert.Empty(progress.ThreeStarred);
    }

    [Fact]
    public void Fresh_save_has_no_stars()
    {
        var campaign = Campaign();

        var progress = CampaignProgress.Of(campaign, new SaveGame(), Config());

        Assert.Equal((0, (int?)null), (progress.TotalStars, progress.Stars(Level(campaign, 1))));
    }

    [Fact]
    public void Fresh_save_opens_only_chapter_1()
    {
        var progress = CampaignProgress.Of(Campaign(), new SaveGame(), Config());

        Assert.Equal(("1", 1), (Numbers(progress.OpenChapters), progress.Furthest.Number));
    }

    [Fact]
    public void Total_sums_every_level_s_stars()
    {
        var campaign = Campaign();

        var progress = CampaignProgress.Of(campaign, Finished(campaign, (1, 3), (2, 5), (3, 8)), Config());

        Assert.Equal(5, progress.TotalStars);
    }

    [Theory]
    [InlineData(55, 2, 4)]
    [InlineData(55, 3, 7)]
    [InlineData(100, 3, 12)]
    [InlineData(0, 3, 0)]
    public void Gate_is_the_rounded_up_percentage_of_earlier_stars(int percent, int chapter, int expected)
    {
        var campaign = Campaign();

        var progress = CampaignProgress.Of(campaign, new SaveGame(), Config(percent));

        Assert.Equal(expected, progress.Gate(campaign.Chapters[chapter - 1]));
    }

    [Fact]
    public void Chapter_1_s_gate_is_0()
    {
        var campaign = Campaign();

        Assert.Equal(0, CampaignProgress.Of(campaign, new SaveGame(), Config(100)).Gate(campaign.Chapters[0]));
    }

    [Fact]
    public void Chapter_opens_when_the_total_reaches_its_gate()
    {
        var campaign = Campaign();

        var progress = CampaignProgress.Of(campaign, Finished(campaign, (1, 3), (2, 6)), Config());

        Assert.Equal((4, true, 2), (progress.TotalStars, progress.IsOpen(campaign.Chapters[1]), progress.Furthest.Number));
    }

    [Fact]
    public void Remembered_chapter_stays_open_when_its_gate_is_no_longer_met()
    {
        var campaign = Campaign();
        var save = new SaveGame();
        save.RememberOpened(2);

        Assert.Equal("1,2", Numbers(CampaignProgress.Of(campaign, save, Config()).OpenChapters));
    }

    [Theory]
    [AutoData]
    public void Remembered_count_beyond_the_campaign_opens_every_chapter(byte extra)
    {
        var campaign = Campaign();
        var save = new SaveGame();
        save.RememberOpened(campaign.Chapters.Count + 1 + extra);

        Assert.Equal("1,2,3", Numbers(CampaignProgress.Of(campaign, save, Config()).OpenChapters));
    }

    // 3 + 3 + 2 stars reach chapter 3's gate of 7 at 55%
    [Fact]
    public void Gates_open_beyond_a_smaller_remembered_count()
    {
        var campaign = Campaign();
        var save = Finished(campaign, (1, 3), (2, 3), (3, 4));
        save.RememberOpened(1);

        Assert.Equal("1,2,3", Numbers(CampaignProgress.Of(campaign, save, Config()).OpenChapters));
    }

    [Fact]
    public void Chapter_stays_locked_one_star_short()
    {
        var campaign = Campaign();

        var progress = CampaignProgress.Of(campaign, Finished(campaign, (1, 3), (2, 8)), Config());

        Assert.Equal((3, false), (progress.TotalStars, progress.IsOpen(campaign.Chapters[1])));
    }

    [Fact]
    public void A_zero_star_finish_counts_as_played()
    {
        var campaign = Campaign();

        var progress = CampaignProgress.Of(campaign, Finished(campaign, (1, 8)), Config());

        Assert.Equal(((int?)0, 2), (progress.Stars(Level(campaign, 1)), progress.Current(campaign.Chapters[0])?.Id));
    }

    [Fact]
    public void Chapter_thresholds_change_a_level_s_stars()
    {
        var campaign = Campaign();
        // A 2-star limit of 3 and a 1-star limit of 5 for chapter 1, so 5 moves earn 1 star instead of 2
        var strict = new StarsConfig { TwoStarMinExtraMoves = 0, TwoStarExtraParPercent = 0, OneStarMinExtraMoves = 2, OneStarExtraParPercent = 0 };

        var progress = CampaignProgress.Of(
            campaign, Finished(campaign, (1, 5)), Config(chapterStars: new Dictionary<int, StarsConfig> { [1] = strict }));

        Assert.Equal((int?)1, progress.Stars(Level(campaign, 1)));
    }

    [Fact]
    public void Current_is_the_first_unfinished_level_in_order()
    {
        var campaign = Campaign();

        var progress = CampaignProgress.Of(campaign, Finished(campaign, (1, 3)), Config());

        Assert.Equal(2, progress.Current(campaign.Chapters[0])?.Id);
    }

    [Fact]
    public void Current_skips_finished_levels_after_an_unfinished_one()
    {
        var campaign = Campaign();

        var progress = CampaignProgress.Of(campaign, Finished(campaign, (2, 3)), Config());

        Assert.Equal(1, progress.Current(campaign.Chapters[0])?.Id);
    }

    [Fact]
    public void Current_is_null_when_every_level_is_finished()
    {
        var campaign = Campaign();

        var progress = CampaignProgress.Of(campaign, Finished(campaign, (1, 3), (2, 9)), Config());

        Assert.Null(progress.Current(campaign.Chapters[0]));
    }

    [Fact]
    public void Next_stays_within_a_chapter()
    {
        var campaign = Campaign();

        Assert.Equal(2, CampaignProgress.Of(campaign, new SaveGame(), Config()).Next(Level(campaign, 1))?.Id);
    }

    [Fact]
    public void Next_crosses_into_an_open_chapter()
    {
        var campaign = Campaign();

        var progress = CampaignProgress.Of(campaign, Finished(campaign, (1, 3), (2, 5)), Config());

        Assert.Equal(3, progress.Next(Level(campaign, 2))?.Id);
    }

    [Fact]
    public void Next_is_null_into_a_locked_chapter()
    {
        var campaign = Campaign();

        Assert.Null(CampaignProgress.Of(campaign, new SaveGame(), Config()).Next(Level(campaign, 2)));
    }

    // The example config's 55% of chapter 1's 6 stars is a gate of 4
    [Theory]
    [InlineData(5, 2)]
    [InlineData(8, 4)]
    public void Chapter_in_the_way_says_how_many_stars_it_still_needs(int moves, int stars)
    {
        var campaign = Campaign();

        var inTheWay = CampaignProgress.Of(campaign, Finished(campaign, (1, moves)), Config()).InTheWay(Level(campaign, 2));

        Assert.Equal((2, stars), (inTheWay?.Chapter.Number, inTheWay?.Stars));
    }

    [Theory]
    [InlineData(1, 55)]
    [InlineData(2, 0)]
    [InlineData(5, 0)]
    public void No_chapter_is_in_the_way_of_an_open_level_or_after_the_last(int id, int gatePercent)
    {
        var campaign = Campaign();

        Assert.Null(CampaignProgress.Of(campaign, new SaveGame(), Config(gatePercent)).InTheWay(Level(campaign, id)));
    }

    [Theory]
    [InlineData(1, "1 more star opens chapter 2")]
    [InlineData(12, "12 more stars open chapter 2")]
    public void Chapter_in_the_way_reads_as_a_sentence(int stars, string expected)
    {
        Assert.Equal(expected, new ChapterInTheWay(Campaign().Chapters[1], stars).Describe());
    }

    [Fact]
    public void Next_is_null_after_the_last_level()
    {
        var campaign = Campaign();

        Assert.Null(CampaignProgress.Of(campaign, new SaveGame(), Config(0)).Next(Level(campaign, 5)));
    }

    [Fact]
    public void Stale_best_counts_as_unplayed()
    {
        var save = Finished(Campaign(), (1, 3));
        // The same ID with a different par, so the saved fingerprint no longer matches
        var changed = Campaign(firstPar: 4);

        Assert.Null(CampaignProgress.Of(changed, save, Config()).Stars(Level(changed, 1)));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    public void Gate_percentage_out_of_range_throws(int percent)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => CampaignProgress.Of(Campaign(), new SaveGame(), Config(percent)));
    }

    [Fact]
    public void Default_gate_is_two_thirds_of_earlier_stars()
    {
        var campaign = Campaign();

        var progress = CampaignProgress.Of(campaign, new SaveGame(), Config(66));

        Assert.Equal((4, 8), (progress.Gate(campaign.Chapters[1]), progress.Gate(campaign.Chapters[2])));
    }

    [Fact]
    public void Gate_uses_the_chapter_s_own_percentage()
    {
        var campaign = Campaign();

        var progress = CampaignProgress.Of(campaign, new SaveGame(), Config(55, chapterGatePercent: new Dictionary<int, int> { [3] = 100 }));

        Assert.Equal((4, 12), (progress.Gate(campaign.Chapters[1]), progress.Gate(campaign.Chapters[2])));
    }

    [Fact]
    public void A_chapter_stays_shut_while_the_one_before_it_is_shut()
    {
        var campaign = Campaign();
        var config = Config(55, chapterGatePercent: new Dictionary<int, int> { [2] = 100, [3] = 0 });

        var progress = CampaignProgress.Of(campaign, new SaveGame(), config);

        Assert.Equal((false, "1"), (progress.IsOpen(campaign.Chapters[2]), Numbers(progress.OpenChapters)));
    }

    // Chapter 2's gate is 6 and chapter 3's 0: the remembered chapter 2 is open, so chapter 3's met gate opens it
    [Fact]
    public void A_lower_gate_after_the_remembered_chapters_opens_its_chapter()
    {
        var campaign = Campaign();
        var save = new SaveGame();
        save.RememberOpened(2);
        var config = Config(55, chapterGatePercent: new Dictionary<int, int> { [2] = 100, [3] = 0 });

        Assert.Equal("1,2,3", Numbers(CampaignProgress.Of(campaign, save, config).OpenChapters));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    public void A_chapter_percentage_out_of_range_throws(int percent)
    {
        var config = Config(55, chapterGatePercent: new Dictionary<int, int> { [2] = percent });

        Assert.Throws<ArgumentOutOfRangeException>(() => CampaignProgress.Of(Campaign(), new SaveGame(), config));
    }

    [Fact]
    public void A_level_s_own_thresholds_change_its_stars_and_the_total()
    {
        var campaign = Campaign();
        var save = Finished(campaign, (1, 4));
        var strict = new StarsConfig { TwoStarMinExtraMoves = 0, TwoStarExtraParPercent = 0, OneStarMinExtraMoves = 9, OneStarExtraParPercent = 0 };

        var progress = CampaignProgress.Of(campaign, save, Config(levelStars: new Dictionary<int, StarsConfig> { [1] = strict }));

        Assert.Equal((1, 1), (progress.Stars(Level(campaign, 1)), progress.TotalStars));
    }

    // Chapter 1 has 2 levels, chapter 3 has 1
    [Theory]
    [InlineData(5, 15, 1, 1)]
    [InlineData(5, 2, 1, 5)]
    [InlineData(3, 1, 3, 3)]
    public void Free_hints_scale_with_the_chapter_s_size_rounded_up(int free, int perLevels, int chapter, int expected)
    {
        var campaign = Campaign();

        var progress = CampaignProgress.Of(campaign, new SaveGame(), Config(hints: Hints(free, perLevels)));

        Assert.Equal(expected, progress.HintsLeft(campaign.Chapters[chapter - 1]));
    }

    [Fact]
    public void Hints_used_on_the_chapter_s_levels_count_against_it()
    {
        var campaign = Campaign();
        var save = new SaveGame();
        save.UseHint(Level(campaign, 1));
        save.UseHint(Level(campaign, 1));
        save.UseHint(Level(campaign, 2));

        var progress = CampaignProgress.Of(campaign, save, Config(hints: Hints(5, 2)));

        Assert.Equal(2, progress.HintsLeft(campaign.Chapters[0]));
    }

    [Fact]
    public void Hints_on_another_chapter_s_levels_do_not_count()
    {
        var campaign = Campaign();
        var save = new SaveGame();
        save.UseHint(Level(campaign, 3));

        var progress = CampaignProgress.Of(campaign, save, Config(hints: Hints(5, 2)));

        Assert.Equal(5, progress.HintsLeft(campaign.Chapters[0]));
    }

    [Theory]
    [AutoData]
    public void Hints_left_never_go_below_zero(byte extra)
    {
        var campaign = Campaign();
        var save = new SaveGame();
        for (var use = 0; use <= extra + 1; use++)
        {
            save.UseHint(Level(campaign, 1));
        }

        var progress = CampaignProgress.Of(campaign, save, Config(hints: Hints(5, 15)));

        Assert.Equal(0, progress.HintsLeft(campaign.Chapters[0]));
    }

    [Fact]
    public void No_free_hints_leaves_none()
    {
        var campaign = Campaign();

        var progress = CampaignProgress.Of(campaign, new SaveGame(), Config(hints: Hints(0, 15)));

        Assert.Equal(0, progress.HintsLeft(campaign.Chapters[0]));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Extra_hints_add_to_every_chapter_s(int chapter)
    {
        var campaign = Campaign();
        var save = new SaveGame();
        save.AddExtraHint();

        var progress = CampaignProgress.Of(campaign, save, Config(hints: Hints(5, 2)));

        Assert.Equal(6, progress.HintsLeft(campaign.Chapters[chapter - 1]));
    }

    [Fact]
    public void Free_hints_left_leave_extra_ones_out()
    {
        var campaign = Campaign();
        var save = new SaveGame();
        save.AddExtraHint();

        var progress = CampaignProgress.Of(campaign, save, Config(hints: Hints(5, 2)));

        Assert.Equal(5, progress.FreeHintsLeft(campaign.Chapters[0]));
    }
}
