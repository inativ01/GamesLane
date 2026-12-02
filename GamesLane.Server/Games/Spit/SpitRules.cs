using GamesLane.Server.Games.PlayingCards;

namespace GamesLane.Server.Games.Spit;

/// <summary>
/// Which of the two games is played.
/// </summary>
public enum SpitStyle
{
    /// <summary>Five stock piles in a row, all to see; deal after deal until a player has no cards left.</summary>
    Spit,

    /// <summary>A hidden hand of five and a draw pile; one deal.</summary>
    Speed,
}

/// <summary>
/// What a Spit / Speed game is waiting for.
/// </summary>
public enum SpitPhase
{
    /// <summary>A deal is laid out; both players call Spit (Flip in Speed) to start it.</summary>
    Ready,

    /// <summary>Both players called; the cards turn up at <see cref="ISpitGame.FlipAt"/>.</summary>
    Countdown,

    /// <summary>Both players play at once, as fast as they can.</summary>
    Playing,

    /// <summary>Spit: a deal has ended; <see cref="ISpitGame.Chooser"/> takes one of the two centre piles.</summary>
    Choosing,

    /// <summary>The game has ended.</summary>
    Over,
}

/// <summary>
/// A card played: the player, the card and the centre pile it went on.
/// </summary>
public record SpitPlay(int Player, Card Card, int Pile);

/// <summary>
/// The end of a Spit deal: the player who played all their stock cards first (null when the play was blocked), the
/// centre pile each player took (-1 for none), and the cards each then holds.
/// </summary>
public record SpitDealResult(int Deal, int? FirstOut, bool Blocked, int[] Taken, int[] Cards);

/// <summary>
/// The rules of a game, from its options.
/// </summary>
public record SpitRules(SpitStyle Style = SpitStyle.Spit)
{
    /// <summary>The players.</summary>
    public const int Players = 2;

    /// <summary>Spit: the stock piles in each player's row.</summary>
    public const int StockPiles = 5;

    /// <summary>Spit: the cards a full row of stock piles holds (1 to 5).</summary>
    public const int RowCards = 15;

    /// <summary>Speed: the cards in a hand.</summary>
    public const int HandSize = 5;

    /// <summary>Speed: the cards dealt to each player (the hand and the draw pile).</summary>
    public const int SpeedCards = 20;

    /// <summary>Speed: the cards in each side pile, with the one that starts a centre pile.</summary>
    public const int SidePile = 6;

    /// <summary>The time between both players calling and the cards turning up.</summary>
    public static readonly TimeSpan Countdown = TimeSpan.FromSeconds(5);
}

/// <summary>
/// The options of Spit / Speed.
/// </summary>
public static class SpitOptions
{
    /// <summary>The key of the style option.</summary>
    public const string Style = "style";

    /// <summary>
    /// All options, in the order they are shown.
    /// </summary>
    public static IReadOnlyList<GameOption> All { get; } =
    [
        new GameOption(
            Style,
            "Style",
            [
                new GameOptionChoice(nameof(SpitStyle.Spit), "Spit",
                    "Five stock piles in a row, all to see. Deal after deal, until a player has no cards left."),
                new GameOptionChoice(nameof(SpitStyle.Speed), "Speed",
                    "A hidden hand of five and a draw pile. The first to play all 20 cards wins."),
            ],
            nameof(SpitStyle.Spit)),
    ];

    /// <summary>
    /// The rules for the chosen options (as kept by the session, with every option present and valid).
    /// </summary>
    public static SpitRules RulesFrom(IReadOnlyDictionary<string, string> options) =>
        new(Enum.TryParse<SpitStyle>(options.GetValueOrDefault(Style), out var style) ? style : SpitStyle.Spit);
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
