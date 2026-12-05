using System.Numerics;

namespace MergedCells.Core;

// An off-screen badge: its centre in viewport units, and the angle in radians (+y down) from it toward its target
public readonly record struct EdgeMark(Vector2 Centre, float Angle);

public static class EdgePointer
{
    /// <summary>
    /// Places the badge for a target outside the band: where the ray from the band's middle to the target crosses the
    /// band shrunk by <paramref name="inset"/> on every side. An axis narrower than twice the inset shrinks to its middle
    /// line, and the badge moves along the line that leaves by the ray's direction. Null when the target is inside the
    /// band, edges included.
    /// </summary>
    public static EdgeMark? Place(BoardRect band, Vector2 target, float inset)
    {
        if (target.X >= band.Left && target.X <= band.Right && target.Y >= band.Top && target.Y <= band.Bottom)
        {
            return null;
        }

        var middle = band.Centre;
        var ray = target - middle;
        var angle = MathF.Atan2(ray.Y, ray.X);
        var half = new Vector2(MathF.Max(band.Width / 2 - inset, 0), MathF.Max(band.Height / 2 - inset, 0));
        // The ray would meet a line only at the middle, and leave along it only when exactly level with it
        if (half.X == 0 || half.Y == 0)
        {
            return new EdgeMark(middle + half * Vector2.Normalize(ray), angle);
        }
        var scale = MathF.Min(Reach(half.X, ray.X), Reach(half.Y, ray.Y));
        return new EdgeMark(middle + ray * scale, angle);
    }

    // The fraction of the ray that reaches the shrunk band's side on one axis; a ray with no part along it never does
    private static float Reach(float half, float along) => along == 0 ? float.PositiveInfinity : half / MathF.Abs(along);
}
