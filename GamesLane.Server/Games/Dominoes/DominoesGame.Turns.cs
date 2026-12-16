namespace GamesLane.Server.Games.Dominoes;

public partial class DominoesGame
{
    /// <inheritdoc />
    public bool TryDraw(int player, out string? error)
    {
        if (!TryCheckTurn(player, out error))
        {
            return false;
        }

        _drawnTiles.Acting(player);

        error = !Rules.Draws ? "In Block, a player who cannot play passes"
            : Moves(player).Count > 0 ? "You can play a tile"
            : _boneyard.Count == 0 ? "The boneyard is empty"
            : null;
        if (error is not null)
        {
            return false;
        }

        var tile = _boneyard[0];
        _boneyard.RemoveAt(0);
        AddToHand(player, tile);
        _drawnTiles.Add(player, tile);
        HasDrawn = true;
        Actions++;
        LastAction = new DominoesAction(player, DominoesActionKind.Drew);
        CheckBlocked();
        return true;
    }

    /// <inheritdoc />
    public bool TryPass(int player, out string? error)
    {
        if (!TryCheckTurn(player, out error))
        {
            return false;
        }

        _drawnTiles.Acting(player);

        error = Moves(player).Count > 0 ? "You can play a tile"
            : CanDraw(player) ? "Draw a tile first"
            : null;
        if (error is not null)
        {
            return false;
        }

        EndTurnWithout(player, DominoesActionKind.Passed);
        return true;
    }

    /// <inheritdoc />
    public bool TrySkip(int player, out string? error)
    {
        if (!TryCheckTurn(player, out error))
        {
            return false;
        }

        EndTurnWithout(player, DominoesActionKind.Skipped);
        return true;
    }

    /// <inheritdoc />
    public bool TryNextRound(int round, out string? error)
    {
        error = round < RoundNumber ? null
            : round > RoundNumber ? "There is no such round"
            : Phase == DominoesPhase.GameOver ? "The game is over"
            : Phase != DominoesPhase.RoundOver ? "This round is not finished yet"
            : null;
        if (error is not null || round < RoundNumber)
        {
            return error is null;
        }

        Deal();
        return true;
    }

    /// <summary>
    /// The plays <paramref name="player"/> could make at each available end.
    /// </summary>
    private List<DominoesMove> MovesOf(int player)
    {
        var hand = _hands[player];
        if (_line.Count == 0)
        {
            return [.. hand.Select(t => new DominoesMove(t, 0))];
        }

        List<(int Target, int End)> ends = [];
        var lone = _line.Count == 1 && _line[0].IsDouble;
        if (_spinner is null || _line.Count != 1)
        {
            ends.Add((0, _line[0].Left));
        }

        if (_spinner is not null || !lone)
        {
            ends.Add((1, _line[^1].Right));
        }
        if (_spinner is { } spinner && _line.Count > 2
            && !(_line[0].IsDouble && _line[0].Left == spinner)
            && !(_line[^1].IsDouble && _line[^1].Left == spinner))
        {
            ends.Add((2, _north.Count > 0 ? _north[^1].Right : spinner));
            if (_north.Count > 0)
            {
                ends.Add((3, _south.Count > 0 ? _south[^1].Right : spinner));
            }
        }

        return [.. ends.SelectMany(end => hand.Where(t => t.Has(end.End)).Select(t => new DominoesMove(t, end.Target)))];
    }

    /// <summary>Lays <paramref name="tile"/> at <paramref name="target"/> (see <see cref="TryPlay"/>), and returns it as laid.</summary>
    private LaidTile Lay(Tile tile, int target)
    {
        if (_line.Count == 0)
        {
            _line.Add(new LaidTile(tile.Low, tile.High));
        }
        else if (target == 0)
        {
            _line.Insert(0, new LaidTile(tile.Other(_line[0].Left), _line[0].Left));
        }
        else if (target == 1)
        {
            _line.Add(new LaidTile(_line[^1].Right, tile.Other(_line[^1].Right)));
        }
        else
        {
            var arm = target == 2 ? _north : _south;
            var end = arm.Count > 0 ? arm[^1].Right : _spinner!.Value;
            var laid = new LaidTile(end, tile.Other(end));
            arm.Add(laid);
            return laid;
        }

        var result = target == 0 ? _line[0] : _line[^1];
        if (Rules.HasSpinner && _spinner is null && result.IsDouble)
        {
            _spinner = result.Left;
        }

        return result;
    }

    /// <summary>The sum of the open ends, counting both halves of an exposed double.</summary>
    public int OpenEndSum
    {
        get
        {
            if (_line.Count == 0) return 0;
            var sum = _line.Count == 1 ? _line[0].Left + _line[0].Right
                : (_line[0].IsDouble ? 2 : 1) * _line[0].Left + (_line[^1].IsDouble ? 2 : 1) * _line[^1].Right;
            foreach (var arm in new[] { _north, _south })
            {
                if (arm.Count > 0)
                {
                    var end = arm[^1];
                    sum += (end.IsDouble ? 2 : 1) * end.Right;
                }
            }
            return sum;
        }
    }

    /// <summary>All Fives scores the open-end sum when it is a multiple of five.</summary>
    private int FivesPoints() => OpenEndSum % 5 == 0 ? OpenEndSum : 0;
}
