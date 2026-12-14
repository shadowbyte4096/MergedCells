using AutoFixture;

namespace MergedCells.Core.Tests;

public class ChapterTwistsTests
{
    private static readonly Fixture Fixture = new();

    private static Level LevelOf(Map map) => new(Fixture.Create<int>(), Fixture.Create<string>(), Fixture.Create<int>(), map, Fixture.Create<int>());

    // A plain level beside each, so a twist counts when any level has it
    private static ChapterTwists Of(Map map) => ChapterTwists.Of([LevelOf(TestMaps.Example()), LevelOf(map)]);

    [Fact]
    public void Of_finds_irregular_blocks()
    {
        var bent = Map.Create(TestMaps.Grid("AAB", "ACC", "DDZ"), new(0, 0), new(2, 2));

        Assert.Equal(new ChapterTwists(true, false, false, false), Of(bent));
    }

    [Fact]
    public void Of_finds_walls()
    {
        var tiles = new Tile[4, 4];
        tiles[0, 3] = Tile.Wall;
        var walled = Map.Create(TestMaps.ExampleRegions(), TestMaps.ExampleStart, TestMaps.ExampleEnd, tiles);

        Assert.Equal(new ChapterTwists(false, true, false, false), Of(walled));
    }

    [Fact]
    public void Of_finds_traps()
    {
        Assert.Equal(new ChapterTwists(false, false, true, false), Of(TestMaps.TrapBesideTheStart()));
    }

    [Fact]
    public void Of_finds_teleporters()
    {
        Assert.Equal(new ChapterTwists(false, false, false, true), Of(TestMaps.TeleporterLane()));
    }

    [Fact]
    public void Of_plain_levels_has_none()
    {
        Assert.Equal(new ChapterTwists(false, false, false, false), Of(TestMaps.Example()));
    }
}
