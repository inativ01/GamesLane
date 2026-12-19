using GamesLane.Server.Games.PlayingCards;

namespace GamesLane.Server.Games.Spit;

/// <summary>
/// Spit rules for one game of 2 players, numbered 0 and 1, who play at the same time, without turns: each plays
/// a card one rank above or below the top card of either centre pile (the ace on the king or the two). When they are
/// stuck, both call Spit, and after <see cref="SpitRules.Countdown"/> a card turns up on the centre piles.
/// </summary>
public interface ISpitGame
{
    /// <summary>What the game is waiting for.</summary>
    SpitPhase Phase { get; }

    /// <summary>The deal being played, from 1.</summary>
    int Deal { get; }

    /// <summary>During the countdown, when the cards turn up; otherwise null.</summary>
    DateTimeOffset? FlipAt { get; }

    /// <summary>The countdowns so far, so a page can tell a new one.</summary>
    int Countdowns { get; }

    /// <summary>The cards played and moved so far, so a page can tell a new one.</summary>
    int Actions { get; }

    /// <summary>The shuffles so far (one per deal).</summary>
    int Shuffles { get; }

    /// <summary>The last card played, or null.</summary>
    SpitPlay? LastPlay { get; }

    /// <summary>The player who chooses a centre pile, while <see cref="SpitPhase.Choosing"/> (not in a <see cref="Slap"/>).</summary>
    int? Chooser { get; }

    /// <summary>
    /// Whether the end of a deal is a slap: both players tap a centre pile, the first to tap one takes it and the other
    /// player takes the other. Otherwise the <see cref="Chooser"/> takes one.
    /// </summary>
    bool Slap { get; }

    /// <summary>Whether a stock card may move onto a face-up card of the same rank (a move to an empty place is always allowed).</summary>
    bool SameRankMoves { get; }

    /// <summary>The player who played all their stock cards first, while <see cref="SpitPhase.Choosing"/> (null when the play was blocked).</summary>
    int? FirstOut { get; }

    /// <summary>In a <see cref="Slap"/>, from the first tap, when the piles go to their players (see <see cref="Update"/>); otherwise null.</summary>
    DateTimeOffset? ClaimEndsAt { get; }

    /// <summary>In a <see cref="Slap"/>, whether <paramref name="player"/> has tapped a centre pile.</summary>
    bool HasTaken(int player);

    /// <summary>In a <see cref="Slap"/>, the player who has tapped centre pile <paramref name="pile"/>, or null.</summary>
    int? ClaimedBy(int pile);

    /// <summary>In a deal with one centre pile (a player had no spit cards), that pile; otherwise null.</summary>
    int? OnePile { get; }

    /// <summary>How the last deal ended, or null.</summary>
    SpitDealResult? LastDeal { get; }

    /// <summary>The winner, once the game is over.</summary>
    int? Winner { get; }

    /// <summary>Whether the game has ended.</summary>
    bool IsOver { get; }

    /// <summary>Whether neither player can play a card (or move one that turns up a new card).</summary>
    bool IsStuck { get; }

    /// <summary>Centre pile <paramref name="pile"/> (0 or 1), from the bottom up.</summary>
    IReadOnlyList<Card> Centre(int pile);

    /// <summary>Whether <paramref name="player"/> has called Spit and waits for the other player.</summary>
    bool HasCalled(int player);

    /// <summary>
    /// Whether <paramref name="player"/> can play a card now (or turn a card face up, or move one that uncovers
    /// a face-down card).
    /// </summary>
    bool CanPlay(int player);

    /// <summary>The cards <paramref name="player"/> holds: their stock and spit cards.</summary>
    int CardCount(int player);

    /// <summary>Stock pile <paramref name="pile"/> (0 to 4) of <paramref name="player"/>, from the bottom up.</summary>
    IReadOnlyList<Card> Stock(int player, int pile);

    /// <summary>How many of the top cards of that stock pile are face up.</summary>
    int FaceUp(int player, int pile);

    /// <summary>The spit cards <paramref name="player"/> has left.</summary>
    int SpitCount(int player);

    /// <summary>
    /// <paramref name="player"/> calls Spit: to start the deal, or once <see cref="IsStuck"/> (refused
    /// while a card can still be played). Once both have called, the
    /// countdown runs from <paramref name="now"/>.
    /// </summary>
    bool TryCall(int player, DateTimeOffset now, out string? error);

    /// <summary>
    /// Turns up the cards once the countdown is over at <paramref name="now"/>, or in a <see cref="Slap"/> gives the piles to
    /// their players once <see cref="ClaimEndsAt"/> has passed (the pile nobody tapped goes to the player who tapped none).
    /// Returns true if it did.
    /// </summary>
    bool Update(DateTimeOffset now);

    /// <summary>
    /// <paramref name="player"/> plays <paramref name="card"/>, the top card of one of their stock piles, on centre pile
    /// <paramref name="pile"/>.
    /// </summary>
    bool TryPlay(int player, Card card, int pile, out string? error);

    /// <summary>
    /// <paramref name="player"/> moves the face-up top card of stock pile <paramref name="from"/> to stock pile
    /// <paramref name="to"/>, which is empty or has a face-up card of the same rank on top.
    /// </summary>
    bool TryMove(int player, int from, int to, out string? error);

    /// <summary>
    /// <paramref name="player"/> turns face up the face-down card on top of stock pile <paramref name="pile"/>
    /// (left there once the card above it was played or moved); until then it cannot be played or moved.
    /// </summary>
    bool TryTurnUp(int player, int pile, out string? error);

    /// <summary>
    /// The <see cref="Chooser"/> takes centre pile <paramref name="pile"/>, and the other player takes the other. In a
    /// <see cref="Slap"/>, either player taps a pile at <paramref name="now"/>: refused when the other player has tapped it.
    /// </summary>
    bool TryTakePile(int player, int pile, DateTimeOffset now, out string? error);
}
