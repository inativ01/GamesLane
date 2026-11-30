namespace GamesLane.Server.Games.TileRummy;

/// <summary>
/// Tile Rummy for 2 to 4 players, numbered from 0 in turn order, round after round. Each player gets 14 tiles. On their
/// turn, a player changes the table as they like: they add tiles from their rack to new or existing sets, and move tiles
/// between sets (after their first play). Their changes are a draft until they end the turn, when every set on the table
/// must be valid (see <see cref="TileRummyTiles.TryArrange"/>), they must have played at least one tile, and their first
/// play must reach <see cref="TileRummyRules.Opening"/> from their own tiles in new sets. Instead, they draw a tile (or
/// pass when the pool is empty). The first to play all their tiles wins the round and scores what the others' tiles count
/// for, which the others lose; the first to the score target wins the game.
/// </summary>
public interface ITileRummyGame
{
    /// <summary>The rules of this game.</summary>
    TileRummyRules Rules { get; }

    /// <summary>The number of players.</summary>
    int Players { get; }

    /// <summary>The round being played, from 1.</summary>
    int RoundNumber { get; }

    /// <summary>What the game is waiting for.</summary>
    TileRummyPhase Phase { get; }

    /// <summary>The player to play.</summary>
    int Turn { get; }

    /// <summary>The number of turns so far in the game, so a timer can tell a new turn.</summary>
    int TurnNumber { get; }

    /// <summary>The sets on the table, with the changes of the player to play (their draft).</summary>
    IReadOnlyList<IReadOnlyList<RummyTile>> Table { get; }

    /// <summary>Whether the player to play has changed the table or their rack this turn.</summary>
    bool HasChanges { get; }

    /// <summary>Whether the player to play can undo a change.</summary>
    bool CanUndo { get; }

    /// <summary>The tiles the player to play has moved from their rack to the table this turn.</summary>
    IReadOnlyList<RummyTile> Played { get; }

    /// <summary>
    /// What the valid sets made only of the player to play's tiles from their rack are worth: their first play so far.
    /// </summary>
    int DraftValue { get; }

    /// <summary>The tiles played in the last turn that ended with a play.</summary>
    IReadOnlyList<RummyTile> LastPlayed { get; }

    /// <summary>The tiles left in the pool.</summary>
    int PoolCount { get; }

    /// <summary>A player's tiles, in rack order (for the player to play, with their draft).</summary>
    IReadOnlyList<RummyTile> Hand(int player);

    /// <summary>Whether a player has made their first play.</summary>
    bool HasOpened(int player);

    /// <summary>Each player's score.</summary>
    IReadOnlyList<int> Scores { get; }

    /// <summary>The last turn in this round, or null.</summary>
    TileRummyAction? LastAction { get; }

    /// <summary>The number of turns ended and rounds dealt so far, so a page can tell a new one.</summary>
    int Actions { get; }

    /// <summary>How the last round ended, or null during the first.</summary>
    TileRummyRoundResult? LastResult { get; }

    /// <summary>Whether the game has ended.</summary>
    bool IsOver { get; }

    /// <summary>The winners once the game is over (more than one on a tie), otherwise empty.</summary>
    IReadOnlyList<int> Winners { get; }

    /// <summary>
    /// <paramref name="player"/>, whose turn it is, moves <paramref name="tile"/> (from their rack or the table) to the
    /// set at <paramref name="target"/> on the table, to a new set (<see cref="TileRummyGame.NewSet"/>), or back to their
    /// rack (<see cref="TileRummyGame.ToRack"/>, only a tile that was in it when the turn started).
    /// </summary>
    bool TryMove(int player, RummyTile tile, int target, out string? error);

    /// <summary><paramref name="player"/>, whose turn it is, undoes their last change.</summary>
    bool TryUndo(int player, out string? error);

    /// <summary><paramref name="player"/>, whose turn it is, puts the table and their rack back as they were.</summary>
    bool TryReset(int player, out string? error);

    /// <summary>
    /// <paramref name="player"/>, whose turn it is and who has made no changes, draws a tile, or passes when the pool is
    /// empty. Their turn ends.
    /// </summary>
    bool TryDraw(int player, out string? error);

    /// <summary><paramref name="player"/>, whose turn it is, ends it with the table as they changed it.</summary>
    bool TryEndTurn(int player, out string? error);

    /// <summary>
    /// The turn timer ran out: the table goes back as it was, the player to play draws up to
    /// <see cref="TileRummyRules.PenaltyTiles"/> tiles, and the turn passes.
    /// </summary>
    void TimeOut();

    /// <summary><paramref name="player"/>'s turn is skipped (they are absent): the table goes back as it was.</summary>
    bool TrySkip(int player, out string? error);

    /// <summary>Deals the round after round <paramref name="round"/>. If it has already been dealt, nothing changes.</summary>
    bool TryNextRound(int round, out string? error);
}
