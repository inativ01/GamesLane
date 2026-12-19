namespace GamesLane.Server.Games.Rummy;

public partial class RummyGame
{
    /// <inheritdoc />
    public bool TryUndo(int player, out string? error)
    {
        if (!TryCheckTurn(player, out error))
        {
            return false;
        }

        if (_history is not [.., var last])
        {
            error = "Nothing to undo";
            return false;
        }

        _history.RemoveAt(_history.Count - 1);
        _table = last.Table;
        SetHand(player, last.Hand);
        return true;
    }

    /// <inheritdoc />
    public bool TryReset(int player, out string? error)
    {
        if (!TryCheckTurn(player, out error))
        {
            return false;
        }

        if (!CanUndo)
        {
            error = "Nothing to undo";
            return false;
        }

        RestoreTurn();
        return true;
    }

    /// <inheritdoc />
    public bool TryDraw(int player, bool fromDiscard, out string? error)
    {
        if (!TryCheckTurn(player, out error))
        {
            return false;
        }

        error = !Rules.HasDiscard && fromDiscard ? "There is no discard pile in Tile style"
            : Rules.HasDiscard && HasDrawn ? "You have already drawn this turn"
            : !Rules.HasDiscard && HasChanges ? "Undo your changes before drawing a card"
            : fromDiscard && _discards.Count == 0 ? "The discard pile is empty"
            : null;
        if (error is not null)
        {
            return false;
        }

        if (!Rules.HasDiscard)
        {
            RestoreTurn();
            var drawn = DrawCards(player, 1);
            EndTurn(new RummyAction(player, drawn.Length > 0 ? RummyActionKind.Drew : RummyActionKind.Passed, drawn.Length));
            return true;
        }

        if (!fromDiscard && !RefillDeck())
        {
            // Nothing is left to draw: the round ends, the lowest hand winning.
            Actions++;
            EndRound(null);
            return true;
        }

        var card = fromDiscard ? _discards[^1] : _deck[0];
        (fromDiscard ? _discards : _deck).Remove(card);
        SetHand(player, _hands[player].Append(card));
        _drawnCards.Add(player, card);
        (_drawn, _tookDiscard) = (card, fromDiscard);
        Actions++;
        _turnHand = [.. _hands[player]];
        _history.Clear();
        return true;
    }

    /// <inheritdoc />
    public bool TryDiscard(int player, RummyCard card, out string? error)
    {
        if (!TryCheckTurn(player, out error))
        {
            return false;
        }

        error = !Rules.HasDiscard ? "There is no discard pile in Tile style"
            : !HasDrawn ? "Draw a card first"
            : !_hands[player].Contains(card) ? "You do not have that card"
            : _tookDiscard && card == _drawn && _hands[player].Count > 1 ? "You cannot discard the card you took from the discard pile"
            : TableError(player);
        if (error is not null)
        {
            return false;
        }

        var played = Commit(player);
        _hands[player].Remove(card);
        _discards.Add(card);
        EndTurn(new RummyAction(player, RummyActionKind.Discarded, played, card));
        return true;
    }

    /// <inheritdoc />
    public bool TryEndTurn(int player, out string? error)
    {
        if (!TryCheckTurn(player, out error))
        {
            return false;
        }

        error = Rules.HasDiscard && !HasDrawn ? "Draw a card first"
            : Rules.HasDiscard && _hands[player].Count > 0 ? "Discard a card to end your turn"
            : !Rules.HasDiscard && Played.Count == 0 ? "Play at least one card from your hand, or draw a card"
            : TableError(player);
        if (error is not null)
        {
            return false;
        }

        EndTurn(new RummyAction(player, RummyActionKind.Played, Commit(player)));
        return true;
    }

    /// <inheritdoc />
    public void TimeOut()
    {
        if (Phase != RummyPhase.Playing)
        {
            return;
        }

        var player = Turn;
        if (Rules.HasDiscard && !HasDrawn)
        {
            if (!RefillDeck())
            {
                // Nothing is left to draw: the round ends, the lowest hand winning.
                Actions++;
                EndRound(null);
                return;
            }

            var card = _deck[0];
            _deck.RemoveAt(0);
            _discards.Add(card);
            EndTurn(new RummyAction(player, RummyActionKind.TimedOut, Discard: card));
            return;
        }

        var played = KeepLastValidPlay(player);
        if (!Rules.HasDiscard)
        {
            EndTurn(new RummyAction(player, RummyActionKind.TimedOut, played, Drawn: played > 0 ? 0 : TakeCard(player)));
            return;
        }

        var hand = _hands[player];
        var discard = hand.Count == 0 ? null : _drawn is { } drawn && hand.Contains(drawn) ? drawn : HighestCard(hand);
        if (discard is not null)
        {
            hand.Remove(discard);
            _discards.Add(discard);
            _drawnCards.Remove(player, discard);
        }

        EndTurn(new RummyAction(player, RummyActionKind.TimedOut, played, discard));
    }

    /// <inheritdoc />
    public bool TryNextRound(int round, out string? error)
    {
        error = round < RoundNumber ? null
            : round > RoundNumber ? "There is no such round"
            : Phase == RummyPhase.GameOver ? "The game is over"
            : Phase != RummyPhase.RoundOver ? "This round is not finished yet"
            : null;
        if (error is not null || round < RoundNumber)
        {
            return error is null;
        }

        Deal();
        return true;
    }

    /// <summary>
    /// Why the table cannot be left as the player changed it: a set that is invalid, the first play is worth too little,
    /// or it has no required run. Null when it can.
    /// </summary>
    private string? TableError(int player)
    {
        var played = Played.ToHashSet();
        return _table.Any(set => !RummyCards.TryArrange(set, Rules.Values, Rules.AceHigh, out _, out _))
            ? "Every set needs 3 or more cards: a run of one suit in a row, or a group of one rank in different suits"
        : Rules.HasDiscard && Rules.OneMeldPerTurn && NewSets() > 1 ? "You can lay down only one new set a turn"
        : !Rules.HasDiscard && Rules.FixedJokers && BrokenJokerSet() ? "A set with a joker keeps its cards: add to it, or swap the joker for the card it stands for"
        : !_opened[player] && played.Count > 0 && DraftValue < Rules.Opening ? $"Your first play must add up to at least {Rules.Opening} points"
        : !_opened[player] && played.Count > 0 && Rules.OpeningRequiresRun
            && !_table.Any(set => set.All(played.Contains) && RummyCards.IsRun(set, Rules.AceHigh)) ? "Your first play must include a run"
        : null;
    }

    /// <summary>How many sets on the table are made only of cards that were not on it when the turn started.</summary>
    private int NewSets()
    {
        var before = _turnTable.SelectMany(set => set).ToHashSet();
        return _table.Count(set => set.Count > 0 && !set.Any(before.Contains));
    }

    /// <summary>
    /// Whether a set that held a joker when the turn started was changed other than by adding cards: its tiles must stay
    /// together in one set, and a joker may leave it only replaced by as many cards from the player's hand.
    /// </summary>
    private bool BrokenJokerSet()
    {
        foreach (var start in _turnTable.Where(set => set.Any(c => c.IsJoker)))
        {
            var kept = start.Where(c => !c.IsJoker).ToList();
            var now = _table.FirstOrDefault(set => kept.All(set.Contains));
            if (now is null)
            {
                return true;
            }

            var left = start.Count(c => c.IsJoker && !now.Contains(c));
            var added = now.Where(c => !start.Contains(c)).ToList();
            if (left > 0 && (added.Count < left || added.Any(c => !_turnHand.Contains(c))))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// The player keeps the table as they changed it: the cards they played are marked, and they have opened. Returns how
    /// many cards they played.
    /// </summary>
    private int Commit(int player)
    {
        var played = Played;
        if (played.Count > 0)
        {
            _opened[player] = true;
            _lastPlayed = [.. played];
        }

        return played.Count;
    }

    /// <summary>
    /// The turn timed out: the table and the player's hand go back to the latest of their changes this turn (the table as
    /// it is first) that could end it (every set valid, their first play reaching the rules) with a card played from their
    /// hand, and that play is kept (see <see cref="Commit"/>). Without one, they go back as the turn started (in Classic,
    /// after drawing). Returns how many cards they played.
    /// </summary>
    private int KeepLastValidPlay(int player)
    {
        foreach (var draft in _history.Append(new RummyDraft(Copy(_table), [.. _hands[player]])).Reverse().ToList())
        {
            _table = Copy(draft.Table);
            SetHand(player, draft.Hand);
            if (Played.Count > 0 && TableError(player) is null)
            {
                _history.Clear();
                return Commit(player);
            }
        }

        RestoreTurn();
        return 0;
    }

    /// <summary>The player takes the deck's top card, if any, which is marked as drawn. Returns the cards taken.</summary>
    private int TakeCard(int player) => DrawCards(player, 1).Length;

    /// <summary>
    /// The card worth most in <paramref name="hand"/> (on a tie, the highest rank), not a joker unless the hand holds only
    /// jokers.
    /// </summary>
    private RummyCard HighestCard(IReadOnlyList<RummyCard> hand) =>
        hand.Where(c => !c.IsJoker).MaxBy(c => (RummyCards.Penalty([c], Rules.Values), RummyCards.Place(c.Card, aceHigh: false)))
        ?? hand[0];

    /// <summary>
    /// The turn ends with <paramref name="action"/>. The round ends once the player has no cards left, or in Tile style
    /// once every player in a row ended their turn without playing or drawing (the deck is empty).
    /// </summary>
    private void EndTurn(RummyAction action)
    {
        Actions++;
        LastAction = action;
        _passes = action.Kind == RummyActionKind.Played || action.Cards > 0 || action.Drawn > 0 ? 0 : _passes + 1;
        if (_hands[action.Player].Count == 0)
        {
            EndRound(action.Player);
        }
        else if (!Rules.HasDiscard && _deck.Count == 0 && _passes >= Players)
        {
            EndRound(null);
        }
        else
        {
            Turn = (Turn + 1) % Players;
            StartTurn();
        }
    }
}
