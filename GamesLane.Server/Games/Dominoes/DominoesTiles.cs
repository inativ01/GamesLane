namespace GamesLane.Server.Games.Dominoes;

/// <summary>
/// A domino tile: its two ends, <see cref="Low"/> no higher than <see cref="High"/>.
/// </summary>
public record Tile(int Low, int High)
{
    /// <summary>Whether both ends are the same (a double).</summary>
    public bool IsDouble => Low == High;

    /// <summary>The pips on the tile: the sum of its ends.</summary>
    public int Pips => Low + High;

    /// <summary>Whether one of its ends is <paramref name="value"/>.</summary>
    public bool Has(int value) => Low == value || High == value;

    /// <summary>The other end than <paramref name="value"/> (for a double, the same).</summary>
    public int Other(int value) => Low == value ? High : Low;

    /// <summary>Short text such as <c>"3-5"</c>, low end first; also sent to the pages.</summary>
    public override string ToString() => $"{Low}-{High}";

    /// <summary>A tile with the ends in any order.</summary>
    public static Tile Of(int a, int b) => new(Math.Min(a, b), Math.Max(a, b));

    /// <summary>Parses short text such as <c>"3-5"</c> or <c>"5-3"</c>; throws <see cref="FormatException"/> otherwise.</summary>
    public static Tile Parse(string text)
    {
        var parts = text.Split('-');
        return parts.Length == 2 && int.TryParse(parts[0], out var a) && int.TryParse(parts[1], out var b) && a >= 0 && b >= 0
            ? Of(a, b)
            : throw new FormatException($"Unknown tile '{text}'.");
    }
}

/// <summary>
/// A tile placed in a line, in the direction it was laid: <see cref="Left"/> is the end that touches the tile
/// before it, <see cref="Right"/> the end that is open (or touches the next one).
/// </summary>
public record LaidTile(int Left, int Right)
{
    /// <summary>Whether both ends are the same (a double).</summary>
    public bool IsDouble => Left == Right;

    /// <summary>Short text such as <c>"3-5"</c>, in the direction it was laid.</summary>
    public override string ToString() => $"{Left}-{Right}";
}

/// <summary>
/// The domino sets.
/// </summary>
public static class DominoesTiles
{
    /// <summary>
    /// Every tile of the set up to double <paramref name="highest"/>: 28 tiles for double-six, 91 for double-twelve.
    /// </summary>
    public static Tile[] Set(int highest) =>
        [.. Enumerable.Range(0, highest + 1).SelectMany(low => Enumerable.Range(low, highest - low + 1).Select(high => new Tile(low, high)))];

    /// <summary>The pips of tiles, e.g. a hand's.</summary>
    public static int Pips(IEnumerable<Tile> tiles) => tiles.Sum(t => t.Pips);

    /// <summary>The tiles in hand order: from the lowest low end, then the lowest high end.</summary>
    public static IEnumerable<Tile> Sorted(IEnumerable<Tile> tiles) => tiles.OrderBy(t => t.Low).ThenBy(t => t.High);
}

/// <summary>A tile's position in half-tile units and its clockwise rotation.</summary>
public record DominoesBoardTile(string Tile, int X, int Y, int Rotation, IReadOnlyList<int> Targets);

/// <summary>A connected layout of the line and its spinner arms.</summary>
public record DominoesBoard(int Width, int Height, IReadOnlyList<DominoesBoardTile> Tiles);

/// <summary>Places each arm in its own quadrant, folding it back when a row is full.</summary>
public static class DominoesLayout
{
    private readonly record struct Point(int X, int Y)
    {
        public static Point operator +(Point a, Point b) => new(a.X + b.X, a.Y + b.Y);
        public static Point operator -(Point a) => new(-a.X, -a.Y);
    }

    private readonly record struct Placement(LaidTile Tile, Point First, Point Second);

    /// <summary>Creates a layout from the line and its spinner arms.</summary>
    public static DominoesBoard Create(IReadOnlyList<LaidTile> line, int? spinner,
        IReadOnlyList<LaidTile> north, IReadOnlyList<LaidTile> south)
    {
        if (line.Count == 0)
        {
            return new DominoesBoard(1, 1, []);
        }

        var rootIndex = spinner is { } value
            ? Enumerable.Range(0, line.Count).First(i => line[i].IsDouble && line[i].Left == value)
            : line.Count / 2;
        var root = line[rootIndex];
        var rootSecond = root.IsDouble ? new Point(0, 1) : new Point(1, 0);
        var positions = new List<(Placement Placement, List<int> Targets)>
        {
            (new Placement(root, new Point(0, 0), rootSecond), []),
        };
        var rootTargets = positions[0].Targets;
        if (rootIndex == 0) rootTargets.Add(0);
        if (rootIndex == line.Count - 1) rootTargets.Add(1);
        if (spinner is not null && north.Count == 0) rootTargets.Add(2);
        if (spinner is not null && south.Count == 0) rootTargets.Add(3);

        var west = line.Take(rootIndex).Reverse().Select(t => new LaidTile(t.Right, t.Left)).ToArray();
        var east = line.Skip(rootIndex + 1).ToArray();
        AddArm(west, 0, p => root.IsDouble ? new Point(-p.X, 1 + p.Y) : new Point(-p.X, p.Y));
        AddArm(east, 1, p => root.IsDouble ? new Point(p.X, -p.Y) : new Point(1 + p.X, -p.Y));
        AddArm(north, 2, p => new Point(-p.Y, -p.X));
        AddArm(south, 3, p => new Point(p.Y, 1 + p.X));

        var minX = positions.Min(p => Math.Min(p.Placement.First.X, p.Placement.Second.X));
        var minY = positions.Min(p => Math.Min(p.Placement.First.Y, p.Placement.Second.Y));
        var maxX = positions.Max(p => Math.Max(p.Placement.First.X, p.Placement.Second.X));
        var maxY = positions.Max(p => Math.Max(p.Placement.First.Y, p.Placement.Second.Y));
        return new DominoesBoard(maxX - minX + 1, maxY - minY + 1, [.. positions.Select(p =>
        {
            var first = p.Placement.First;
            var second = p.Placement.Second;
            var rotation = second.X > first.X ? 0 : second.Y > first.Y ? 90 : second.X < first.X ? 180 : 270;
            return new DominoesBoardTile(p.Placement.Tile.ToString(), Math.Min(first.X, second.X) - minX,
                Math.Min(first.Y, second.Y) - minY, rotation, p.Targets);
        })]);

        void AddArm(IReadOnlyList<LaidTile> tiles, int target, Func<Point, Point> transform)
        {
            var arm = PlaceArm(tiles);
            for (var i = 0; i < arm.Count; i++)
            {
                var placed = arm[i];
                positions.Add((new Placement(placed.Tile, transform(placed.First), transform(placed.Second)),
                    i == arm.Count - 1 ? [target] : []));
            }
        }
    }

    private static IReadOnlyList<Placement> PlaceArm(IReadOnlyList<LaidTile> tiles)
    {
        if (tiles.Count == 0) return [];
        var initialWidth = Math.Max(6, (int)Math.Ceiling(Math.Sqrt(tiles.Count * 2.0)));
        for (var width = initialWidth; width <= Math.Max(initialWidth, 2 * tiles.Count + 2); width++)
        {
            var occupied = new HashSet<Point> { new(0, 0) };
            var result = new List<Placement>();
            var remaining = 10000;
            if (Place(0, new Point(0, 0), 1, false)) return result;

            bool Place(int index, Point end, int heading, bool turning)
            {
                if (index == tiles.Count) return true;
                if (--remaining < 0) return false;
                var tile = tiles[index];
                var direction = turning ? -heading : heading;
                var first = end + new Point(direction, 0);
                if (tile.IsDouble)
                {
                    if (Try(first, first + new Point(0, 1), direction, false)) return true;
                    if (Try(first, first + new Point(0, -1), direction, false)) return true;
                }
                else
                {
                    if (Try(first, first + new Point(direction, 0), direction, false)) return true;
                    if (!turning && Try(first, first + new Point(0, 1), heading, true)) return true;
                }
                return false;

                bool Try(Point a, Point b, int nextHeading, bool nextTurning)
                {
                    if (a.X < 1 || b.X < 1 || a.X > width || b.X > width || a.Y < 0 || b.Y < 0
                        || occupied.Contains(a) || occupied.Contains(b)) return false;
                    occupied.Add(a);
                    occupied.Add(b);
                    result.Add(new Placement(tile, a, b));
                    var next = tile.IsDouble ? a : b;
                    if (Place(index + 1, next, nextHeading, nextTurning)) return true;
                    result.RemoveAt(result.Count - 1);
                    occupied.Remove(a);
                    occupied.Remove(b);
                    return false;
                }
            }
        }

        throw new InvalidOperationException("The dominoes board cannot be laid out.");
    }
}
