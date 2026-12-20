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

    [Fact]
    public void Name_over_the_limit_is_refused()
    {
        Assert.False(LibraryNames.Allows(new string('a', 17), 16));
    }
}
