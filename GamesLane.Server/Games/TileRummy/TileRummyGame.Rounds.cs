namespace GamesLane.Server.Games.TileRummy;

public partial class TileRummyGame
{
    /// <summary>
    /// Shuffles the set and deals each player their tiles; the rest is the pool. The table is cleared, every player must
    /// make their first play again, and the round's starter plays (see the class).
    /// </summary>
    private void Deal()
    {
        RoundNumber++;
        var tiles = TileRummyTiles.Set();
        _shuffle(tiles);
        for (var p = 0; p < Players; p++)
        {
            SetHand(p, tiles.Skip(p * TileRummyRules.HandSize).Take(TileRummyRules.HandSize));
        }

        _pool.Clear();
        _pool.AddRange(tiles.Skip(Players * TileRummyRules.HandSize));
        _table = [];
        Array.Fill(_opened, false);
        _lastPlayed = [];
        _passes = 0;
        LastAction = null;
        Phase = TileRummyPhase.Playing;
        Actions++;
        _starter = RoundNumber == 1 ? 0 : (_starter + 1) % Players;
        Turn = _starter;
        StartTurn();
    }

    /// <summary>The player to play starts their turn from the table and their rack as they are.</summary>
    private void StartTurn()
    {
        TurnNumber++;
        _turnTable = Copy(_table);
        _turnHand = [.. _hands[Turn]];
        _history.Clear();
    }

    /// <summary>The table and the rack of the player to play go back as they were when the turn started.</summary>
    private void RestoreTurn()
    {
        _table = Copy(_turnTable);
        SetHand(Turn, _turnHand);
        _history.Clear();
    }

    /// <summary>The player draws up to <paramref name="count"/> tiles from the pool. Returns how many they drew.</summary>
    private int DrawTiles(int player, int count)
    {
        var drawn = _pool.Take(count).ToList();
        _pool.RemoveRange(0, drawn.Count);
        SetHand(player, _hands[player].Concat(drawn));
        return drawn.Count;
    }

    private void SetHand(int player, IEnumerable<RummyTile> tiles)
    {
        var sorted = TileRummyTiles.Sorted(tiles).ToList();
        _hands[player].Clear();
        _hands[player].AddRange(sorted);
    }

    /// <summary>Puts each valid set in order, and removes the empty sets.</summary>
    private void Tidy()
    {
        _table.RemoveAll(set => set.Count == 0);
        for (var i = 0; i < _table.Count; i++)
        {
            if (TileRummyTiles.TryArrange(_table[i], out var arranged, out _))
            {
                _table[i] = [.. arranged];
            }
        }
    }

    private static List<List<RummyTile>> Copy(IEnumerable<IEnumerable<RummyTile>> table) => [.. table.Select(set => set.ToList())];

    /// <summary>
    /// The round ends: <paramref name="winner"/> played their last tile, and gains what the others' tiles count for, which
    /// each of them loses. Or (null) nobody could: each player loses what their tiles count for above the lowest, and the
    /// player with the lowest, if only one, gains it all. Once a player reaches the target, the highest score wins.
    /// </summary>
    private void EndRound(int? winner)
    {
        var penalties = _hands.Select(TileRummyTiles.Penalty).ToArray();
        var points = new int[Players];
        var lowest = penalties.Min();
        var best = winner is { } w ? [w] : Enumerable.Range(0, Players).Where(p => penalties[p] == lowest).ToArray();
        for (var p = 0; p < Players; p++)
        {
            if (!best.Contains(p))
            {
                points[p] = -(winner is null ? penalties[p] - lowest : penalties[p]);
            }
        }

        if (best is [var only])
        {
            points[only] = -points.Sum();
        }

        for (var p = 0; p < Players; p++)
        {
            _scores[p] += points[p];
        }

        Actions++;
        LastResult = new TileRummyRoundResult(RoundNumber, winner, winner is null, [.. _hands.Select(h => h.ToArray())], penalties, points, [.. _scores]);
        if (_scores.Max() >= Rules.Target)
        {
            _winners.Clear();
            _winners.AddRange(Enumerable.Range(0, Players).Where(p => _scores[p] == _scores.Max()));
            Phase = TileRummyPhase.GameOver;
            return;
        }

        Phase = TileRummyPhase.RoundOver;
    }

    /// <summary>
    /// Checks that the game is waiting for <paramref name="player"/> to play.
    /// </summary>
    private bool TryCheckTurn(int player, out string? error)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(player);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(player, Players);
        error = Phase == TileRummyPhase.GameOver ? "The game is over."
            : Phase == TileRummyPhase.RoundOver ? "This round is over."
            : player != Turn ? "It is not your turn."
            : null;
        return error is null;
    }
}
