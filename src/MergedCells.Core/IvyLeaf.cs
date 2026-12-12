namespace MergedCells.Core;

/// <summary>
/// The ivy leaf's outline, for baking its texture: a three-lobed leaf from its stalk at (0, 0.5) to its tip near
/// (1, 0.5), in a unit square.
/// </summary>
public static class IvyLeaf
{
    // Two side lobes, the middle lobe, the tip and the stalk's join, each a disc: (x, y, radius)
    private static readonly (float X, float Y, float Radius)[] Discs =
    [
        (0.32f, 0.3f, 0.2f),
        (0.32f, 0.7f, 0.2f),
        (0.6f, 0.5f, 0.26f),
        (0.84f, 0.5f, 0.14f),
        (0.1f, 0.5f, 0.1f),
    ];

    /// <summary>How far a point lies outside the leaf, in the square's units; negative inside.</summary>
    public static float Distance(float x, float y)
    {
        var distance = float.PositiveInfinity;
        foreach (var (cx, cy, radius) in Discs)
        {
            distance = MathF.Min(distance, MathF.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - radius);
        }
        return distance;
    }
}
