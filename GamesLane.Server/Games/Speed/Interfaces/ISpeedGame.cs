using GamesLane.Server.Games.PlayingCards;

namespace GamesLane.Server.Games.Speed;

/// <summary>
/// Speed rules for one game of 2 players, numbered 0 and 1, who play at the same time, without turns: each holds a hidden
/// hand of five and plays a card one rank above or below the top card of either centre pile (the ace on the king or the
/// two). When they are stuck, both call Flip, and after <see cref="SpeedRules.Countdown"/> each side pile turns up a card
/// on its centre pile. The first to play all their cards wins the game, and scores the cards the other player has left.
/// </summary>
public interface ISpeedGame
{
    /// <summary>What the game is waiting for.</summary>
    SpeedPhase Phase { get; }

    /// <summary>During the countdown, when the cards turn up; otherwise null.</summary>
    DateTimeOffset? FlipAt { get; }

    /// <summary>The countdowns so far, so a page can tell a new one.</summary>
    int Countdowns { get; }

    /// <summary>The cards played so far, so a page can tell a new one.</summary>
    int Actions { get; }

    /// <summary>The shuffles so far (the deal, and the new side piles).</summary>
    int Shuffles { get; }

    /// <summary>The last card played, or null.</summary>
    SpeedPlay? LastPlay { get; }

    /// <summary>The winner, once the game is over.</summary>
    int? Winner { get; }

    /// <summary>Whether the game has ended.</summary>
    bool IsOver { get; }

    /// <summary>Whether neither player can play a card (or draw one, when players draw by hand).</summary>
    bool IsStuck { get; }

    /// <summary>Whether players draw from their draw pile by hand, rather than the hand filling up after every card played.</summary>
    bool DrawByHand { get; }

    /// <summary>Once the game is over, the points the winner scores: the cards the other player has left.</summary>
    int Points { get; }

    /// <summary>Centre pile <paramref name="pile"/> (0 or 1), from the bottom up.</summary>
    IReadOnlyList<Card> Centre(int pile);

    /// <summary>Whether <paramref name="player"/> has called Flip and waits for the other player.</summary>
    bool HasCalled(int player);

    /// <summary>Whether <paramref name="player"/> can play a card now.</summary>
    bool CanPlay(int player);

    /// <summary>Whether <paramref name="player"/> can draw a card now: they draw by hand, have fewer than 5 cards in hand and some in the draw pile.</summary>
    bool CanDraw(int player);

    /// <summary>The cards <paramref name="player"/> holds: their hand and draw pile.</summary>
    int CardCount(int player);

    /// <summary><paramref name="player"/>'s hand.</summary>
    IReadOnlyList<Card> Hand(int player);

    /// <summary>The cards left in <paramref name="player"/>'s draw pile.</summary>
    int DrawCount(int player);

    /// <summary>The cards left in side pile <paramref name="pile"/>, next to centre pile <paramref name="pile"/>.</summary>
    int SideCount(int pile);

    /// <summary>
    /// <paramref name="player"/> calls Flip: to start, or once <see cref="IsStuck"/> (refused while a card can still be
    /// played). Once both have called, the countdown runs from <paramref name="now"/>.
    /// </summary>
    bool TryCall(int player, DateTimeOffset now, out string? error);

    /// <summary>Turns up the cards once the countdown is over at <paramref name="now"/>. Returns true if it did.</summary>
    bool Update(DateTimeOffset now);

    /// <summary><paramref name="player"/> plays <paramref name="card"/> from their hand on centre pile <paramref name="pile"/>.</summary>
    bool TryPlay(int player, Card card, int pile, out string? error);

    /// <summary><paramref name="player"/> draws the top card of their draw pile into their hand (when they draw by hand, with fewer than 5 cards in it).</summary>
    bool TryDraw(int player, out string? error);
}
