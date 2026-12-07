namespace MergedCells.Core;

/// <summary>The config's <c>levelSelect</c> group: how a chapter's page follows a sideways drag and turns.</summary>
public sealed record LevelSelectConfig
{
    // How long a page takes to slide into place after the finger lifts
    public required double PageSeconds { get; init; }

    // How far past rest, as a percentage of the page's width, a drag must be to turn the page whatever its speed
    public required float TurnPercent { get; init; }

    // How much of the drag a page with no neighbour on that side follows, as a percentage
    public required float EdgePercent { get; init; }

    // In viewport units a second: a lift at least this fast toward a neighbour turns to it
    public required float FlickSpeed { get; init; }

    // The flick speed is measured over at least this much of the drag's end, so input noise between two events can't decide it
    public required double FlickSeconds { get; init; }

    // Where a chapter's page opens: its current level's tile this far down the page's visible height, as a percentage
    public required float CurrentTilePercent { get; init; }

    public void CheckRanges()
    {
        if (!double.IsFinite(PageSeconds) || PageSeconds <= 0)
        {
            throw new ArgumentOutOfRangeException("levelSelect.pageSeconds", PageSeconds, "Must be positive.");
        }
        if (!(TurnPercent > 0 && TurnPercent < 100))
        {
            throw new ArgumentOutOfRangeException("levelSelect.turnPercent", TurnPercent, "Must be above 0 and below 100.");
        }
        if (!(EdgePercent >= 0 && EdgePercent <= 100))
        {
            throw new ArgumentOutOfRangeException("levelSelect.edgePercent", EdgePercent, "Must be from 0 to 100.");
        }
        if (!float.IsFinite(FlickSpeed) || FlickSpeed <= 0)
        {
            throw new ArgumentOutOfRangeException("levelSelect.flickSpeed", FlickSpeed, "Must be positive.");
        }
        if (!double.IsFinite(FlickSeconds) || FlickSeconds <= 0)
        {
            throw new ArgumentOutOfRangeException("levelSelect.flickSeconds", FlickSeconds, "Must be positive.");
        }
        if (!(CurrentTilePercent >= 0 && CurrentTilePercent <= 100))
        {
            throw new ArgumentOutOfRangeException("levelSelect.currentTilePercent", CurrentTilePercent, "Must be from 0 to 100.");
        }
    }
}
