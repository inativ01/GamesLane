namespace GamesLane.Server.Games.Rummy;

public partial class RummyGame
{
    /// <summary>
    /// Shuffles the cards and deals each player theirs; in Classic, the next card starts the discard pile; the rest is the
    /// deck. The table is cleared, every player must make their first play again, and the round's starter plays (see the
    /// class).
    /// </summary>
    private void Deal()
    {
        RoundNumber++;
        var cards = RummyCards.Deck(Rules.Decks, Rules.Jokers);
        _shuffle(cards);
        var size = Rules.HandSizeFor(Players);
        for (var p = 0; p < Players; p++)
        {
            SetHand(p, cards.Skip(p * size).Take(size));
        }

        var rest = cards.Skip(Players * size).ToList();
        _discards.Clear();
        if (Rules.HasDiscard && rest.Count > 0)
        {
            _discards.Add(rest[0]);
            rest.RemoveAt(0);
        }

        _deck.Clear();
        _deck.AddRange(rest);
        _table = [];
        Array.Fill(_opened, false);
        _lastPlayed = [];
        _drawnCards.Clear();
        _passes = 0;
        LastAction = null;
        Phase = RummyPhase.Playing;
        Actions++;
        _starter = RoundNumber == 1 ? 0 : (_starter + 1) % Players;
        Turn = _starter;
        StartTurn();
    }

    /// <summary>The player to play starts their turn from the table and their hand as they are.</summary>
    private void StartTurn()
    {
        TurnNumber++;
        (_drawn, _tookDiscard) = (null, false);
        _turnTable = Copy(_table);
        _turnHand = [.. _hands[Turn]];
        _history.Clear();
    }

    /// <summary>
    /// The table and the hand of the player to play go back as they were when the turn started (in Classic, with the card
    /// they drew).
    /// </summary>
    private void RestoreTurn()
    {
        _table = Copy(_turnTable);
        SetHand(Turn, _turnHand);
        _history.Clear();
    }

    /// <summary>
    /// Classic: when the deck is empty, the discard pile but its top card becomes a new deck, in the same order (the oldest
    /// card first) or shuffled. Returns whether the deck has a card to draw.
    /// </summary>
    private bool RefillDeck()
    {
        if (_deck.Count == 0 && _discards.Count > 1)
        {
            var cards = _discards.Take(_discards.Count - 1).ToArray();
            _discards.RemoveRange(0, cards.Length);
            if (Rules.ShuffleDiscards)
            {
                _shuffle(cards);
            }

            _deck.AddRange(cards);
        }

        return _deck.Count > 0;
    }

    /// <summary>The cards the player draws, up to <paramref name="count"/> from the deck.</summary>
    private RummyCard[] DrawCards(int player, int count)
    {
        var drawn = _deck.Take(count).ToArray();
        _deck.RemoveRange(0, drawn.Length);
        SetHand(player, _hands[player].Concat(drawn));
        foreach (var card in drawn)
        {
            _drawnCards.Add(player, card);
        }

        return drawn;
    }

    private void SetHand(int player, IEnumerable<RummyCard> cards)
    {
        var sorted = RummyCards.Sorted(cards).ToList();
        _hands[player].Clear();
        _hands[player].AddRange(sorted);
    }

    /// <summary>Puts each valid set in order, and removes the empty sets.</summary>
    private void Tidy()
    {
        _table.RemoveAll(set => set.Count == 0);
        for (var i = 0; i < _table.Count; i++)
        {
            if (RummyCards.TryArrange(_table[i], Rules.Values, Rules.AceHigh, out var arranged, out _))
            {
                _table[i] = [.. arranged];
            }
        }
    }

    private static List<List<RummyCard>> Copy(IEnumerable<IEnumerable<RummyCard>> table) => [.. table.Select(set => set.ToList())];

    /// <summary>
    /// The round ends: <paramref name="winner"/> played their last card, and gains what the others' cards count for, which
    /// in Tile style each of them loses. Or (null) nobody could: in Tile style each player loses what their cards count for
    /// above the lowest; the player with the lowest, if only one, gains what the others count for above it. The game ends
    /// after a single round when it has no target, or once a player reaches the target; the highest score wins.
    /// </summary>
    private void EndRound(int? winner)
    {
        var penalties = _hands.Select(h => RummyCards.Penalty(h, Rules.Values)).ToArray();
        var points = new int[Players];
        var lowest = winner is null ? penalties.Min() : 0;
        var best = winner is { } w ? [w] : Enumerable.Range(0, Players).Where(p => penalties[p] == lowest).ToArray();
        var lost = Enumerable.Range(0, Players).Where(p => !best.Contains(p)).Sum(p => penalties[p] - lowest);
        for (var p = 0; p < Players; p++)
        {
            points[p] = best.Contains(p) ? (best.Length == 1 ? lost : 0)
                : Rules.HasDiscard ? 0
                : lowest - penalties[p];
        }

        for (var p = 0; p < Players; p++)
        {
            _scores[p] += points[p];
        }

        Actions++;
        LastResult = new RummyRoundResult(RoundNumber, winner, winner is null, [.. _hands.Select(h => h.ToArray())], penalties, points, [.. _scores]);
        if (Rules.Target is not { } target || _scores.Max() >= target)
        {
            _winners.Clear();
            _winners.AddRange(Enumerable.Range(0, Players).Where(p => _scores[p] == _scores.Max()));
            Phase = RummyPhase.GameOver;
            return;
        }

        Phase = RummyPhase.RoundOver;
    }

    /// <summary>
    /// Checks that the game is waiting for <paramref name="player"/> to play.
    /// </summary>
    private bool TryCheckTurn(int player, out string? error)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(player);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(player, Players);
        error = Phase == RummyPhase.GameOver ? "The game is over"
            : Phase == RummyPhase.RoundOver ? "This round is over"
            : player != Turn ? "It is not your turn"
            : null;
        if (error is null)
        {
            _drawnCards.Acting(player);
        }

        return error is null;
    }
}
