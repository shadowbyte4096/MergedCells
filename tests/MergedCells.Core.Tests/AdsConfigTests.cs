namespace MergedCells.Core.Tests;

public class AdsConfigTests
{
    private const string App = "ca-app-pub-12345~67890";
    private const string Unit = "ca-app-pub-12345/67890";

    private static readonly AdsConfig Config = new() { App = App, HintUnit = Unit, Live = true, ContentRating = "PG", WaitSeconds = 20, FreshMinutes = 55 };

    private static string? RefusedBy(AdsConfig config) => Assert.Throws<ArgumentOutOfRangeException>(config.CheckRanges).ParamName;

    [Theory]
    [InlineData("")]
    [InlineData(Unit)]
    [InlineData("ca-app-pub-x~2")]
    [InlineData("ca-app-pub-~2")]
    [InlineData("ca-app-pub-1~")]
    [InlineData(" " + App)]
    [InlineData(App + "\n")]
    public void Bad_app_is_refused(string app)
    {
        Assert.Equal("ads.app", RefusedBy(Config with { App = app }));
    }

    [Theory]
    [InlineData("")]
    [InlineData(App)]
    [InlineData("ca-app-pub-1/x")]
    public void Bad_unit_is_refused(string unit)
    {
        Assert.Equal("ads.hintUnit", RefusedBy(Config with { HintUnit = unit }));
    }

    [Theory]
    [InlineData("")]
    [InlineData("pg")]
    [InlineData("X")]
    public void Unknown_rating_is_refused(string rating)
    {
        Assert.Equal("ads.contentRating", RefusedBy(Config with { ContentRating = rating }));
    }

    [Theory]
    [InlineData("G")]
    [InlineData("PG")]
    [InlineData("T")]
    [InlineData("MA")]
    public void Each_of_google_s_ratings_passes(string rating)
    {
        Assert.Null(Record.Exception((Config with { ContentRating = rating }).CheckRanges));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(60.01)]
    [InlineData(double.NaN)]
    public void Wait_out_of_range_is_refused(double seconds)
    {
        Assert.Equal("ads.waitSeconds", RefusedBy(Config with { WaitSeconds = seconds }));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(60)]
    public void Freshness_out_of_range_is_refused(int minutes)
    {
        Assert.Equal("ads.freshMinutes", RefusedBy(Config with { FreshMinutes = minutes }));
    }

    [Theory]
    [InlineData("dev")]
    [InlineData("1.0")]
    public void Release_build_shows_the_config_s_ads(string build)
    {
        Assert.Equal(Unit, Config.UnitFor(isDebug: false, build));
    }

    [Fact]
    public void Release_build_has_no_ads_while_live_ads_are_off()
    {
        Assert.Null((Config with { Live = false }).UnitFor(isDebug: false, "1.0"));
    }

    [Theory]
    [InlineData(true, "1.0")]
    [InlineData(false, "playtest-123")]
    public void Test_ads_stay_on_while_live_ads_are_off(bool isDebug, string build)
    {
        Assert.Equal(AdsConfig.TestUnit, (Config with { Live = false }).UnitFor(isDebug, build));
    }

    // What the CI names its builds, which are release exports
    [Fact]
    public void Playtest_build_shows_google_s_test_ads()
    {
        Assert.Equal(AdsConfig.TestUnit, Config.UnitFor(isDebug: false, "playtest-123"));
    }

    [Fact]
    public void Debug_build_shows_google_s_test_ads()
    {
        Assert.Equal(AdsConfig.TestUnit, Config.UnitFor(isDebug: true, "1.0"));
    }
}
