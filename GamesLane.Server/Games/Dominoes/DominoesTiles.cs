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

/// <summary>A tile's position in quarter-tile units and its clockwise rotation.</summary>
public record DominoesBoardTile(string Tile, int X, int Y, int Rotation, IReadOnlyList<int> Targets);

/// <summary>A connected layout of the line and its spinner arms.</summary>
public record DominoesBoard(int Width, int Height, IReadOnlyList<DominoesBoardTile> Tiles);

/// <summary>Places connected tiles with space between unrelated tiles, folding each arm when needed.</summary>
public static class DominoesLayout
{
    private readonly record struct Point(int X, int Y)
    {
        public static Point operator +(Point a, Point b) => new(a.X + b.X, a.Y + b.Y);
    }

    private readonly record struct Placement(LaidTile Tile, Point First, Point Second);

    private readonly record struct Bounds(int Left, int Top, int Right, int Bottom)
    {
        public static Bounds Of(Placement tile) => new(
            Math.Min(tile.First.X, tile.Second.X) - 1, Math.Min(tile.First.Y, tile.Second.Y) - 1,
            Math.Max(tile.First.X, tile.Second.X) + 1, Math.Max(tile.First.Y, tile.Second.Y) + 1);

        public bool Touches(Bounds other) =>
            Left <= other.Right && Right >= other.Left && Top <= other.Bottom && Bottom >= other.Top
            && !((Left == other.Right || Right == other.Left) && (Top == other.Bottom || Bottom == other.Top));

        public bool Overlaps(Bounds other) =>
            Left < other.Right && Right > other.Left && Top < other.Bottom && Bottom > other.Top;
    }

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
        var rootSecond = root.IsDouble ? new Point(1, 3) : new Point(3, 1);
        var positions = new List<(Placement Placement, List<int> Targets)>
        {
            (new Placement(root, new Point(1, 1), rootSecond), []),
        };
        var rootTargets = positions[0].Targets;
        if (rootIndex == 0) rootTargets.Add(0);
        if (rootIndex == line.Count - 1) rootTargets.Add(1);
        if (spinner is not null && north.Count == 0) rootTargets.Add(2);
        if (spinner is not null && south.Count == 0) rootTargets.Add(3);

        var west = line.Take(rootIndex).Reverse().Select(t => new LaidTile(t.Right, t.Left)).ToArray();
        var east = line.Skip(rootIndex + 1).ToArray();
        AddArm(west, 0, p => new Point(-p.X, (root.IsDouble ? 2 : 1) + p.Y));
        AddArm(east, 1, p => new Point((root.IsDouble ? 2 : 4) + p.X, (root.IsDouble ? 2 : 1) - p.Y));
        AddArm(north, 2, p => new Point(1 - p.Y, -p.X));
        AddArm(south, 3, p => new Point(1 + p.Y, 4 + p.X));

        var minX = positions.Min(p => Bounds.Of(p.Placement).Left);
        var minY = positions.Min(p => Bounds.Of(p.Placement).Top);
        var maxX = positions.Max(p => Bounds.Of(p.Placement).Right);
        var maxY = positions.Max(p => Bounds.Of(p.Placement).Bottom);
        return new DominoesBoard(maxX - minX, maxY - minY, [.. positions.Select(p =>
        {
            var first = p.Placement.First;
            var second = p.Placement.Second;
            var rotation = second.X > first.X ? 0 : second.Y > first.Y ? 90 : second.X < first.X ? 180 : 270;
            return new DominoesBoardTile(p.Placement.Tile.ToString(), Math.Min(first.X, second.X) - 1 - minX,
                Math.Min(first.Y, second.Y) - 1 - minY, rotation, p.Targets);
        })]);

        void AddArm(IReadOnlyList<LaidTile> tiles, int target, Func<Point, Point> transform)
        {
            var arm = PlaceArm(tiles, transform, positions.Select(p => p.Placement).ToArray());
            for (var i = 0; i < arm.Count; i++)
            {
                var placed = arm[i];
                positions.Add((placed, i == arm.Count - 1 ? [target] : []));
            }
        }
    }

    private static IReadOnlyList<Placement> PlaceArm(IReadOnlyList<LaidTile> tiles, Func<Point, Point> transform,
        IReadOnlyList<Placement> existing)
    {
        if (tiles.Count == 0) return [];
        var initialWidth = Math.Max(12, (int)Math.Ceiling(Math.Sqrt(tiles.Count * 8.0)));
        for (var width = initialWidth; width <= Math.Max(initialWidth, 4 * tiles.Count + 5); width += 2)
        {
            var result = new List<Placement>();
            // Widen the arm if a compact layout takes too long to find.
            var remaining = 500;
            if (Place(0, new Point(0, 0), 1)) return result;

            bool Place(int index, Point end, int heading)
            {
                if (index == tiles.Count) return true;
                if (--remaining < 0) return false;
                var tile = tiles[index];
                if (tile.IsDouble)
                {
                    var first = end + new Point(heading, -1);
                    if (Try(first, first + new Point(0, 2), end + new Point(2 * heading, 0), heading)) return true;
                }
                else
                {
                    var first = end + new Point(heading, 0);
                    if (Try(first, first + new Point(2 * heading, 0), end + new Point(4 * heading, 0), heading)) return true;
                    if (index > 0 && (index + 1 == tiles.Count || !tiles[index + 1].IsDouble))
                    {
                        var second = first + new Point(0, 2);
                        // Offset the return row so it cannot touch the preceding row.
                        if (Try(first, second, second + new Point(-heading, 1), -heading)) return true;
                    }
                }
                return false;

                bool Try(Point a, Point b, Point next, int nextHeading)
                {
                    // Keep the corridor beside the root free for the other arms.
                    if (Math.Min(a.X, b.X) < (index == 0 ? 1 : 3)
                        || Math.Max(a.X, b.X) + 1 > width || Math.Min(a.Y, b.Y) < -1)
                        return false;
                    var placed = new Placement(tile, transform(a), transform(b));
                    var bounds = Bounds.Of(placed);
                    var previous = result.Count > 0 ? result[^1] : existing[0];
                    if (bounds.Overlaps(Bounds.Of(previous))
                        || existing.Skip(result.Count == 0 ? 1 : 0).Any(other => bounds.Touches(Bounds.Of(other)))
                        || result.Take(Math.Max(0, result.Count - 1)).Any(other => bounds.Touches(Bounds.Of(other))))
                        return false;
                    result.Add(placed);
                    if (Place(index + 1, next, nextHeading)) return true;
                    result.RemoveAt(result.Count - 1);
                    return false;
                }
            }
        }

        throw new InvalidOperationException("The dominoes board cannot be laid out.");
    }
}
