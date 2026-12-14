using static MergedCells.Core.Tests.TestMaps;

namespace MergedCells.Core.Tests;

public class LandingSquaresTests
{
    [Fact]
    public void Slide_lands_on_the_first_square_of_a_new_region()
    {
        Assert.Contains(new Cell(0, 2), LandingSquares.From(Example(), new(0, 0)));
    }

    [Fact]
    public void Swipe_that_cant_move_has_none()
    {
        Assert.DoesNotContain(new Cell(0, 0), LandingSquares.From(Example(), new(0, 0)));
    }

    [Fact]
    public void Slide_that_wins_lands_on_the_end()
    {
        Assert.Contains(ExampleEnd, LandingSquares.From(Example(), new(2, 3)));
    }

    [Fact]
    public void Slide_lands_on_the_last_square_before_the_edge()
    {
        var map = Map.Create(Grid("AAAA", "BBBZ"), new(0, 0), new(1, 3));

        Assert.Equal([new(1, 0), new(0, 3)], LandingSquares.From(map, new(0, 0)));
    }

    [Fact]
    public void Slide_lands_on_the_square_before_a_wall()
    {
        var map = Map.Create(Grid("AAAA", "BBBZ"), new(0, 0), new(1, 3), Walls(2, 4, (0, 2)));

        Assert.Equal([new(1, 0), new(0, 1)], LandingSquares.From(map, new(0, 0)));
    }

    // Down enters [2, 0], comes out of [0, 2] and lands on [1, 2], where Right stops at the edge
    [Fact]
    public void Directions_that_land_on_one_square_give_it_once()
    {
        var map = Map.Create(Grid("DDE", "AAA", "BBZ"), new(1, 0), new(2, 2), teleporters: [Pair(2, 0, 0, 2)]);

        Assert.Equal([new(0, 0), new(1, 2)], LandingSquares.From(map, new(1, 0)));
    }

    // From a square where no other slide ends on the start, which would hide a mark for the catch
    [Fact]
    public void Slide_caught_by_a_trap_has_none()
    {
        Assert.Equal([new(1, 3), new(0, 4)], LandingSquares.From(TrapTutorial(), new(0, 3)));
    }

    [Fact]
    public void Slide_through_a_teleporter_lands_where_it_stops()
    {
        Assert.Equal([new(1, 0), new(1, 5)], LandingSquares.From(TeleporterLane(), new(0, 0)));
    }

    [Fact]
    public void Looping_slide_has_none()
    {
        Assert.Equal([new(1, 2)], LandingSquares.From(LoopingLane(), new(0, 2)));
    }
}
