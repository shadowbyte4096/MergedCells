namespace MergedCells.Core;

/// <summary>
/// Grows the Ivy wall style's ivy for a map (the developer's design, chunk 28b): clumps rooted on the walls, about one per
/// <see cref="DecorConfig.IvySquaresPerClump"/> wall squares of each joined group, each spreading in every direction
/// whatever the wall's shape. Every wall square shows at least <see cref="DecorConfig.IvyMinLeaves"/> leaves. Nothing
/// reaches more than <see cref="DecorConfig.IvySpillPercent"/> of a square past a wall, off the map, or onto a square
/// with another tile, a teleporter, the start or the end. Each group draws from its own <see cref="GameRandom"/>, seeded
/// from its first square, so a map always grows the same way and one group never changes another.
/// </summary>
public static class IvyGrowth
{
    public static IvyPlan Grow(Map map, DecorConfig decor)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(decor);
        var walls = new HashSet<Cell>();
        var blocked = new HashSet<Cell> { map.Start, map.End };
        for (var row = 0; row < map.Rows; row++)
        {
            for (var column = 0; column < map.Columns; column++)
            {
                var cell = new Cell(row, column);
                // Every other tile is a mark the player reads, so a twist added later is kept clear too
                switch (map.TileAt(cell))
                {
                    case Tile.Wall:
                        walls.Add(cell);
                        break;
                    case not Tile.None:
                        blocked.Add(cell);
                        break;
                }
            }
        }
        if (walls.Count == 0)
        {
            return IvyPlan.Empty;
        }
        foreach (var pair in map.Teleporters)
        {
            blocked.Add(pair.First);
            blocked.Add(pair.Second);
        }

        var stems = new List<IvyStem>();
        var leaves = new List<IvyLeafSpot>();
        foreach (var group in Groups(map, walls))
        {
            new Clumps(map, walls, blocked, decor, group, stems, leaves).Grow();
        }
        return new IvyPlan(stems, leaves);
    }

    // Edge-joined walls, each group in reading order, the groups in the reading order of their first squares
    private static List<Cell[]> Groups(Map map, HashSet<Cell> walls)
    {
        var groups = new List<Cell[]>();
        var seen = new HashSet<Cell>();
        for (var row = 0; row < map.Rows; row++)
        {
            for (var column = 0; column < map.Columns; column++)
            {
                var first = new Cell(row, column);
                if (!walls.Contains(first) || !seen.Add(first))
                {
                    continue;
                }
                var group = new List<Cell>();
                var queue = new Queue<Cell>([first]);
                while (queue.TryDequeue(out var cell))
                {
                    group.Add(cell);
                    foreach (var next in new[] { new Cell(cell.Row - 1, cell.Column), new Cell(cell.Row + 1, cell.Column), new Cell(cell.Row, cell.Column - 1), new Cell(cell.Row, cell.Column + 1) })
                    {
                        if (walls.Contains(next) && seen.Add(next))
                        {
                            queue.Enqueue(next);
                        }
                    }
                }
                groups.Add(group.OrderBy(cell => cell.Row).ThenBy(cell => cell.Column).ToArray());
            }
        }
        return groups;
    }

    // One group's clumps. Lengths are in squares; x is the column and y the row. The step, wander, branch and leaf
    // spacings are drawing details matched to the chosen mockup (ivy-clumps-v2), not tuning
    private sealed class Clumps(
        Map map, HashSet<Cell> walls, HashSet<Cell> blocked, DecorConfig decor, Cell[] group, List<IvyStem> stems, List<IvyLeafSpot> leaves)
    {
        private const double Step = 0.045;
        private const int FillTries = 4;

        private readonly GameRandom random = new(Seed(group[0]));
        private readonly double spill = decor.IvySpillPercent / 100.0;
        private readonly double leafMin = decor.IvyLeafMinPercent / 100.0;
        private readonly double leafMax = decor.IvyLeafMaxPercent / 100.0;
        private readonly List<IvyLeafSpot> grown = [];

        public void Grow()
        {
            var order = group.ToArray();
            random.Shuffle(order);
            var roots = (group.Length + decor.IvySquaresPerClump - 1) / decor.IvySquaresPerClump;
            foreach (var root in order.Take(roots))
            {
                var x = root.Column + 0.5 + Range(-0.25, 0.25);
                var y = root.Row + 0.5 + Range(-0.25, 0.25);
                var count = random.Next(decor.IvyStemsMin, decor.IvyStemsMax + 1);
                var start = Range(0, 2 * Math.PI);
                var first = stems.Count;
                for (var k = 0; k < count; k++)
                {
                    var heading = start + k * 2 * Math.PI / count + Range(-0.35, 0.35);
                    Stem(root, x, y, heading, Range(0.45, 0.85), Range(0.12, 0.3) * spill / 0.33, depth: 0);
                }
                Leaves(stems.Count - first);
            }
            foreach (var square in group)
            {
                Fill(square);
            }
            leaves.AddRange(grown);
        }

        // A square the clumps left nearly bare grows a small clump of its own, and as a last resort leaves on itself
        private void Fill(Cell square)
        {
            for (var tries = 0; tries < FillTries && OnSquare(square) < decor.IvyMinLeaves; tries++)
            {
                var x = square.Column + 0.5 + Range(-0.15, 0.15);
                var y = square.Row + 0.5 + Range(-0.15, 0.15);
                var start = Range(0, 2 * Math.PI);
                var first = stems.Count;
                for (var k = 0; k < 3; k++)
                {
                    Stem(square, x, y, start + k * 2 * Math.PI / 3 + Range(-0.4, 0.4), Range(0.25, 0.42), 0.06, depth: 1);
                }
                Leaves(stems.Count - first);
            }
            for (var missing = decor.IvyMinLeaves - OnSquare(square); missing > 0; missing--)
            {
                var angle = Range(0, 2 * Math.PI);
                var size = Range(leafMin, leafMax);
                var x = square.Column + 0.5 - Math.Cos(angle) * size / 2 + Range(-0.15, 0.15);
                var y = square.Row + 0.5 - Math.Sin(angle) * size / 2 + Range(-0.15, 0.15);
                grown.Add(new IvyLeafSpot(square, new IvyPoint(y, x), angle, size, Tone()));
            }
        }

        private int OnSquare(Cell square) =>
            grown.Count(leaf => SquareOf(leaf.Base.Column + Math.Cos(leaf.Angle) * leaf.Size / 2, leaf.Base.Row + Math.Sin(leaf.Angle) * leaf.Size / 2) == square);

        private void Stem(Cell from, double x, double y, double heading, double budget, double offWallBudget, int depth)
        {
            var points = new List<IvyPoint> { new(y, x) };
            var used = 0.0;
            var offWall = 0.0;
            var turn = Range(-0.18, 0.18);
            var nextBranch = Range(0.14, 0.3);
            while (used < budget)
            {
                turn = Math.Clamp(turn + Range(-0.12, 0.12), -0.3, 0.3);
                heading += turn;
                var nx = x + Math.Cos(heading) * Step;
                var ny = y + Math.Sin(heading) * Step;
                if (!Allowed(nx, ny, spill))
                {
                    break;
                }
                if (!walls.Contains(SquareOf(nx, ny)))
                {
                    offWall += Step;
                    if (offWall > offWallBudget)
                    {
                        break;
                    }
                }
                (x, y) = (nx, ny);
                points.Add(new IvyPoint(y, x));
                used += Step;
                if (depth < 2 && used > nextBranch && used < budget - 0.1)
                {
                    nextBranch = used + Range(0.18, 0.34);
                    var side = Range(0, 1) < 0.5 ? -1 : 1;
                    Stem(from, x, y, heading + side * Range(0.5, 1.1), (budget - used) * Range(0.45, 0.75), offWallBudget * 0.6, depth + 1);
                }
            }
            if (points.Count > 2)
            {
                stems.Add(new IvyStem(from, depth == 0, points));
            }
        }

        // Leaves along the newest stems at irregular spacing, mostly alternating sides; fewer off the wall
        private void Leaves(int newest)
        {
            foreach (var stem in stems.Skip(stems.Count - newest))
            {
                var along = 0.0;
                var at = Range(0.05, 0.12);
                var side = 1;
                for (var i = 1; i < stem.Points.Count; i++)
                {
                    var (a, b) = (stem.Points[i - 1], stem.Points[i]);
                    along += Math.Sqrt((b.Row - a.Row) * (b.Row - a.Row) + (b.Column - a.Column) * (b.Column - a.Column));
                    if (along < at)
                    {
                        continue;
                    }
                    at = along + Range(0.08, 0.17);
                    side = Range(0, 1) < 0.8 ? -side : side;
                    var angle = Math.Atan2(b.Row - a.Row, b.Column - a.Column) + side * Range(0.6, 1.3);
                    var size = Range(leafMin, leafMax);
                    var middleX = b.Column + Math.Cos(angle) * size / 2;
                    var middleY = b.Row + Math.Sin(angle) * size / 2;
                    if (!walls.Contains(SquareOf(middleX, middleY)) && Range(0, 1) < 0.55)
                    {
                        continue;
                    }
                    if (!Allowed(middleX, middleY, spill + 0.05) || !Allowed(b.Column + Math.Cos(angle) * size, b.Row + Math.Sin(angle) * size, spill + 0.09))
                    {
                        continue;
                    }
                    grown.Add(new IvyLeafSpot(stem.From, b, angle, size, Tone()));
                }
            }
        }

        private int Tone() => Range(0, 1) < 0.5 ? 0 : Range(0, 1) < 0.6 ? 1 : 2;

        // On a wall, or on the map off any mark and within the limit of a wall. A wall within half a square of a point is
        // in the 3×3 squares round it, which covers every limit used here
        private bool Allowed(double x, double y, double limit)
        {
            var square = SquareOf(x, y);
            if (walls.Contains(square))
            {
                return true;
            }
            if (square.Row < 0 || square.Column < 0 || square.Row >= map.Rows || square.Column >= map.Columns || blocked.Contains(square))
            {
                return false;
            }
            var nearest = double.PositiveInfinity;
            for (var row = square.Row - 1; row <= square.Row + 1; row++)
            {
                for (var column = square.Column - 1; column <= square.Column + 1; column++)
                {
                    if (walls.Contains(new Cell(row, column)))
                    {
                        var dx = Math.Max(Math.Max(column - x, x - (column + 1)), 0);
                        var dy = Math.Max(Math.Max(row - y, y - (row + 1)), 0);
                        nearest = Math.Min(nearest, Math.Sqrt(dx * dx + dy * dy));
                    }
                }
            }
            return nearest <= limit;
        }

        private double Range(double min, double max) => min + (max - min) * (random.NextUInt() / 4294967296.0);

        private static Cell SquareOf(double x, double y) => new((int)Math.Floor(y), (int)Math.Floor(x));

        private static ulong Seed(Cell first) => unchecked((ulong)(first.Row * 65_599 + first.Column) * 0x9E3779B97F4A7C15UL + 1UL);
    }
}
