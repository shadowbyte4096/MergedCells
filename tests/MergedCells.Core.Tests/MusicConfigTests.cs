namespace MergedCells.Core.Tests;

public class MusicConfigTests
{
    internal static MusicConfig Config(string? key = null, double value = 0)
    {
        double Number(string name, double otherwise) => name == key ? value : otherwise;
        return new MusicConfig
        {
            VolumePercent = (int)Number("volumePercent", 35),
            FirstSeconds = Number("firstSeconds", 2),
            MinSilenceSeconds = Number("minSilenceSeconds", 8),
            MaxSilenceSeconds = Number("maxSilenceSeconds", 16),
            FadeOutSeconds = Number("fadeOutSeconds", 1),
        };
    }

    [Theory]
    [InlineData("volumePercent", -1)]
    [InlineData("volumePercent", 101)]
    [InlineData("firstSeconds", -0.1)]
    [InlineData("firstSeconds", 60.1)]
    [InlineData("firstSeconds", double.NaN)]
    [InlineData("minSilenceSeconds", -0.1)]
    [InlineData("minSilenceSeconds", 300.1)]
    [InlineData("minSilenceSeconds", double.NaN)]
    [InlineData("maxSilenceSeconds", 7.9)]
    [InlineData("maxSilenceSeconds", 300.1)]
    [InlineData("maxSilenceSeconds", double.NaN)]
    [InlineData("fadeOutSeconds", 0)]
    [InlineData("fadeOutSeconds", 5.1)]
    [InlineData("fadeOutSeconds", double.NaN)]
    public void Music_config_out_of_range_is_refused(string key, double value)
    {
        Assert.Equal("music." + key, Assert.Throws<ArgumentOutOfRangeException>(Config(key, value).CheckRanges).ParamName);
    }

    [Theory]
    [InlineData("volumePercent", 0)]
    [InlineData("volumePercent", 100)]
    [InlineData("firstSeconds", 0)]
    [InlineData("firstSeconds", 60)]
    [InlineData("minSilenceSeconds", 0)]
    [InlineData("maxSilenceSeconds", 8)]
    [InlineData("maxSilenceSeconds", 300)]
    [InlineData("fadeOutSeconds", 5)]
    public void Music_config_at_its_limits_passes(string key, double value)
    {
        Config(key, value).CheckRanges();
    }
}
