using AutoFixture.Xunit3;

namespace MergedCells.Core.Tests;

public class WalletPackTests
{
    private static readonly CoinsConfig Config = new() { PerStar = 10, Daily = 20, PerPar = 1, PercentPerScore = 5, MinPerMap = 0 };

    private readonly SaveGame save = new();

    private Wallet Wallet => new(save, Config);

    [Theory]
    [AutoData]
    public void CreditPack_adds_the_coins(string token, ushort before, ushort coins)
    {
        save.AddCoins(before);

        Assert.True(Wallet.CreditPack(token, coins));
        Assert.Equal(before + (long)coins, save.Coins);
    }

    [Theory]
    [AutoData]
    public void CreditPack_records_the_token(string token, ushort coins)
    {
        Wallet.CreditPack(token, coins);

        Assert.Equal([token], save.DeliveredPacks);
    }

    [Theory]
    [AutoData]
    public void CreditPack_again_changes_nothing(string token, ushort coins)
    {
        Wallet.CreditPack(token, coins);

        Assert.False(Wallet.CreditPack(token, coins));
        Assert.Equal((long)coins, save.Coins);
    }

    [Theory]
    [AutoData]
    public void CreditPack_with_an_empty_token_throws_before_adding(ushort coins)
    {
        Assert.Throws<ArgumentException>(() => Wallet.CreditPack("", coins));
        Assert.Equal(0L, save.Coins);
    }

    [Theory]
    [AutoData]
    public void TakeBackPack_restores_the_balance(string token, ushort before, ushort coins)
    {
        save.AddCoins(before);
        Wallet.CreditPack(token, coins);

        Wallet.TakeBackPack(token, coins);

        Assert.Equal((long)before, save.Coins);
    }

    [Theory]
    [AutoData]
    public void TakeBackPack_forgets_the_token(string token, ushort coins)
    {
        Wallet.CreditPack(token, coins);

        Wallet.TakeBackPack(token, coins);

        Assert.Empty(save.DeliveredPacks);
    }

    [Theory]
    [AutoData]
    public void TakeBackPack_of_a_token_never_credited_changes_nothing(string token, ushort before, ushort coins)
    {
        save.AddCoins(before);

        Wallet.TakeBackPack(token, coins);

        Assert.Equal((long)before, save.Coins);
    }
}
