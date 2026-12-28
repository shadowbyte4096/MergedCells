namespace MergedCells.Core.Tests;

public class LibraryNamesTests
{
    [Theory]
    [InlineData("Ring Road")]
    [InlineData("Level 1.5")]
    [InlineData("No. 10")]
    [InlineData("1234")]
    [InlineData("Snap Shut")]
    [InlineData("Discordant")]
    [InlineData("Café 👩‍👩‍👧‍👦")]
    public void Ordinary_names_are_allowed(string name)
    {
        Assert.True(LibraryNames.Allows(name, 16));
    }

    [Theory]
    [InlineData("bit.ly/a1")]
    [InlineData("discord.gg/abc")]
    [InlineData("www.x")]
    [InlineData("http://x")]
    [InlineData("me@x")]
    [InlineData("@zac123")]
    [InlineData("07700900123")]
    [InlineData("07700 900 123")]
    [InlineData("insta zac123")]
    [InlineData("TikTok zac")]
    [InlineData("ｂｉｔ．ｌｙ")] // full-width letters
    public void Names_that_could_lead_somewhere_are_refused(string name)
    {
        Assert.False(LibraryNames.Allows(name, 16));
    }

    // Zero-width characters draw nothing, so other players would see the plain word
    [Theory]
    [InlineData("disc\u200Dord")]
    [InlineData("disc\u200Bord")]
    [InlineData("disc\u00ADord")]
    [InlineData("disc\u2060ord")]
    [InlineData("disc\uFE0Ford")]
    [InlineData("disc\U000E0020ord")]
    [InlineData("bit.\u200Dly/a1")]
    [InlineData("0\u200D7700900123")]
    public void Invisible_characters_hide_nothing(string name)
    {
        Assert.False(LibraryNames.Allows(name, 16));
    }

    [Theory]
    [InlineData("\u200B")]
    [InlineData("\u3164")]
    [InlineData("\u2800")]
    [InlineData("\u200B \u200B")]
    public void Names_that_show_nothing_are_refused(string name)
    {
        Assert.False(LibraryNames.Allows(name, 16));
    }

    [Fact]
    public void Name_over_the_limit_is_refused()
    {
        Assert.False(LibraryNames.Allows(new string('a', 17), 16));
    }
}
