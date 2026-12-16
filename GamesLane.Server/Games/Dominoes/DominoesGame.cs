namespace GamesLane.Server.Games.Dominoes;

/// <summary>
/// Dominoes rules for one game (see <see cref="IDominoesGame"/>). <c>shuffle</c> shuffles the tiles before each deal,
/// which gives player 0 the first tiles, player 1 the next, and so on, and leaves the rest as the boneyard, drawn from the
/// start (for tests). In round 1, the holder of the highest double starts (player 0 if nobody holds one); later, the
/// player who played their last tile, or after a blocked round the player after the last starter.
/// </summary>
public partial class DominoesGame : IDominoesGame
{
    private Action<Tile[]> _shuffle;
    private readonly List<Tile>[] _hands;
    private readonly List<Tile> _boneyard = [];
    private readonly DrawnCards<Tile> _drawnTiles = new();
    private readonly List<LaidTile> _line = [];
    private readonly List<LaidTile> _north = [];
    private readonly List<LaidTile> _south = [];
    private int? _spinner;
    private readonly int[] _scores;
    private readonly List<int> _winners = [];
    private int _starter;

    /// <summary>
    /// Deals the first round for <paramref name="players"/> players (2 to the style's most).
    /// </summary>
    public DominoesGame(int players, DominoesRules? rules = null, Action<Tile[]>? shuffle = null)
    {
        Rules = rules ?? new DominoesRules();
        ArgumentOutOfRangeException.ThrowIfLessThan(players, DominoesRules.MinPlayers);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(players, Rules.MaxPlayers);
        _shuffle = shuffle ?? Random.Shared.Shuffle;
        _hands = [.. Enumerable.Range(0, players).Select(_ => new List<Tile>())];
        HasTeams = Rules.Teams && players == 4;
        _scores = new int[HasTeams ? 2 : players];
        Deal();
    }

    /// <summary>
    /// Gives a game loaded from a save its shuffle again (see the constructor).
    /// </summary>
    internal void Reattach(Action<Tile[]>? shuffle) => _shuffle = shuffle ?? Random.Shared.Shuffle;

    /// <inheritdoc />
    public DominoesRules Rules { get; }

    /// <inheritdoc />
    public int Players => _hands.Length;

    /// <inheritdoc />
    public bool HasTeams { get; }

    /// <inheritdoc />
    public int Sides => _scores.Length;

    /// <inheritdoc />
    public int SideOf(int player) => HasTeams ? player % 2 : player;

    /// <inheritdoc />
    public int RoundNumber { get; private set; }

    /// <inheritdoc />
    public DominoesPhase Phase { get; private set; }

    /// <inheritdoc />
    public int Turn { get; private set; }

    /// <inheritdoc />
    public bool HasDrawn { get; private set; }

    /// <inheritdoc />
    public IReadOnlyList<LaidTile> Line => _line;

    /// <summary>The spinner's value, or null until the first double is played.</summary>
    public int? Spinner => _spinner;

    /// <summary>The spinner's north arm, in order away from the spinner.</summary>
    public IReadOnlyList<LaidTile> North => _north;

    /// <summary>The spinner's south arm, in order away from the spinner.</summary>
    public IReadOnlyList<LaidTile> South => _south;

    /// <inheritdoc />
    public int BoneyardCount => _boneyard.Count;

    /// <inheritdoc />
    public IReadOnlyList<Tile> Hand(int player) => _hands[player];

    /// <inheritdoc />
    public IReadOnlyList<Tile> DrawnTiles(int player) => _drawnTiles.In(player, _hands[player]);

    /// <inheritdoc />
    public IReadOnlyList<int> Scores => _scores;

    /// <inheritdoc />
    public DominoesAction? LastAction { get; private set; }

    /// <inheritdoc />
    public int Actions { get; private set; }

    /// <inheritdoc />
    public DominoesRoundResult? LastResult { get; private set; }

    /// <inheritdoc />
    public bool IsOver => Phase == DominoesPhase.GameOver;

    /// <inheritdoc />
    public IReadOnlyList<int> Winners => _winners;

    /// <inheritdoc />
    public IReadOnlyList<DominoesMove> Moves(int player) =>
        Phase == DominoesPhase.Playing && Turn == player ? MovesOf(player) : [];

    /// <inheritdoc />
    public bool CanDraw(int player) =>
        Moves(player).Count == 0 && Phase == DominoesPhase.Playing && Turn == player && Rules.Draws && _boneyard.Count > 0;

    /// <inheritdoc />
    public bool CanPass(int player) =>
        Phase == DominoesPhase.Playing && Turn == player && Moves(player).Count == 0 && !CanDraw(player);

    /// <inheritdoc />
    public bool TryPlay(int player, Tile tile, int target, out string? error)
    {
        if (!TryCheckTurn(player, out error))
        {
            return false;
        }

        _drawnTiles.Acting(player);

        error = !_hands[player].Contains(tile) ? "You do not have that tile"
            : !Moves(player).Contains(new DominoesMove(tile, target)) ? "That tile does not match there"
            : null;
        if (error is not null)
        {
            return false;
        }

        _hands[player].Remove(tile);
        _drawnTiles.Clear(player);
        Lay(tile, target);

        var points = Rules.Style == DominoesStyle.AllFives ? FivesPoints() : 0;
        _scores[SideOf(player)] += points;
        Actions++;
        LastAction = new DominoesAction(player, DominoesActionKind.Played, tile, target, points);
        if (points > 0 && _scores[SideOf(player)] >= Rules.Target)
        {
            EndGame(highestWins: true);
        }
        else if (_hands[player].Count == 0)
        {
            EndRound(player);
        }
        else
        {
            NextTurn();
        }

        CheckBlocked();
        return true;
    }
}
