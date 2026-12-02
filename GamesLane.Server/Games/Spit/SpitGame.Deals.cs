using GamesLane.Server.Games.PlayingCards;

namespace GamesLane.Server.Games.Spit;

public partial class SpitGame
{
    /// <summary>
    /// Spit: ends the deal, once <paramref name="firstOut"/> played all their stock cards, or (null) when the play was
    /// blocked with no spit cards left. With one centre pile, the other player (when blocked, the one with more stock
    /// cards, or else the one who spat on it) takes it. With two, the first out (when blocked, the one with fewer stock
    /// cards) chooses one; when blocked with as many stock cards each, each takes the pile they spat on.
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
    /// Spit: each player gathers their stock and spit cards with the centre pile they took (<paramref name="taken"/>, -1
    /// for none). A player left with no cards wins; otherwise each shuffles their cards and lays out the next deal.
    /// </summary>
    private void Collect(int[] taken)
    {
        var held = Enumerable.Range(0, Players)
            .Select(p => _stock[p].SelectMany(pile => pile).Concat(_spit[p]).Concat(taken[p] >= 0 ? _centre[taken[p]] : []).ToArray())
            .ToArray();
        LastDeal = new SpitDealResult(Deal, _firstOut, _firstOut is null, taken, [.. held.Select(h => h.Length)]);
        (Chooser, _firstOut, LastPlay) = (null, null, null);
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
    /// Changes how many cards of a stock pile are face up by <paramref name="change"/>, and turns up a face-down card left on top.
    /// </summary>
    private void TurnUp(int player, int pile, int change)
    {
        _faceUp[player][pile] += change;
        if (_faceUp[player][pile] == 0 && _stock[player][pile].Count > 0)
        {
            _faceUp[player][pile] = 1;
        }
    }

    /// <summary>
    /// Speed: shuffles the centre piles' cards but their top ones, with what is left of the side piles, into two new side piles.
    /// </summary>
    private void RefillSides()
    {
        var cards = _centre.SelectMany(c => c.Take(Math.Max(0, c.Count - 1))).Concat(_side.SelectMany(s => s)).ToArray();
        foreach (var centre in _centre.Where(c => c.Count > 1))
        {
            centre.RemoveRange(0, centre.Count - 1);
        }

        _shuffle(cards);
        Shuffles++;
        var half = (cards.Length + 1) / 2;
        _side[0].Clear();
        _side[0].AddRange(cards[..half]);
        _side[1].Clear();
        _side[1].AddRange(cards[half..]);
    }

    /// <summary>
    /// Spit: whether moving stock cards can turn up a face-down card: a pile with face-down cards and an empty place, or
    /// a card of the same rank as its top; or a pile of face-up cards only that can go onto one of the same rank.
    /// </summary>
    private bool HasRevealingMove(int player)
    {
        var piles = _stock[player];
        var all = Enumerable.Range(0, SpitRules.StockPiles).ToArray();
        bool HasDown(int i) => piles[i].Count > _faceUp[player][i];
        bool SameTop(int i, int j) => i != j && piles[i].Count > 0 && piles[j].Count > 0 && piles[i][^1].Rank == piles[j][^1].Rank;
        return all.Any(HasDown) && (all.Any(i => piles[i].Count == 0)
            || all.Any(a => HasDown(a) && all.Any(b => SameTop(a, b)))
            || all.Any(q => piles[q].Count > 0 && !HasDown(q) && all.Any(r => SameTop(q, r))));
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
