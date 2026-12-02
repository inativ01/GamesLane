using GamesLane.Server.Games.PlayingCards;

namespace GamesLane.Server.Games.Spit;

public partial class SpitGame
{
    /// <inheritdoc />
    public bool TryCall(int player, DateTimeOffset now, out string? error)
    {
        error = Phase switch
        {
            SpitPhase.Countdown => "The cards are about to turn up.",
            SpitPhase.Choosing or SpitPhase.Over => "This deal is over.",
            _ when _called[player] => "Waiting for the other player.",
            SpitPhase.Playing when !IsStuck => "A card can still be played.",
            _ => null,
        };
        if (error is not null)
        {
            return false;
        }

        _called[player] = true;
        if (_called.All(c => c))
        {
            (Phase, FlipAt) = (SpitPhase.Countdown, now + SpitRules.Countdown);
            Countdowns++;
        }

        return true;
    }

    /// <inheritdoc />
    public bool Update(DateTimeOffset now)
    {
        if (Phase != SpitPhase.Countdown || now < FlipAt)
        {
            return false;
        }

        (Phase, FlipAt) = (SpitPhase.Playing, null);
        Array.Clear(_called);
        if (IsSpeed)
        {
            if (_side.Any(s => s.Count == 0))
            {
                RefillSides();
            }

            for (var i = 0; i < Players; i++)
            {
                MoveTop(_side[i], _centre[i]);
            }
        }
        else if (Enumerable.Range(0, Players).Where(p => _spit[p].Count > 0).ToArray() is { Length: > 0 } spitters)
        {
            foreach (var p in spitters)
            {
                MoveTop(_spit[p], _centre[p]);
            }
        }
        else
        {
            EndDeal(null);
        }

        return true;
    }

    /// <inheritdoc />
    public bool TryPlay(int player, Card card, int pile, out string? error)
    {
        var from = IsSpeed ? -1 : Enumerable.Range(0, SpitRules.StockPiles)
            .FirstOrDefault(i => _faceUp[player][i] > 0 && _stock[player][i][^1] == card, -1);
        error = Phase switch
        {
            SpitPhase.Ready => IsSpeed ? "Call Flip to start." : "Call Spit to start.",
            SpitPhase.Countdown => "Wait for the cards to turn up.",
            SpitPhase.Choosing or SpitPhase.Over => "This deal is over.",
            _ when pile is < 0 or >= Players || _centre[pile].Count == 0 => "Play on a centre pile.",
            _ when IsSpeed && !_hands[player].Contains(card) => "You do not have that card.",
            _ when !IsSpeed && from < 0 => "That card is not on top of your stock piles.",
            _ when !SpitCards.Fits(card, _centre[pile][^1]) => "Play a card one rank above or below the top card.",
            _ => null,
        };
        if (error is not null)
        {
            return false;
        }

        if (IsSpeed)
        {
            _hands[player].Remove(card);
            while (_hands[player].Count < SpitRules.HandSize && _draw[player].Count > 0)
            {
                MoveTop(_draw[player], _hands[player]);
            }
        }
        else
        {
            _stock[player][from].RemoveAt(_stock[player][from].Count - 1);
            _faceUp[player][from]--;
        }

        _centre[pile].Add(card);
        LastPlay = new SpitPlay(player, card, pile);
        Actions++;
        if (CardCount(player) == 0 && IsSpeed)
        {
            (Phase, Winner) = (SpitPhase.Over, player);
        }
        else if (!IsSpeed && StockCount(player) == 0)
        {
            EndDeal(player);
        }

        return true;
    }

    /// <inheritdoc />
    public bool TryMove(int player, int from, int to, out string? error)
    {
        var piles = _stock[player];
        var up = _faceUp[player];
        error = IsSpeed ? "Speed has no stock piles."
            : PhaseError() is { } phaseError ? phaseError
            : from is < 0 or >= SpitRules.StockPiles || to is < 0 or >= SpitRules.StockPiles || from == to || piles[from].Count == 0
                ? "Choose two of your stock piles."
            : up[from] == 0 ? "Turn the card face up first."
            : piles[to].Count > 0 && (up[to] == 0 || piles[to][^1].Rank != piles[from][^1].Rank)
                ? "Move a card to an empty place or onto a card of the same rank."
            : null;
        if (error is not null)
        {
            return false;
        }

        MoveTop(piles[from], piles[to]);
        up[from]--;
        up[to]++;
        Actions++;
        return true;
    }

    /// <inheritdoc />
    public bool TryTurnUp(int player, int pile, out string? error)
    {
        error = IsSpeed ? "Speed has no stock piles."
            : PhaseError() is { } phaseError ? phaseError
            : pile is < 0 or >= SpitRules.StockPiles || _stock[player][pile].Count == 0 ? "Choose one of your stock piles."
            : _faceUp[player][pile] > 0 ? "That card is already face up."
            : null;
        if (error is not null)
        {
            return false;
        }

        _faceUp[player][pile] = 1;
        Actions++;
        return true;
    }

    /// <summary>
    /// Why the stock cards cannot be touched now (outside <see cref="SpitPhase.Playing"/>), or null.
    /// </summary>
    private string? PhaseError() => Phase switch
    {
        SpitPhase.Ready => "Call Spit to start.",
        SpitPhase.Countdown => "Wait for the cards to turn up.",
        SpitPhase.Choosing or SpitPhase.Over => "This deal is over.",
        _ => null,
    };

    /// <inheritdoc />
    public bool TryTakePile(int player, int pile, out string? error)
    {
        error = Phase != SpitPhase.Choosing ? "There is no pile to choose."
            : player != Chooser ? "The other player chooses a pile."
            : pile is < 0 or >= Players ? "Choose one of the centre piles."
            : null;
        if (error is not null)
        {
            return false;
        }

        var taken = new int[Players];
        (taken[player], taken[1 - player]) = (pile, 1 - pile);
        Collect(taken);
        return true;
    }
}
