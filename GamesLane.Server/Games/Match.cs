using System.Diagnostics.CodeAnalysis;

namespace GamesLane.Server.Games;

/// <summary>
/// The Game end option of the two-player games played game after game (tic-tac-toe, Wolf and Sheep, Nine Men's Morris
/// and Speed): one game, a match to a number of wins, or (tic-tac-toe only) endless.
/// </summary>
public static class MatchOptions
{
    /// <summary>
    /// The key of the Game end option.
    /// </summary>
    public const string GameEnd = "gameEnd";

    /// <summary>
    /// The value of one game.
    /// </summary>
    public const string OneGame = "One";

    /// <summary>
    /// The value of a game that goes on until the players leave.
    /// </summary>
    public const string Endless = "Endless";

    /// <summary>
    /// The start of the value of a game played to a number of points, e.g. "Points25".
    /// </summary>
    public const string PointsPrefix = "Points";

    private static readonly int[] Targets = [3, 5, 10];

    private static readonly int[] PointTargets = [15, 25, 50];

    /// <summary>
    /// The Game end option, with Endless if <paramref name="endless"/> and a match to a number of points if
    /// <paramref name="points"/>, defaulting to <paramref name="defaultValue"/>.
    /// </summary>
    public static IReadOnlyList<GameOption> All(bool endless, string defaultValue, bool points = false) =>
    [
        new GameOption(
            GameEnd,
            "Game end",
            [
                new GameOptionChoice(OneGame, "One game", "One game, then play again"),
                .. points
                    ? PointTargets.Select(n => new GameOptionChoice(PointsPrefix + n, $"First to {n} points",
                        "Game after game, until a player has scored that many points"))
                    : [],
                .. Targets.Select(n => new GameOptionChoice(n.ToString(), $"First to {n} wins", "Game after game, until a player has won that many")),
                .. endless ? [new GameOptionChoice(Endless, "Endless", "Game after game, until the players leave")] : Array.Empty<GameOptionChoice>(),
            ],
            defaultValue),
    ];

    /// <summary>
    /// Whether the chosen options make a match played to a number of points, not of wins.
    /// </summary>
    public static bool IsPoints(IReadOnlyDictionary<string, string> options) =>
        options.GetValueOrDefault(GameEnd)?.StartsWith(PointsPrefix, StringComparison.Ordinal) ?? false;

    /// <summary>
    /// The match the chosen options make.
    /// </summary>
    public static Match MatchFrom(IReadOnlyDictionary<string, string> options) =>
        options.GetValueOrDefault(GameEnd) switch
        {
            Endless => new Match(Match.EndlessTarget),
            { } value when value.StartsWith(PointsPrefix, StringComparison.Ordinal)
                && int.TryParse(value[PointsPrefix.Length..], out var target) && target > 1 => new Match(target),
            { } value when int.TryParse(value, out var target) && target > 1 => new Match(target),
            _ => new Match(Match.OneGameTarget),
        };
}

/// <summary>
/// The standing of a two-player match played game after game: each player's wins, the draws, and the game being
/// played. <see cref="Target"/> is the wins that win the match, <see cref="OneGameTarget"/> for a single game (over
/// after it, whatever its result) or <see cref="EndlessTarget"/> for a match that never ends.
/// </summary>
public sealed class Match(int target)
{
    /// <summary>
    /// The target of a single game.
    /// </summary>
    public const int OneGameTarget = 1;

    /// <summary>
    /// The target of a match that never ends.
    /// </summary>
    public const int EndlessTarget = 0;

    private int[] _wins = new int[2];
    private int _draws;
    private int _game = 1;
    private bool _decided;

    public int Target { get; private set; } = target;

    public IReadOnlyList<int> Wins => _wins;

    public int Draws => _draws;

    /// <summary>
    /// The game being played (or just played), from 1.
    /// </summary>
    public int GameNumber => _game;

    /// <summary>
    /// Whether the current game has a result, until the next one starts.
    /// </summary>
    public bool IsGameDecided => _decided;

    public bool IsOver => _decided && (Target == OneGameTarget || Target > OneGameTarget && _wins.Max() >= Target);

    /// <summary>
    /// The player who won the match, or null.
    /// </summary>
    public int? Winner => IsOver && _wins[0] != _wins[1] ? (_wins[0] > _wins[1] ? 0 : 1) : null;

    /// <summary>
    /// Records the current game's result: won by <paramref name="player"/> (0 or 1), or drawn if null. A win counts
    /// <paramref name="amount"/> in <see cref="Wins"/> (1, or the points scored in a match to a number of points).
    /// </summary>
    public void Record(int? player, int amount = 1)
    {
        if (_decided)
        {
            return;
        }

        _decided = true;
        if (player is { } winner)
        {
            _wins[winner] += amount;
        }
        else
        {
            _draws++;
        }
    }

    /// <summary>
    /// Moves on to the next game, once the current one has a result and the match is not over.
    /// </summary>
    public bool TryNext([NotNullWhen(false)] out string? error)
    {
        if (!_decided)
        {
            error = "This round is not finished yet";
            return false;
        }

        if (IsOver)
        {
            error = "The game is over";
            return false;
        }

        _game++;
        _decided = false;
        error = null;
        return true;
    }
}
