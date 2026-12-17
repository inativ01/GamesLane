using GamesLane.Server.Games.PlayingCards;

namespace GamesLane.Server.Games.Canasta;

public partial class CanastaGame
{
    /// <summary>
    /// Whether <paramref name="player"/>, who has drawn, can still go out this turn: legal melds of every card in their
    /// hand but at most one, which they discard (always one in Modern American), with the canastas the team needs. A
    /// Modern American team that has not opened is never counted, so the answer is no when it is not certain.
    /// </summary>
    public bool CanGoOutThisTurn(int player)
    {
        var hand = _hands[player];
        if (IsModern)
        {
            return _opened[TeamOf(player)] && !hand.Any(IsThree)
                && Enumerable.Range(0, hand.Count).Any(discard => CanMeldAllModern(player, Without(hand, discard)));
        }

        return !hand.Any(card => card.IsRedThree)
            && (CanMeldAllClassic(player, hand, final: true)
                || Enumerable.Range(0, hand.Count).Any(discard => CanMeldAllClassic(player, Without(hand, discard), final: false)));
    }

    private static List<CanastaCard> Without(IReadOnlyList<CanastaCard> hand, int index) =>
        [.. hand.Where((_, i) => i != index)];

    // Whether the cards can all be melded in one meld action. When that empties the hand (final), the minimum is waived
    // and black threes may be melded; otherwise one card is left to discard.
    private bool CanMeldAllClassic(int player, IReadOnlyList<CanastaCard> cards, bool final)
    {
        var team = TeamOf(player);
        var blackThrees = cards.Count(card => card.IsBlackThree);
        if (blackThrees > 0 && (!final || blackThrees is < 3 or > 4))
        {
            return false;
        }

        if (!final && !_opened[team] && cards.Sum(CardValue) < InitialMeldRequirement(_scores[team]))
        {
            return false;
        }

        var wilds = cards.Count(IsWild);
        var naturals = cards.Where(card => !IsWild(card) && !card.IsBlackThree).GroupBy(card => card.Card.Rank)
            .ToDictionary(group => group.Key, group => group.Count());
        var melds = new List<(int Count, int Room)>();
        foreach (var meld in _melds[team].Where(meld => meld.Rank != 3))
        {
            var added = naturals.Remove(meld.Rank, out var count) ? count : 0;
            melds.Add((meld.Cards.Count + added, 3 - meld.Cards.Count(IsWild)));
        }

        foreach (var (rank, count) in naturals)
        {
            if (rank is < 4 or > Card.Ace || count < 2 || count == 2 && wilds == 0)
            {
                return false;
            }

            if (count == 2)
            {
                wilds--;
                melds.Add((3, 2));
            }
            else
            {
                melds.Add((count, 3));
            }
        }

        return CanPlaceWilds(melds, wilds, CanastasNeeded);
    }

    // Whether the cards can all be melded by a team that has opened: naturals join the team's melds of their rank or
    // make new melds of three or more, and wild cards join the wild-card meld (which is finished first, or made last) or
    // melds of five natural cards or more.
    private bool CanMeldAllModern(int player, IReadOnlyList<CanastaCard> cards)
    {
        var team = TeamOf(player);
        var wilds = cards.Count(IsWild);
        var naturals = cards.Where(card => !IsWild(card)).GroupBy(card => card.Card.Rank)
            .ToDictionary(group => group.Key, group => group.Count());
        var melds = new List<(int Count, int Room)>();
        int? wildMeld = null;
        foreach (var meld in _melds[team])
        {
            if (meld.Rank == WildRank)
            {
                wildMeld = meld.Cards.Count;
                continue;
            }

            var added = naturals.Remove(meld.Rank, out var count) ? count : 0;
            var total = meld.Cards.Count + added;
            if (total > MeldLimit || added > 0 && IsDeadRank(meld.Rank))
            {
                return false;
            }

            var meldWilds = meld.Cards.Count(IsWild);
            var takesWilds = meld.Rank != 7 && !(meld.Rank == Card.Ace && meldWilds == 0) && total - meldWilds >= 5;
            melds.Add((total, takesWilds ? Math.Min(2 - meldWilds, MeldLimit - total) : 0));
        }

        foreach (var (rank, count) in naturals)
        {
            if (rank is < 4 or > Card.Ace || count is < 3 or > MeldLimit || IsDeadRank(rank))
            {
                return false;
            }

            var takesWilds = rank is not (7 or Card.Ace) && count >= 5;
            melds.Add((count, takesWilds ? Math.Min(2, MeldLimit - count) : 0));
        }

        if (wildMeld is { } size)
        {
            var toFinish = MeldLimit - size;
            return wilds <= toFinish
                ? CanPlaceWilds(melds, 0, CanastasNeeded - (wilds == toFinish ? 1 : 0))
                : CanPlaceWilds(melds, wilds - toFinish, CanastasNeeded - 1);
        }

        return CanPlaceWilds(melds, wilds, CanastasNeeded)
            || Enumerable.Range(3, Math.Max(0, Math.Min(wilds, MeldLimit) - 2))
                .Any(inMeld => CanPlaceWilds(melds, wilds - inMeld, CanastasNeeded - (inMeld == MeldLimit ? 1 : 0)));
    }

    // Whether every wild card fits the melds' room, with at least `needed` melds of seven cards or more once placed.
    private static bool CanPlaceWilds(List<(int Count, int Room)> melds, int wilds, int needed)
    {
        if (wilds > melds.Sum(meld => meld.Room))
        {
            return false;
        }

        var canastas = melds.Count(meld => meld.Count >= 7);
        foreach (var missing in melds.Where(meld => meld.Count < 7 && 7 - meld.Count <= meld.Room)
                     .Select(meld => 7 - meld.Count).Order())
        {
            if (canastas >= needed || missing > wilds)
            {
                break;
            }

            wilds -= missing;
            canastas++;
        }

        return canastas >= needed;
    }
}
