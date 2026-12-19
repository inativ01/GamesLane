using GamesLane.Server.Games.PlayingCards;

namespace GamesLane.Server.Games.Rummy;

/// <summary>
/// What the cards count for: in a set (a first play's points) and left in a hand at the end of a round.
/// </summary>
public enum RummyValues
{
    /// <summary>A 1, 2 to 10 their number, J 11, Q 12, K 13 (an ace after a king 14); a joker left in a hand 30.</summary>
    Tile,

    /// <summary>A 1, 2 to 10 their number, J, Q and K 10 (an ace after a king 11); a joker left in a hand 25.</summary>
    Classic,
}

/// <summary>
/// A card of the game: a playing card or a joker, and which of the identical cards it is (<see cref="Copy"/>, from 1),
/// as the game may be played with two decks and several jokers.
/// </summary>
public record RummyCard(Card Card, int Copy)
{
    /// <summary>Whether this is a joker.</summary>
    public bool IsJoker => Card.IsJoker;

    /// <summary>
    /// Short text such as <c>"7♥#2"</c> or <c>"JOKER#1"</c>: the card's text (which the pages draw) and its copy; also
    /// sent to the pages.
    /// </summary>
    public override string ToString() => $"{Card}#{Copy}";

    /// <summary>Parses short text such as <c>"7♥#2"</c> or <c>"JOKER#1"</c>; throws <see cref="FormatException"/> otherwise.</summary>
    public static RummyCard Parse(string text)
    {
        var at = text.LastIndexOf('#');
        if (at > 0 && int.TryParse(text[(at + 1)..], out var copy) && copy >= 1)
        {
            try
            {
                var card = Card.Parse(text[..at]);
                if (card.Suit != Suit.None)
                {
                    return new RummyCard(card, copy);
                }
            }
            catch (Exception e) when (e is FormatException or OverflowException or ArgumentOutOfRangeException)
            {
            }
        }

        throw new FormatException($"Unknown card '{text}'.");
    }
}

/// <summary>
/// The cards, and the sets that can be laid on the table: a run (3 or more of one suit in a row; an ace is low, A-2-3,
/// or high, Q-K-A, but a run does not wrap around, K-A-2) or a group (3 or 4 of one rank, each in a different suit). A
/// joker stands for any card.
/// </summary>
public static class RummyCards
{
    /// <summary>The fewest cards in a set.</summary>
    public const int MinSetSize = 3;

    /// <summary>The most cards in a run: A to K, or 2 to A.</summary>
    public const int MaxRunSize = 13;

    /// <summary>An ace's place at the end of a run, after a king.</summary>
    public const int HighAce = 14;

    private static readonly Suit[] Suits = [Suit.Clubs, Suit.Diamonds, Suit.Hearts, Suit.Spades];

    /// <summary>
    /// The cards of <paramref name="decks"/> 52-card decks and <paramref name="jokers"/> jokers, each identical card with
    /// its own copy number.
    /// </summary>
    public static RummyCard[] Deck(int decks, int jokers) =>
    [
        .. from copy in Enumerable.Range(1, decks)
           from suit in Suits
           from rank in Enumerable.Range(Card.Two, Card.Ace - Card.Two + 1)
           select new RummyCard(new Card(rank, suit), copy),
        .. Enumerable.Range(1, jokers).Select(copy => new RummyCard(Card.Joker, copy)),
    ];

    /// <summary>The cards in hand order: by rank from the ace, then suit, jokers last.</summary>
    public static IEnumerable<RummyCard> Sorted(IEnumerable<RummyCard> cards) =>
        cards.OrderBy(c => c.IsJoker).ThenBy(c => Place(c.Card, aceHigh: false)).ThenBy(c => c.Card.Suit).ThenBy(c => c.Copy);

    /// <summary>A card's place in a run: an ace 1 (or <see cref="HighAce"/> after a king), 2 to 10 their number, J 11, Q 12, K 13.</summary>
    public static int Place(Card card, bool aceHigh) => card.Rank == Card.Ace ? (aceHigh ? HighAce : 1) : card.Rank;

    /// <summary>What the card at <paramref name="place"/> in a set counts for (an ace 1, or after a king 14 or 11).</summary>
    public static int ValueAt(int place, RummyValues values) =>
        values == RummyValues.Tile ? place : place == HighAce ? 11 : Math.Min(place, 10);

    /// <summary>What cards left in a hand count for: their values (an ace 1), and 30 or 25 for each joker.</summary>
    public static int Penalty(IEnumerable<RummyCard> cards, RummyValues values) =>
        cards.Sum(c => c.IsJoker ? (values == RummyValues.Tile ? 30 : 25) : ValueAt(Place(c.Card, aceHigh: false), values));

    /// <summary>
    /// Whether <paramref name="cards"/> make a valid set; if so, <paramref name="arranged"/> holds them in order (a run
    /// from its lowest card, each joker in the place it fills; a group by suit, jokers last) and <paramref name="value"/>
    /// what the cards they stand for count for (an ace is high after a king only when <paramref name="aceHigh"/>). When
    /// the cards can be arranged more than one way (e.g. one card and two jokers), the one worth most is chosen.
    /// </summary>
    public static bool TryArrange(IReadOnlyList<RummyCard> cards, RummyValues values, bool aceHigh, out RummyCard[] arranged, out int value)
    {
        (arranged, value) = ([.. cards], 0);
        var found = false;
        foreach (var (ok, set, points) in new[] { TryGroup(cards, values), TryRun(cards, values, false), aceHigh ? TryRun(cards, values, true) : (false, [], 0) })
        {
            if (ok && (!found || points > value))
            {
                (found, arranged, value) = (true, set, points);
            }
        }

        return found;
    }

    /// <summary>
    /// Whether <paramref name="cards"/> can be arranged as a run (with a low or, if <paramref name="aceHigh"/>, high ace,
    /// and jokers).
    /// </summary>
    public static bool IsRun(IReadOnlyList<RummyCard> cards, bool aceHigh) =>
        TryRun(cards, RummyValues.Tile, false).Item1 || (aceHigh && TryRun(cards, RummyValues.Tile, true).Item1);

    private static (bool, RummyCard[], int) TryGroup(IReadOnlyList<RummyCard> cards, RummyValues values)
    {
        var ranked = cards.Where(c => !c.IsJoker).ToList();
        if (cards.Count is < MinSetSize or > 4 || ranked.Count == 0
            || ranked.Any(c => c.Card.Rank != ranked[0].Card.Rank) || ranked.DistinctBy(c => c.Card.Suit).Count() != ranked.Count)
        {
            return (false, [], 0);
        }

        return (true, [.. ranked.OrderBy(c => c.Card.Suit), .. cards.Where(c => c.IsJoker)],
            ValueAt(Place(ranked[0].Card, aceHigh: false), values) * cards.Count);
    }

    private static (bool, RummyCard[], int) TryRun(IReadOnlyList<RummyCard> cards, RummyValues values, bool aceHigh)
    {
        var ranked = cards.Where(c => !c.IsJoker).OrderBy(c => Place(c.Card, aceHigh)).ToList();
        var jokers = cards.Where(c => c.IsJoker).ToList();
        if (cards.Count is < MinSetSize or > MaxRunSize || ranked.Count == 0 || ranked.Any(c => c.Card.Suit != ranked[0].Card.Suit)
            || ranked.DistinctBy(c => c.Card.Rank).Count() != ranked.Count)
        {
            return (false, [], 0);
        }

        var (low, high) = (Place(ranked[0].Card, aceHigh), Place(ranked[^1].Card, aceHigh));
        var spare = jokers.Count - (high - low + 1 - ranked.Count);
        var after = Math.Min(Math.Max(spare, 0), HighAce - high);
        var start = low - (spare - after);
        if (spare < 0 || start < 1)
        {
            return (false, [], 0);
        }

        var next = 0;
        var places = Enumerable.Range(start, cards.Count).ToArray();
        return (true, [.. places.Select(p => ranked.FirstOrDefault(c => Place(c.Card, aceHigh) == p) ?? jokers[next++])],
            places.Sum(p => ValueAt(p, values)));
    }
}
