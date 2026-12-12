namespace MergedCells.Core;

/// <summary>A point in square units: row down, column right, (0, 0) the map's top-left corner.</summary>
public readonly record struct IvyPoint(double Row, double Column);

/// <summary>A stem as a polyline, grown from the wall square <paramref name="From"/>; main stems are drawn thicker.</summary>
public sealed record IvyStem(Cell From, bool Main, IReadOnlyList<IvyPoint> Points);

/// <summary>
/// A leaf from <paramref name="Base"/>, pointing <paramref name="Angle"/> radians clockwise from rightward,
/// <paramref name="Size"/> squares long, in tone 0 (the wall colour) to 2 (palest), grown from wall square
/// <paramref name="From"/>.
/// </summary>
public sealed record IvyLeafSpot(Cell From, IvyPoint Base, double Angle, double Size, int Tone);

/// <summary>A map's ivy, worked out once by <see cref="IvyGrowth.Grow"/>.</summary>
public sealed record IvyPlan(IReadOnlyList<IvyStem> Stems, IReadOnlyList<IvyLeafSpot> Leaves)
{
    public static IvyPlan Empty { get; } = new([], []);
}
