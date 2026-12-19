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

    /// <summary>
    /// A deal has ended and the centre piles are taken: by <see cref="ISpitGame.Chooser"/>, or when
    /// <see cref="ISpitGame.Slap"/> by both players, the first to tap a pile getting it.
    /// </summary>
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

    /// <summary>The time from the first player taking a pile to the piles going to their players.</summary>
    public static readonly TimeSpan ClaimWindow = TimeSpan.FromSeconds(2);
}

/// <summary>
/// The rules of a game, from its options: whether the end of a deal is a slap (<see cref="Slap"/>: both players tap a
/// pile, and the first to tap one gets it) or the first player out chooses, and whether a stock card may move onto a
/// card of the same rank (<see cref="SameRankMoves"/>; a move to an empty place is always allowed).
/// </summary>
public record SpitSettings(bool Slap = true, bool SameRankMoves = false);

/// <summary>
/// The options of Spit.
/// </summary>
public static class SpitOptions
{
    /// <summary>The key of the option for the end of a deal.</summary>
    public const string Ending = "ending";

    /// <summary>The key of the option for moving a card onto the same rank.</summary>
    public const string SameRank = "sameRank";

    private const string SlapValue = "Slap";
    private const string FirstOut = "FirstOut";
    private const string Allowed = "Allowed";

    /// <summary>
    /// All options, in the order they are shown.
    /// </summary>
    public static IReadOnlyList<GameOption> All { get; } =
    [
        new GameOption(
            Ending,
            "At the end of a deal",
            [
                new GameOptionChoice(SlapValue, "Both players tap a pile",
                    "Both players tap a centre pile. The first to tap a pile takes it, and the other player takes the other pile"),
                new GameOptionChoice(FirstOut, "The first player out chooses",
                    "The first player to play all their stock cards takes one of the centre piles, and the other player the other. When nobody can play, the player with fewer stock cards chooses"),
            ],
            SlapValue),
        new GameOption(
            SameRank,
            "Moving a card onto the same rank",
            [
                new GameOptionChoice("No", "Not allowed", "A stock card can only move to an empty place"),
                new GameOptionChoice(Allowed, "Allowed", "A stock card can also move onto a card of the same rank"),
            ],
            "No"),
    ];

    /// <summary>
    /// The rules the chosen options make.
    /// </summary>
    public static SpitSettings SettingsFrom(IReadOnlyDictionary<string, string> options) =>
        new(options.GetValueOrDefault(Ending) != FirstOut, options.GetValueOrDefault(SameRank) == Allowed);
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
