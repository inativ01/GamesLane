namespace GamesLane.Server.Games.Rummy;

/// <summary>
/// Rummy with playing cards, for 2 to 4 players in Tile style or 2 to 6 in Classic, numbered from 0 in turn order,
/// round after round (or one round). On their turn, a player lays sets on the table (see
/// <see cref="RummyCards.TryArrange"/>) from their hand; their changes are a draft until the turn ends, when every set
/// must be valid and their first play must reach <see cref="RummyRules.Opening"/> from their own cards in new sets, and
/// include a run when <see cref="RummyRules.OpeningRequiresRun"/> is set.
/// <list type="bullet">
/// <item>Tile style: they may also add to the sets on the table and move cards between them (after their first play),
/// and must play at least one card; or else they draw a card (pass when the deck is empty), which ends the turn.</item>
/// <item>Classic: they first draw from the deck or take the discard pile's top card, may add their cards to the sets on
/// the table (after their first play) but not move the cards already there, and end the turn by discarding a card (or
/// by playing their last one).</item>
/// </list>
/// The first to play all their cards wins the round and scores what the others' cards count for (which the others lose
/// in Tile style); the first to the score target wins the game.
/// </summary>
public interface IRummyGame
{
    /// <summary>The rules of this game.</summary>
    RummyRules Rules { get; }

    /// <summary>The number of players.</summary>
    int Players { get; }

    /// <summary>The round being played, from 1.</summary>
    int RoundNumber { get; }

    /// <summary>What the game is waiting for.</summary>
    RummyPhase Phase { get; }

    /// <summary>The player to play.</summary>
    int Turn { get; }

    /// <summary>The number of turns so far in the game, so a timer can tell a new turn.</summary>
    int TurnNumber { get; }

    /// <summary>Whether the player to play has drawn this turn (Classic).</summary>
    bool HasDrawn { get; }

    /// <summary>The card the player to play took from the discard pile this turn (Classic), or null.</summary>
    RummyCard? TookDiscard { get; }

    /// <summary>
    /// The cards <paramref name="player"/> has drawn or taken, until they act after another player has (see
    /// <see cref="Games.DrawnCards{T}"/>); without the card a timed-out Classic turn discarded.
    /// </summary>
    IReadOnlyList<RummyCard> DrawnCards(int player);

    /// <summary>The sets on the table, with the changes of the player to play (their draft).</summary>
    IReadOnlyList<IReadOnlyList<RummyCard>> Table { get; }

    /// <summary>Whether the player to play has changed the table or their hand this turn (since drawing, in Classic).</summary>
    bool HasChanges { get; }

    /// <summary>Whether the player to play can undo a change.</summary>
    bool CanUndo { get; }

    /// <summary>The cards the player to play has moved from their hand to the table this turn.</summary>
    IReadOnlyList<RummyCard> Played { get; }

    /// <summary>
    /// What the valid sets made only of the player to play's cards from their hand are worth: their first play so far.
    /// </summary>
    int DraftValue { get; }

    /// <summary>The cards played in the last turn that played some.</summary>
    IReadOnlyList<RummyCard> LastPlayed { get; }

    /// <summary>The cards left in the deck.</summary>
    int DeckCount { get; }

    /// <summary>The discard pile, its top card last (Classic; empty in Tile style).</summary>
    IReadOnlyList<RummyCard> Discards { get; }

    /// <summary>A player's cards, in hand order (for the player to play, with their draft).</summary>
    IReadOnlyList<RummyCard> Hand(int player);

    /// <summary>Whether a player has made their first play.</summary>
    bool HasOpened(int player);

    /// <summary>Each player's score.</summary>
    IReadOnlyList<int> Scores { get; }

    /// <summary>The last turn in this round, or null.</summary>
    RummyAction? LastAction { get; }

    /// <summary>The number of turns ended, draws and rounds dealt so far, so a page can tell a new one.</summary>
    int Actions { get; }

    /// <summary>How the last round ended, or null during the first.</summary>
    RummyRoundResult? LastResult { get; }

    /// <summary>Whether the game has ended.</summary>
    bool IsOver { get; }

    /// <summary>The winners once the game is over (more than one on a tie), otherwise empty.</summary>
    IReadOnlyList<int> Winners { get; }

    /// <summary>
    /// <paramref name="player"/>, whose turn it is, moves <paramref name="card"/> (from their hand or the table) to the
    /// set at <paramref name="target"/> on the table, to a new set (<see cref="RummyGame.NewSet"/>), or back to their hand
    /// (<see cref="RummyGame.ToHand"/>, only a card they played this turn).
    /// </summary>
    bool TryMove(int player, RummyCard card, int target, out string? error);

    /// <summary><paramref name="player"/>, whose turn it is, undoes their last change.</summary>
    bool TryUndo(int player, out string? error);

    /// <summary><paramref name="player"/>, whose turn it is, puts the table and their hand back as they were.</summary>
    bool TryReset(int player, out string? error);

    /// <summary>
    /// Tile style: <paramref name="player"/>, whose turn it is and who has made no changes, draws a card, or passes when
    /// the deck is empty; their turn ends. Classic: they draw from the deck, or (<paramref name="fromDiscard"/>) take the
    /// discard pile's top card, and go on with their turn.
    /// </summary>
    bool TryDraw(int player, bool fromDiscard, out string? error);

    /// <summary>
    /// Classic: <paramref name="player"/>, whose turn it is and who has drawn, discards <paramref name="card"/>, ending
    /// their turn with the table as they changed it.
    /// </summary>
    bool TryDiscard(int player, RummyCard card, out string? error);

    /// <summary>
    /// <paramref name="player"/>, whose turn it is, ends it with the table as they changed it (in Classic, only by playing
    /// their last card).
    /// </summary>
    bool TryEndTurn(int player, out string? error);

    /// <summary>
    /// The turn timer ran out, and the turn passes. The latest of the player's changes this turn that could end it, with a
    /// card played from their hand, is kept (the table as it is, if it could); without one, the table goes back as it was
    /// and the player takes a card. In Classic, the hand keeps its size: for a player who had not drawn, the deck's top
    /// card goes on the discard pile (with nothing left to draw, the round ends); one who had drawn then discards the card
    /// they drew if they still hold it, otherwise their highest card (see the turn's <see cref="RummyAction"/>).
    /// </summary>
    void TimeOut();

    /// <summary>Deals the round after round <paramref name="round"/>. If it has already been dealt, nothing changes.</summary>
    bool TryNextRound(int round, out string? error);
}
