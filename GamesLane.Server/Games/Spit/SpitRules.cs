using GamesLane.Server.Games.PlayingCards;

namespace GamesLane.Server.Games.Spit;

/// <summary>
/// What a Spit game is waiting for.
/// </summary>
public enum SpitPhase
{
    /// <summary>A deal is laid out; both players call Spit to start it.</summary>
    Ready,

    /// <summary>Both players called; the cards turn up at <see cref="ISpitGame.FlipAt"/>.</summary>
    Countdown,

    /// <summary>Both players play at once, as fast as they can.</summary>
    Playing,

    /// <summary>A deal has ended; <see cref="ISpitGame.Chooser"/> takes one of the two centre piles.</summary>
    Choosing,

    /// <summary>The game has ended.</summary>
    Over,
}

/// <summary>
/// A card played: the player, the card and the centre pile it went on.
/// </summary>
public record SpitPlay(int Player, Card Card, int Pile);

/// <summary>
/// The end of a deal: the player who played all their stock cards first (null when the play was blocked), the
/// centre pile each player took (-1 for none), and the cards each then holds.
/// </summary>
public record SpitDealResult(int Deal, int? FirstOut, bool Blocked, int[] Taken, int[] Cards);

/// <summary>
/// The fixed sizes of Spit.
/// </summary>
public static class SpitRules
{
    /// <summary>The players.</summary>
    public const int Players = 2;

    /// <summary>The stock piles in each player's row.</summary>
    public const int StockPiles = 5;

    /// <summary>The cards a full row of stock piles holds (1 to 5).</summary>
    public const int RowCards = 15;

    /// <summary>The time between both players calling and the cards turning up.</summary>
    public static readonly TimeSpan Countdown = TimeSpan.FromSeconds(3);
}

/// <summary>
/// Which cards go on which.
/// </summary>
public static class SpitCards
{
    /// <summary>
    /// Whether <paramref name="card"/> can go on <paramref name="top"/>: one rank above or below it, whatever the suit;
    /// the ace goes on both the king and the two.
    /// </summary>
    public static bool Fits(Card card, Card top) => Math.Abs(card.Rank - top.Rank) is 1 or Card.Ace - Card.Two;
}
