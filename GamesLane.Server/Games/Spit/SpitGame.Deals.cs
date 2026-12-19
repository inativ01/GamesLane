using GamesLane.Server.Games.PlayingCards;

namespace GamesLane.Server.Games.Spit;

public partial class SpitGame
{
    /// <summary>
    /// Ends the deal, once <paramref name="firstOut"/> played all their stock cards, or (null) when the play was
    /// blocked with no spit cards left. With one centre pile, the other player (when blocked, the one with more stock
    /// cards, or else the one who spat on it) takes it. With two, in a slap both players tap a pile (see
    /// <see cref="TryTakePile"/>); otherwise the first out (when blocked, the one with fewer stock cards) chooses one, and
    /// when blocked with as many stock cards each, each takes the pile they spat on.
    /// </summary>
    private void EndDeal(int? firstOut)
    {
        (_firstOut, FlipAt) = (firstOut, null);
        Array.Clear(_called);
        var (stock0, stock1) = (StockCount(0), StockCount(1));
        if (OnePile is { } one)
        {
            var taker = firstOut is { } f ? 1 - f : stock0 == stock1 ? one : stock0 > stock1 ? 0 : 1;
            var taken = new[] { -1, -1 };
            taken[taker] = one;
            Collect(taken);
        }
        else if (_settings.Slap)
        {
            Phase = SpitPhase.Choosing;
        }
        else if (firstOut is null && stock0 == stock1)
        {
            Collect([0, 1]);
        }
        else
        {
            (Phase, Chooser) = (SpitPhase.Choosing, firstOut ?? (stock0 < stock1 ? 0 : 1));
        }
    }

    /// <summary>
    /// Each player gathers their stock and spit cards with the centre pile they took (<paramref name="taken"/>, -1
    /// for none). A player left with no cards wins; otherwise each shuffles their cards and lays out the next deal.
    /// </summary>
    private void Collect(int[] taken)
    {
        var held = Enumerable.Range(0, Players)
            .Select(p => _stock[p].SelectMany(pile => pile).Concat(_spit[p]).Concat(taken[p] >= 0 ? _centre[taken[p]] : []).ToArray())
            .ToArray();
        LastDeal = new SpitDealResult(Deal, _firstOut, _firstOut is null, taken, [.. held.Select(h => h.Length)]);
        (Chooser, _firstOut, LastPlay, ClaimEndsAt) = (null, null, null, null);
        Array.Fill(_claims, -1);
        foreach (var centre in _centre)
        {
            centre.Clear();
        }

        if (Array.FindIndex(held, h => h.Length == 0) is var winner and >= 0)
        {
            (Phase, Winner) = (SpitPhase.Over, winner);
            foreach (var p in Enumerable.Range(0, Players))
            {
                LayOut(p, []);
                _spit[p].AddRange(held[p]);
            }

            return;
        }

        Deal++;
        for (var p = 0; p < Players; p++)
        {
            _shuffle(held[p]);
            LayOut(p, held[p]);
        }

        Shuffles++;
        SetOnePile();
        Phase = SpitPhase.Ready;
    }

    /// <summary>
    /// Lays out <paramref name="cards"/> as <paramref name="player"/>'s stock piles, in rows, and spit cards (see the class).
    /// </summary>
    private void LayOut(int player, IReadOnlyList<Card> cards)
    {
        var piles = _stock[player];
        foreach (var pile in piles)
        {
            pile.Clear();
        }

        var next = 0;
        for (var row = 0; row < SpitRules.StockPiles && next < cards.Count; row++)
        {
            for (var pile = row; pile < SpitRules.StockPiles && next < cards.Count; pile++)
            {
                piles[pile].Add(cards[next++]);
            }
        }

        for (var pile = 0; pile < SpitRules.StockPiles; pile++)
        {
            _faceUp[player][pile] = piles[pile].Count > 0 ? 1 : 0;
        }

        _spit[player].Clear();
        _spit[player].AddRange(cards.Skip(next));
    }

    private void SetOnePile()
    {
        var spitters = Enumerable.Range(0, Players).Where(p => _spit[p].Count > 0).ToArray();
        OnePile = spitters is [var only] ? only : null;
    }

    private int StockCount(int player) => _stock[player].Sum(pile => pile.Count);

    /// <summary>
    /// Whether <paramref name="player"/> can turn up a face-down card, or uncover one with a move: a face-down
    /// card on top of a pile; the only face-up card of a pile with face-down cards under it, which can go to an empty
    /// place or onto a face-up card of the same rank; or, while a pile has face-down cards, a pile of one card that can go
    /// onto a face-up card of the same rank, making an empty place.
    /// </summary>
    private bool HasRevealingMove(int player)
    {
        var piles = _stock[player];
        var up = _faceUp[player];
        var all = Enumerable.Range(0, SpitRules.StockPiles).ToArray();
        bool HasDown(int i) => piles[i].Count > up[i];
        bool SameRank(int from, int to) => _settings.SameRankMoves && to != from && up[to] > 0 && piles[to][^1].Rank == piles[from][^1].Rank;
        return all.Any(i => piles[i].Count > 0 && up[i] == 0)
            || all.Any(q => up[q] == 1 && HasDown(q) && all.Any(t => t != q && (piles[t].Count == 0 || SameRank(q, t))))
            || (all.Any(HasDown) && all.Any(q => piles[q].Count == 1 && up[q] == 1 && all.Any(t => SameRank(q, t))));
    }

    private static void MoveTop(List<Card> from, List<Card> to)
    {
        if (from.Count > 0)
        {
            to.Add(from[^1]);
            from.RemoveAt(from.Count - 1);
        }
    }
}
