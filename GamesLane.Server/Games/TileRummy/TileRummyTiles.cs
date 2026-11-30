namespace GamesLane.Server.Games.TileRummy;

/// <summary>
/// The colors of the numbered tiles.
/// </summary>
public enum TileColor
{
    Black,
    Blue,
    Red,
    Orange,
}

/// <summary>
/// A tile: a number from 1 to 13 in a color, or a joker (no color, number 0). The set has two of each, told apart by
/// <see cref="Copy"/> (1 or 2).
/// </summary>
public record RummyTile(TileColor? Color, int Number, int Copy)
{
    private const string Letters = "KBRO";

    /// <summary>Whether this is a joker.</summary>
    public bool IsJoker => Color is null;

    /// <summary>A joker.</summary>
    public static RummyTile Joker(int copy) => new(null, 0, copy);

    /// <summary>
    /// Short text such as <c>"R7-1"</c> (the color's letter: K black, B blue, R red, O orange; the number; the copy), or
    /// <c>"J-2"</c> for a joker; also sent to the pages.
    /// </summary>
    public override string ToString() => Color is { } color ? $"{Letters[(int)color]}{Number}-{Copy}" : $"J-{Copy}";

    /// <summary>Parses short text such as <c>"R7-1"</c> or <c>"J-2"</c>; throws <see cref="FormatException"/> otherwise.</summary>
    public static RummyTile Parse(string text)
    {
        var parts = text.Split('-');
        if (parts.Length == 2 && parts[0].Length > 0 && int.TryParse(parts[1], out var copy) && copy is 1 or 2)
        {
            if (parts[0] == "J")
            {
                return Joker(copy);
            }

            var color = Letters.IndexOf(parts[0][0]);
            if (color >= 0 && int.TryParse(parts[0][1..], out var number) && number is >= 1 and <= TileRummyTiles.Highest)
            {
                return new RummyTile((TileColor)color, number, copy);
            }
        }

        throw new FormatException($"Unknown tile '{text}'.");
    }
}

/// <summary>
/// The tile set, and the sets that can be laid on the table: a run (3 or more of one color in a row, 1 to 13, not
/// wrapping around) or a group (3 or 4 of one number, each in a different color). A joker stands for any tile.
/// </summary>
public static class TileRummyTiles
{
    /// <summary>The highest number.</summary>
    public const int Highest = 13;

    /// <summary>The fewest tiles in a set.</summary>
    public const int MinSetSize = 3;

    /// <summary>What a joker left in a rack counts for at the end of a round.</summary>
    public const int JokerPenalty = 30;

    /// <summary>
    /// Every tile: 4 colors × 1 to 13, twice, and 2 jokers (106 tiles).
    /// </summary>
    public static RummyTile[] Set() =>
    [
        .. from copy in new[] { 1, 2 }
           from color in Enum.GetValues<TileColor>()
           from number in Enumerable.Range(1, Highest)
           select new RummyTile(color, number, copy),
        RummyTile.Joker(1),
        RummyTile.Joker(2),
    ];

    /// <summary>The tiles in rack order: by number, then color, jokers last.</summary>
    public static IEnumerable<RummyTile> Sorted(IEnumerable<RummyTile> tiles) =>
        tiles.OrderBy(t => t.IsJoker).ThenBy(t => t.Number).ThenBy(t => t.Color).ThenBy(t => t.Copy);

    /// <summary>What tiles left in a rack count for: their numbers, and <see cref="JokerPenalty"/> for each joker.</summary>
    public static int Penalty(IEnumerable<RummyTile> tiles) => tiles.Sum(t => t.IsJoker ? JokerPenalty : t.Number);

    /// <summary>
    /// Whether <paramref name="tiles"/> make a valid set; if so, <paramref name="arranged"/> holds them in order (a run
    /// from its lowest number, each joker in the place it fills; a group by color, jokers last) and
    /// <paramref name="value"/> the sum of the numbers they stand for. When both a run and a group can be made (one tile
    /// and two jokers), the one worth more is chosen.
    /// </summary>
    public static bool TryArrange(IReadOnlyList<RummyTile> tiles, out RummyTile[] arranged, out int value)
    {
        var run = TryRun(tiles, out var runTiles, out var runValue);
        var group = TryGroup(tiles, out var groupTiles, out var groupValue);
        (arranged, value) = run && (!group || runValue >= groupValue) ? (runTiles, runValue)
            : group ? (groupTiles, groupValue)
            : ([.. tiles], 0);
        return run || group;
    }

    private static bool TryGroup(IReadOnlyList<RummyTile> tiles, out RummyTile[] arranged, out int value)
    {
        (arranged, value) = ([], 0);
        var numbered = tiles.Where(t => !t.IsJoker).ToList();
        if (tiles.Count is < MinSetSize or > 4 || numbered.Count == 0
            || numbered.Any(t => t.Number != numbered[0].Number) || numbered.DistinctBy(t => t.Color).Count() != numbered.Count)
        {
            return false;
        }

        arranged = [.. numbered.OrderBy(t => t.Color), .. tiles.Where(t => t.IsJoker)];
        value = numbered[0].Number * tiles.Count;
        return true;
    }

    private static bool TryRun(IReadOnlyList<RummyTile> tiles, out RummyTile[] arranged, out int value)
    {
        (arranged, value) = ([], 0);
        var numbered = tiles.Where(t => !t.IsJoker).OrderBy(t => t.Number).ToList();
        var jokers = tiles.Where(t => t.IsJoker).ToList();
        if (tiles.Count is < MinSetSize or > Highest || numbered.Count == 0
            || numbered.Any(t => t.Color != numbered[0].Color) || numbered.DistinctBy(t => t.Number).Count() != numbered.Count)
        {
            return false;
        }

        var (low, high) = (numbered[0].Number, numbered[^1].Number);
        var spare = jokers.Count - (high - low + 1 - numbered.Count);
        var after = Math.Min(Math.Max(spare, 0), Highest - high);
        var start = low - (spare - after);
        if (spare < 0 || start < 1)
        {
            return false;
        }

        var next = 0;
        arranged = [.. Enumerable.Range(start, tiles.Count).Select(n => numbered.FirstOrDefault(t => t.Number == n) ?? jokers[next++])];
        value = Enumerable.Range(start, tiles.Count).Sum();
        return true;
    }
}
