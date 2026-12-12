namespace MergedCells.Core;

/// <summary>
/// The patterns inside the Bricks and Planks wall styles, and the rim every bought style draws round a wall, for the
/// texture bakers. Points are measured from a square's top-left corner in square units. Bricks repeat every half square
/// both ways and boards run on across a joined side, so joined walls join.
/// </summary>
public static class WallPatterns
{
    // The rim's depth, in from the wall's edge
    public const float RimWidth = 0.07f;

    private const float Course = 0.25f;
    private const float BrickLength = 0.5f;
    private const float BrickInset = 0.03f;
    private const float BrickCorner = 0.035f;
    private const float Boards = 3;

    // Where each board, nearest the top or left first, has its one end, along the square
    private static readonly float[] BoardEnds = [0.2f, 0.57f, 0.94f];

    /// <summary>How far a point lies inside the wall's edge (ring 0 of a single ring); negative outside it.</summary>
    public static float Rim(WallSides walls, float x, float y, float inset, float corner) =>
        WallRings.Distance(walls, x, y, inset, corner, 0, 1);

    /// <summary>
    /// How far a point lies inside its brick, negative in the mortar: four courses a square, bricks half a square long,
    /// odd courses offset a quarter.
    /// </summary>
    public static float Mortar(float x, float y)
    {
        var course = (int)MathF.Floor(y / Course);
        var offset = (course & 1) == 1 ? BrickLength / 2 : 0;
        var alongBrick = Wrap(x - offset, BrickLength) - BrickLength / 2;
        var acrossBrick = Wrap(y, Course) - Course / 2;
        var halfLength = BrickLength / 2 - BrickInset - BrickCorner;
        var halfHeight = Course / 2 - BrickInset - BrickCorner;
        var qx = MathF.Abs(alongBrick) - halfLength;
        var qy = MathF.Abs(acrossBrick) - halfHeight;
        var outside = MathF.Sqrt(MathF.Max(qx, 0) * MathF.Max(qx, 0) + MathF.Max(qy, 0) * MathF.Max(qy, 0)) + MathF.Min(MathF.Max(qx, qy), 0);
        return BrickCorner - outside;
    }

    /// <summary>Boards run across a square with a wall left or right of it, else down one with a wall above or below, else across.</summary>
    public static bool AcrossBoards(WallSides walls) =>
        (walls & (WallSides.Left | WallSides.Right)) != 0 || (walls & (WallSides.Up | WallSides.Down)) == 0;

    /// <summary>How far a point lies from the nearest line between boards, or from its own board's end.</summary>
    public static float BoardLine(WallSides walls, float x, float y)
    {
        var (along, across) = AcrossBoards(walls) ? (x, y) : (y, x);
        var nearestLine = MathF.Abs(across * Boards - MathF.Round(across * Boards)) / Boards;
        var board = Math.Clamp((int)MathF.Floor(across * Boards), 0, (int)Boards - 1);
        return MathF.Min(nearestLine, MathF.Abs(along - BoardEnds[board]));
    }

    private static float Wrap(float value, float period) => value - MathF.Floor(value / period) * period;
}
