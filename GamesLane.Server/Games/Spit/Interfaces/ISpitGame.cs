using GamesLane.Server.Games.PlayingCards;

namespace GamesLane.Server.Games.Spit;

/// <summary>
/// Spit / Speed rules for one game of 2 players, numbered 0 and 1, who play at the same time, without turns: each plays
/// a card one rank above or below the top card of either centre pile (the ace on the king or the two). When they are
/// stuck, both call Spit (Flip in Speed), and after <see cref="SpitRules.Countdown"/> a card turns up on the centre piles.
/// </summary>
public interface ISpitGame
{
    /// <summary>The rules of this game.</summary>
    SpitRules Rules { get; }

    /// <summary>What the game is waiting for.</summary>
    SpitPhase Phase { get; }

    /// <summary>The deal being played, from 1 (Speed has one).</summary>
    int Deal { get; }

    /// <summary>During the countdown, when the cards turn up; otherwise null.</summary>
    DateTimeOffset? FlipAt { get; }

    /// <summary>The countdowns so far, so a page can tell a new one.</summary>
    int Countdowns { get; }

    /// <summary>The cards played and moved so far, so a page can tell a new one.</summary>
    int Actions { get; }

    /// <summary>The shuffles so far (deals, and Speed's new side piles).</summary>
    int Shuffles { get; }

    /// <summary>The last card played, or null.</summary>
    SpitPlay? LastPlay { get; }

    /// <summary>Spit: the player who chooses a centre pile, while <see cref="SpitPhase.Choosing"/>.</summary>
    int? Chooser { get; }

    /// <summary>Spit: in a deal with one centre pile (a player had no spit cards), that pile; otherwise null.</summary>
    int? OnePile { get; }

    /// <summary>Spit: how the last deal ended, or null.</summary>
    SpitDealResult? LastDeal { get; }

    /// <summary>The winner, once the game is over.</summary>
    int? Winner { get; }

    /// <summary>Whether the game has ended.</summary>
    bool IsOver { get; }

    /// <summary>Whether neither player can play a card (or, in Spit, move one that turns up a new card).</summary>
    bool IsStuck { get; }

    /// <summary>Centre pile <paramref name="pile"/> (0 or 1), from the bottom up.</summary>
    IReadOnlyList<Card> Centre(int pile);

    /// <summary>Whether <paramref name="player"/> has called Spit (or Flip) and waits for the other player.</summary>
    bool HasCalled(int player);

    /// <summary>
    /// Whether <paramref name="player"/> can play a card now (or, in Spit, turn a card face up, or move one that uncovers
    /// a face-down card).
    /// </summary>
    bool CanPlay(int player);

    /// <summary>The cards <paramref name="player"/> holds: in Spit their stock and spit cards, in Speed their hand and draw pile.</summary>
    int CardCount(int player);

    /// <summary>Spit: stock pile <paramref name="pile"/> (0 to 4) of <paramref name="player"/>, from the bottom up.</summary>
    IReadOnlyList<Card> Stock(int player, int pile);

    /// <summary>Spit: how many of the top cards of that stock pile are face up.</summary>
    int FaceUp(int player, int pile);

    /// <summary>Spit: the spit cards <paramref name="player"/> has left.</summary>
    int SpitCount(int player);

    /// <summary>Speed: <paramref name="player"/>'s hand.</summary>
    IReadOnlyList<Card> Hand(int player);

    /// <summary>Speed: the cards left in <paramref name="player"/>'s draw pile.</summary>
    int DrawCount(int player);

    /// <summary>Speed: the cards left in side pile <paramref name="pile"/>, next to centre pile <paramref name="pile"/>.</summary>
    int SideCount(int pile);

    /// <summary>
    /// <paramref name="player"/> calls Spit (Flip in Speed): to start the deal, or once <see cref="IsStuck"/> (refused
    /// while a card can still be played). Once both have called, the
    /// countdown runs from <paramref name="now"/>.
    /// </summary>
    bool TryCall(int player, DateTimeOffset now, out string? error);

    /// <summary>Turns up the cards once the countdown is over at <paramref name="now"/>. Returns true if it did.</summary>
    bool Update(DateTimeOffset now);

    /// <summary>
    /// <paramref name="player"/> plays <paramref name="card"/> (in Spit the top card of one of their stock piles, in Speed
    /// a card in their hand) on centre pile <paramref name="pile"/>.
    /// </summary>
    bool TryPlay(int player, Card card, int pile, out string? error);

    /// <summary>
    /// Spit: <paramref name="player"/> moves the face-up top card of stock pile <paramref name="from"/> to stock pile
    /// <paramref name="to"/>, which is empty or has a face-up card of the same rank on top.
    /// </summary>
    bool TryMove(int player, int from, int to, out string? error);

    /// <summary>
    /// Spit: <paramref name="player"/> turns face up the face-down card on top of stock pile <paramref name="pile"/>
    /// (left there once the card above it was played or moved); until then it cannot be played or moved.
    /// </summary>
    bool TryTurnUp(int player, int pile, out string? error);

    /// <summary>Spit: the <see cref="Chooser"/> takes centre pile <paramref name="pile"/>; the other player takes the other.</summary>
    bool TryTakePile(int player, int pile, out string? error);
}
