namespace GamesLane.Server.Games.TileRummy;

public partial class TileRummyGame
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
            error = "Nothing to undo.";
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
            error = "Nothing to undo.";
            return false;
        }

        RestoreTurn();
        return true;
    }

    /// <inheritdoc />
    public bool TryDraw(int player, out string? error)
    {
        if (!TryCheckTurn(player, out error))
        {
            return false;
        }

        if (HasChanges)
        {
            error = "Undo your changes before drawing a tile.";
            return false;
        }

        RestoreTurn();
        var drawn = DrawTiles(player, 1);
        EndTurn(new TileRummyAction(player, drawn > 0 ? TileRummyActionKind.Drew : TileRummyActionKind.Passed, drawn));
        return true;
    }

    /// <inheritdoc />
    public bool TryEndTurn(int player, out string? error)
    {
        if (!TryCheckTurn(player, out error))
        {
            return false;
        }

        var played = Played;
        error = played.Count == 0 ? "Play at least one tile from your rack, or draw a tile."
            : _table.Any(set => !TileRummyTiles.TryArrange(set, out _, out _))
                ? "Every set needs 3 or more tiles: a run of one color in a row, or a group of one number in different colors."
            : !_opened[player] && DraftValue < Rules.Opening ? $"Your first play must add up to at least {Rules.Opening} points."
            : null;
        if (error is not null)
        {
            return false;
        }

        _opened[player] = true;
        _lastPlayed = [.. played];
        EndTurn(new TileRummyAction(player, TileRummyActionKind.Played, played.Count));
        return true;
    }

    /// <inheritdoc />
    public void TimeOut()
    {
        if (Phase != TileRummyPhase.Playing)
        {
            return;
        }

        RestoreTurn();
        EndTurn(new TileRummyAction(Turn, TileRummyActionKind.TimedOut, DrawTiles(Turn, TileRummyRules.PenaltyTiles)));
    }

    /// <inheritdoc />
    public bool TrySkip(int player, out string? error)
    {
        if (!TryCheckTurn(player, out error))
        {
            return false;
        }

        RestoreTurn();
        EndTurn(new TileRummyAction(player, TileRummyActionKind.Skipped));
        return true;
    }

    /// <inheritdoc />
    public bool TryNextRound(int round, out string? error)
    {
        error = round < RoundNumber ? null
            : round > RoundNumber ? "There is no such round."
            : Phase == TileRummyPhase.GameOver ? "The game is over."
            : Phase != TileRummyPhase.RoundOver ? "This round is not finished yet."
            : null;
        if (error is not null || round < RoundNumber)
        {
            return error is null;
        }

        Deal();
        return true;
    }

    /// <summary>
    /// The turn ends with <paramref name="action"/>. The round ends once the player has no tiles left, or once every
    /// player in a row ended their turn without playing or drawing (the pool is empty).
    /// </summary>
    private void EndTurn(TileRummyAction action)
    {
        Actions++;
        LastAction = action;
        _passes = action.Kind == TileRummyActionKind.Played || action.Tiles > 0 ? 0 : _passes + 1;
        if (_hands[action.Player].Count == 0)
        {
            EndRound(action.Player);
        }
        else if (_pool.Count == 0 && _passes >= Players)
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
