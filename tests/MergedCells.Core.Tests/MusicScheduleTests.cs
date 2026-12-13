using AutoFixture;

namespace MergedCells.Core.Tests;

public class MusicScheduleTests
{
    private const int Phrases = 6;

    private static readonly MusicConfig Config = MusicConfigTests.Config();

    private static MusicSchedule Schedule(MusicConfig? config = null, int phrases = Phrases, ulong? seed = null) =>
        new(config ?? Config, phrases, seed ?? new Fixture().Create<ulong>());

    private static int[] Take(MusicSchedule schedule, int count) => Enumerable.Range(0, count).Select(_ => schedule.Next()).ToArray();

    [Fact]
    public void Nothing_is_due_before_the_first_wait()
    {
        Assert.False(Schedule().Advance(Config.FirstSeconds - 0.01));
    }

    [Fact]
    public void A_phrase_is_due_after_the_first_wait()
    {
        Assert.True(Schedule().Advance(Config.FirstSeconds));
    }

    [Fact]
    public void A_phrase_stays_due_until_it_is_taken()
    {
        var schedule = Schedule();
        schedule.Advance(Config.FirstSeconds);

        Assert.True(schedule.Advance(0.01));
    }

    [Fact]
    public void Nothing_is_due_while_a_phrase_plays()
    {
        var schedule = Schedule();
        schedule.Next();

        Assert.False(schedule.Advance(1000));
    }

    [Fact]
    public void Rest_starts_a_whole_new_silence()
    {
        var schedule = Schedule();
        schedule.Advance(1000);
        schedule.Rest();

        Assert.False(schedule.Advance(Config.MinSilenceSeconds - 0.01));
    }

    [Fact]
    public void A_silence_is_over_by_its_longest()
    {
        var schedule = Schedule();
        schedule.Next();
        schedule.Rest();

        Assert.True(schedule.Advance(Config.MaxSilenceSeconds));
    }

    [Fact]
    public void Silences_differ()
    {
        var schedule = Schedule(seed: 1);
        var overAtTheMiddle = Enumerable.Range(0, 50).Select(_ =>
        {
            schedule.Rest();
            return schedule.Advance((Config.MinSilenceSeconds + Config.MaxSilenceSeconds) / 2);
        });

        Assert.Equal(2, overAtTheMiddle.Distinct().Count());
    }

    [Fact]
    public void Equal_silences_work()
    {
        var schedule = Schedule(MusicConfigTests.Config("maxSilenceSeconds", Config.MinSilenceSeconds));
        schedule.Rest();

        Assert.True(schedule.Advance(Config.MinSilenceSeconds));
    }

    [Fact]
    public void Every_phrase_plays_once_a_round()
    {
        var schedule = Schedule();

        Assert.All(Enumerable.Range(0, 3), _ => Assert.Equal(Enumerable.Range(0, Phrases), Take(schedule, Phrases).Order()));
    }

    [Fact]
    public void No_phrase_plays_twice_in_a_row()
    {
        foreach (var seed in Enumerable.Range(1, 20))
        {
            var order = Take(Schedule(seed: (ulong)seed), 600);

            Assert.DoesNotContain(order.Zip(order.Skip(1)), pair => pair.First == pair.Second);
        }
    }

    [Fact]
    public void A_skipped_phrase_is_not_used_up()
    {
        var schedule = Schedule();
        for (var i = 0; i < 5; i++)
        {
            schedule.Advance(1000);
            schedule.Rest();
        }

        Assert.Equal(Enumerable.Range(0, Phrases), Take(schedule, Phrases).Order());
    }

    [Fact]
    public void Any_phrase_can_open()
    {
        var opening = Enumerable.Range(1, 200).Select(seed => Schedule(seed: (ulong)seed).Next());

        Assert.Equal(Enumerable.Range(0, Phrases), opening.Distinct().Order());
    }

    [Fact]
    public void One_phrase_repeats()
    {
        Assert.Equal([0, 0, 0], Take(Schedule(phrases: 1), 3));
    }

    [Fact]
    public void A_seed_gives_the_same_order()
    {
        var seed = new Fixture().Create<ulong>();

        Assert.Equal(Take(Schedule(seed: seed), 20), Take(Schedule(seed: seed), 20));
    }
}
