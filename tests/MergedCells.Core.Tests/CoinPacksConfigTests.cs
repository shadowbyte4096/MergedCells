using AutoFixture.Xunit3;

namespace MergedCells.Core.Tests;

public class CoinPacksConfigTests
{
    private const string Id = "coins_small";

    private static CoinPacksConfig With(params CoinPack[] packs) => new() { Packs = packs };

    private static CoinPack Pack(string id, int coins) => new() { Id = id, Coins = coins };

    private static string? RefusedBy(CoinPacksConfig config) =>
        Assert.Throws<ArgumentOutOfRangeException>(config.CheckRanges).ParamName;

    [Theory]
    [AutoData]
    public void CoinsFor_a_pack_is_its_amount(int coins, int other)
    {
        Assert.Equal(coins, With(Pack("other", other), Pack(Id, coins)).CoinsFor(Id));
    }

    [Theory]
    [AutoData]
    public void CoinsFor_an_unknown_id_is_null(int coins)
    {
        Assert.Null(With(Pack(Id, coins)).CoinsFor("other"));
    }

    [Theory]
    [InlineData("coins_small")]
    [InlineData("7.coins_2")]
    public void Good_id_passes(string id)
    {
        Assert.Null(Record.Exception(With(Pack(id, 1)).CheckRanges));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Coins")]
    [InlineData("_coins")]
    [InlineData(".coins")]
    [InlineData("coins-small")]
    [InlineData("coins small")]
    [InlineData("android.test.purchased")]
    public void Bad_id_is_refused_by_name(string id)
    {
        Assert.Equal($"coinPacks.packs.{id}", RefusedBy(With(Pack(id, 1))));
    }

    [Fact]
    public void Repeated_id_is_refused()
    {
        Assert.Equal($"coinPacks.packs.{Id}", RefusedBy(With(Pack(Id, 1), Pack(Id, 2))));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(1_000_000)]
    public void Amount_at_either_end_passes(int coins)
    {
        Assert.Null(Record.Exception(With(Pack(Id, coins)).CheckRanges));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(1_000_001)]
    public void Amount_out_of_range_is_refused(int coins)
    {
        Assert.Equal($"coinPacks.packs.{Id}", RefusedBy(With(Pack(Id, coins))));
    }

    [Fact]
    public void No_packs_is_refused()
    {
        Assert.Equal("coinPacks.packs", RefusedBy(With()));
    }
}
