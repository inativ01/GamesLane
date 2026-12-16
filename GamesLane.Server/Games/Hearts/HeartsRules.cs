using GamesLane.Server.Games.PlayingCards;

namespace GamesLane.Server.Games.Hearts;

/// <summary>
/// What a Hearts game is waiting for.
/// </summary>
public enum HeartsPhase
{
    /// <summary>Every player chooses 3 cards to pass.</summary>
    Passing,

    /// <summary>The players play the 13 tricks.</summary>
    Playing,

    /// <summary>A player took all 26 points and chooses how they score (with <see cref="HeartsRules.ShooterChooses"/>).</summary>
    MoonChoice,

    /// <summary>A hand has ended; the next one can be dealt.</summary>
    HandOver,

    /// <summary>The game has ended.</summary>
    GameOver,
}

/// <summary>
/// Where the cards are passed in a hand: to the left (the next player), to the right (the previous one), across, or not
/// at all. The hands go round in this order.
/// </summary>
public enum HeartsPass
{
    Left,
    Right,
    Across,
    Hold,
}

/// <summary>
/// A player at the end of a hand: the points they took in it, and their score after it.
/// </summary>
public record HeartsHandPlayer(int Player, int Points, int Score);

/// <summary>
/// The end of a hand: each player's points, and the player who shot the moon (took all 26 points), or null. A shooter
/// who chose to take 26 off their own score has -26 points.
/// </summary>
public record HeartsHandResult(HeartsHandPlayer[] Players, int? Moon);

/// <summary>
/// The rules of Hearts. With <paramref name="NoPointsOnFirstTrick"/>, nobody may play a heart or the queen of spades on
/// the first trick unless they hold nothing else. With <paramref name="ShooterChooses"/>, a player who shoots the moon
/// chooses between 26 off their own score and 26 added to every other player's; otherwise the others always get 26.
/// </summary>
public record HeartsRules(bool NoPointsOnFirstTrick = false, bool ShooterChooses = true)
{
    /// <summary>The cards each player passes.</summary>
    public const int PassCount = 3;

    /// <summary>The score that ends the game, at the end of a hand.</summary>
    public const int Target = 100;

    /// <summary>The points of all the hearts and the queen of spades.</summary>
    public const int AllPoints = 26;

    /// <summary>The card that leads the first trick.</summary>
    public static Card TwoOfClubs { get; } = new(Card.Two, Suit.Clubs);

    /// <summary>The queen of spades, worth 13 points.</summary>
    public static Card QueenOfSpades { get; } = new(12, Suit.Spades);

    /// <summary>A card's points: a heart 1, the queen of spades 13, any other card 0.</summary>
    public static int Points(Card card) => card.Suit == Suit.Hearts ? 1 : card == QueenOfSpades ? 13 : 0;

    /// <summary>Where the cards are passed in hand <paramref name="hand"/> (from 1): left, right, across, hold, and again.</summary>
    public static HeartsPass PassFor(int hand) => (HeartsPass)((hand - 1) % 4);

    /// <summary>The player who receives <paramref name="player"/>'s cards with <paramref name="pass"/> (themselves with Hold).</summary>
    public static int PassTarget(int player, HeartsPass pass) => (player + pass switch
    {
        HeartsPass.Left => 1,
        HeartsPass.Right => 3,
        HeartsPass.Across => 2,
        _ => 0,
    }) % 4;
}

/// <summary>
/// The options of Hearts (see <see cref="GameOptions"/>): what may be played on the first trick, and how shooting the
/// moon scores.
/// </summary>
public static class HeartsOptions
{
    /// <summary>The key of the first trick option.</summary>
    public const string FirstTrick = "firstTrick";

    /// <summary>The key of the shooting the moon option.</summary>
    public const string Moon = "moon";

    private const string AnyCard = "Any";
    private const string NoPoints = "NoPoints";
    private const string Choose = "Choose";
    private const string ToOthers = "ToOthers";

    /// <summary>Every option, in the order they are shown.</summary>
    public static IReadOnlyList<GameOption> All { get; } =
    [
        new GameOption(
            FirstTrick,
            "First trick",
            [
                new GameOptionChoice(AnyCard, "Any card", "A player who cannot follow suit may play any card, a heart or the Q♠ too"),
                new GameOptionChoice(NoPoints, "No points on the first trick",
                    "Nobody may play a heart or the Q♠ on the first trick, unless they hold nothing else"),
            ],
            AnyCard),
        new GameOption(
            Moon,
            "Shooting the moon",
            [
                new GameOptionChoice(Choose, "The shooter chooses",
                    "A player who takes all 26 points chooses: 26 off their own score, or 26 added to every other player's"),
                new GameOptionChoice(ToOthers, "Always 26 to the others",
                    "A player who takes all 26 points scores nothing, and every other player gets 26"),
            ],
            Choose),
    ];

    /// <summary>The rules the chosen options give.</summary>
    public static HeartsRules RulesFrom(IReadOnlyDictionary<string, string> options) => new(
        options.GetValueOrDefault(FirstTrick) == NoPoints,
        options.GetValueOrDefault(Moon) != ToOthers);
}
