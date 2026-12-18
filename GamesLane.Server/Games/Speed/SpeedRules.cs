using GamesLane.Server.Games.PlayingCards;

namespace GamesLane.Server.Games.Speed;

/// <summary>
/// What a Speed game is waiting for.
/// </summary>
public enum SpeedPhase
{
    /// <summary>The cards are dealt; both players call Flip to start.</summary>
    Ready,

    /// <summary>Both players called; the cards turn up at <see cref="ISpeedGame.FlipAt"/>.</summary>
    Countdown,

    /// <summary>Both players play at once, as fast as they can.</summary>
    Playing,

    /// <summary>The game has ended.</summary>
    Over,
}

/// <summary>
/// A card played: the player, the card and the centre pile it went on.
/// </summary>
public record SpeedPlay(int Player, Card Card, int Pile);

/// <summary>
/// The fixed sizes of Speed.
/// </summary>
public static class SpeedRules
{
    /// <summary>The players.</summary>
    public const int Players = 2;

    /// <summary>The cards in a hand.</summary>
    public const int HandSize = 5;

    /// <summary>The cards in the deck.</summary>
    public const int DeckSize = 52;

    /// <summary>The time between both players calling and the cards turning up.</summary>
    public static readonly TimeSpan Countdown = TimeSpan.FromSeconds(3);
}

/// <summary>
/// The rules of a game, from its options: the cards dealt to each player (the hand and the draw pile; the cards left make
/// the two side piles), and whether a player draws from their draw pile by tapping it (else the hand fills up after
/// every card played).
/// </summary>
public record SpeedSettings(int PlayerCards = 15, bool DrawByHand = true)
{
    /// <summary>The cards in each side pile, with the one that starts a centre pile.</summary>
    public int SidePile => (SpeedRules.DeckSize - SpeedRules.Players * PlayerCards) / SpeedRules.Players;
}

/// <summary>
/// The options of Speed.
/// </summary>
public static class SpeedOptions
{
    /// <summary>The key of the option for the cards dealt.</summary>
    public const string Deal = "deal";

    /// <summary>The key of the option for how the hand fills up.</summary>
    public const string Drawing = "drawing";

    private const string Fifteen = "15";
    private const string Twenty = "20";
    private const string ByHand = "ByHand";
    private const string Automatic = "Automatic";

    /// <summary>
    /// All options, in the order they are shown.
    /// </summary>
    public static IReadOnlyList<GameOption> All { get; } =
    [
        .. MatchOptions.All(endless: false, MatchOptions.OneGame, points: true),
        new GameOption(
            Deal,
            "Deal",
            [
                new GameOptionChoice(Fifteen, "15 cards each, side piles of 11",
                    "Each player gets a hand of 5 and a draw pile of 10, and the two side piles have 11 cards each"),
                new GameOptionChoice(Twenty, "20 cards each, side piles of 6",
                    "Each player gets a hand of 5 and a draw pile of 15, and the two side piles have 6 cards each"),
            ],
            Fifteen),
        new GameOption(
            Drawing,
            "Drawing",
            [
                new GameOptionChoice(ByHand, "You draw from your draw pile",
                    "Tap your draw pile to draw a card when your hand has fewer than 5"),
                new GameOptionChoice(Automatic, "Cards are drawn for you", "The hand fills up to 5 after every card played"),
            ],
            ByHand),
    ];

    /// <summary>
    /// The rules the chosen options make.
    /// </summary>
    public static SpeedSettings SettingsFrom(IReadOnlyDictionary<string, string> options) => new(
        options.GetValueOrDefault(Deal) == Twenty ? 20 : 15,
        options.GetValueOrDefault(Drawing) != Automatic);
}
