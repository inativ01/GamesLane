using GamesLane.Server.Games.PlayingCards;

namespace GamesLane.Server.Games.Canasta;

/// <summary>
/// A playing card and its copy in Canasta's two decks.
/// </summary>
public record CanastaCard(Card Card, int Copy)
{
    public bool IsJoker => Card.IsJoker;

    public bool IsRedThree => Card.Rank == 3 && Card.Suit is Suit.Diamonds or Suit.Hearts;

    public bool IsBlackThree => Card.Rank == 3 && Card.Suit is Suit.Clubs or Suit.Spades;

    public override string ToString() => $"{Card}#{Copy}";

    public static CanastaCard Parse(string text)
    {
        var at = text.LastIndexOf('#');
        if (at > 0 && int.TryParse(text[(at + 1)..], out var copy) && copy > 0)
        {
            try
            {
                var card = Card.Parse(text[..at]);
                var maxCopy = card.IsJoker ? 4 : 2;
                if (card.Suit != Suit.None && copy <= maxCopy)
                {
                    return new CanastaCard(card, copy);
                }
            }
            catch (Exception e) when (e is FormatException or OverflowException or ArgumentOutOfRangeException)
            {
            }
        }

        throw new FormatException($"Unknown card '{text}'.");
    }

    public static IReadOnlyList<CanastaCard> Deck() =>
    [
        .. from copy in Enumerable.Range(1, 2)
           from suit in new[] { Suit.Clubs, Suit.Diamonds, Suit.Hearts, Suit.Spades }
           from rank in Enumerable.Range(Card.Two, Card.Ace - Card.Two + 1)
           select new CanastaCard(new Card(rank, suit), copy),
        .. Enumerable.Range(1, 4).Select(copy => new CanastaCard(Card.Joker, copy)),
    ];
}
