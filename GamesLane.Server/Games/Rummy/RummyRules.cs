namespace GamesLane.Server.Games.Rummy;

/// <summary>
/// The kind of Rummy game.
/// </summary>
public enum RummyStyle
{
    /// <summary>
    /// The tile game's rules with cards: two decks, the table can be rearranged, and a turn either plays cards or draws
    /// one. There is no discard pile.
    /// </summary>
    Tile,

    /// <summary>
    /// Traditional Rummy: one deck; draw from the deck or take the discard pile's top card, lay down sets and add to the
    /// sets on the table, then discard a card.
    /// </summary>
    Classic,
}

/// <summary>
/// What a Rummy game is waiting for.
/// </summary>
public enum RummyPhase
{
    /// <summary>The player whose turn it is draws, changes the table, and ends their turn (or discards).</summary>
    Playing,

    /// <summary>A round has ended; the next one can be dealt.</summary>
    RoundOver,

    /// <summary>The game has ended.</summary>
    GameOver,
}

/// <summary>
/// How a turn ended.
/// </summary>
public enum RummyActionKind
{
    /// <summary>The player played cards from their hand (Tile style), or went out without discarding (Classic).</summary>
    Played,

    /// <summary>The player drew a card, ending their turn (Tile style).</summary>
    Drew,

    /// <summary>The player passed (Tile style, the deck is empty).</summary>
    Passed,

    /// <summary>The player discarded a card, ending their turn (Classic).</summary>
    Discarded,

    /// <summary>
    /// The turn timer ran out: the player's last valid play this turn was kept, or without one the table went back as it
    /// was and they took a card; in Classic, a player who had drawn then discarded the card they drew, or their highest
    /// card.
    /// </summary>
    TimedOut,

    /// <summary>The player was absent, and the others skipped their turn (no longer possible; kept for saved games).</summary>
    Skipped,
}

/// <summary>
/// The last turn: who, how it ended, how many cards were played (or drawn, for <see cref="RummyActionKind.Drew"/>), the
/// card discarded, and the cards taken when the turn timed out (<see cref="Drawn"/>).
/// </summary>
public record RummyAction(int Player, RummyActionKind Kind, int Cards = 0, RummyCard? Discard = null, int Drawn = 0);

/// <summary>
/// The end of round <see cref="Round"/>: the player who went out (null when nobody could: the cards ran out), each
/// player's cards left and what they count for, the points each gained (negative for a loss), and each score after the
/// round.
/// </summary>
public record RummyRoundResult(int Round, int? Winner, bool Blocked, RummyCard[][] Hands, int[] Penalties, int[] Points, int[] Scores);

/// <summary>
/// The rules of a game, from its options: the style; the cards dealt to each player (null for the style's); the jokers;
/// the points a player's first play must be worth (0 for none), and whether it must include a run; what the cards count
/// for; the score that ends the game (null for a single round); the seconds of a turn (0 for no timer); whether an ace
/// can also be high (after a king); whether a turn lays down at most one new set (Classic); whether the discard pile is
/// shuffled when the deck runs out (Classic); and whether a set holding a joker stays as it is, a joker leaving it only
/// for the tile it stands for (Tile style).
/// </summary>
public record RummyRules(
    RummyStyle Style = RummyStyle.Tile,
    int? HandSize = null,
    int Jokers = 2,
    int Opening = 30,
    RummyValues Values = RummyValues.Tile,
    int? Target = 100,
    int TurnSeconds = 120,
    bool OpeningRequiresRun = false,
    bool AceHigh = false,
    bool OneMeldPerTurn = true,
    bool ShuffleDiscards = false,
    bool FixedJokers = true)
{
    /// <summary>The fewest players.</summary>
    public const int MinPlayers = 2;

    /// <summary>The most players of any style.</summary>
    public const int MostPlayers = 6;

    /// <summary>The rules of a style when no other option is chosen.</summary>
    public static RummyRules For(RummyStyle style) => style == RummyStyle.Tile
        ? new RummyRules()
        : new RummyRules(RummyStyle.Classic, Jokers: 0, Opening: 0, Values: RummyValues.Classic, TurnSeconds: 0);

    /// <summary>The 52-card decks used: two in Tile style, one in Classic.</summary>
    public int Decks => Style == RummyStyle.Tile ? 2 : 1;

    /// <summary>Whether the game has a discard pile (Classic).</summary>
    public bool HasDiscard => Style == RummyStyle.Classic;

    /// <summary>The cards dealt to each of <paramref name="players"/> players.</summary>
    public int HandSizeFor(int players) => HandSize ?? (Style == RummyStyle.Tile ? 14 : players == 2 ? 10 : players <= 4 ? 7 : 6);

    /// <summary>
    /// The most players: 4 in Tile style, 6 in Classic, and only as many as the cards can be dealt to, with some left
    /// to draw.
    /// </summary>
    public int MaxPlayers
    {
        get
        {
            var most = Style == RummyStyle.Tile ? 4 : MostPlayers;
            var cards = Decks * 52 + Jokers;
            while (most > MinPlayers && most * HandSizeFor(most) > cards - 2)
            {
                most--;
            }

            return most;
        }
    }
}

/// <summary>
/// The options of Rummy. The first is the style; several others have each style's own default (see
/// <see cref="RummyRules.For"/>), which a page sets when the style changes.
/// </summary>
public static class RummyOptions
{
    /// <summary>The key of the style option.</summary>
    public const string Style = "style";

    /// <summary>The key of the option for what the cards look like (Tile style; Classic always has playing cards).</summary>
    public const string Look = "look";

    /// <summary>The look option's value for tiles, the Tile style's default.</summary>
    public const string Tiles = "Tiles";

    /// <summary>The look option's value for playing cards, the only look in Classic.</summary>
    public const string PlayingCards = "Cards";

    /// <summary>The key of the cards per player option.</summary>
    public const string Cards = "cards";

    /// <summary>The key of the jokers option.</summary>
    public const string Jokers = "jokers";

    /// <summary>The key of the first play option.</summary>
    public const string Opening = "opening";

    /// <summary>The key of the first meld's run requirement option.</summary>
    public const string OpeningRun = "openingRun";

    /// <summary>
    /// The key of the face cards option: what J, Q, K and an ace count for, and how a tile shows them (letters for
    /// <see cref="RummyValues.Classic"/>, numbers for <see cref="RummyValues.Tile"/>).
    /// </summary>
    public const string Values = "values";

    /// <summary>The key of the game end option.</summary>
    public const string End = "end";

    /// <summary>The key of the turn timer option.</summary>
    public const string Timer = "timer";

    /// <summary>The key of the ace option.</summary>
    public const string Ace = "ace";

    /// <summary>The key of the melds per turn option.</summary>
    public const string Melds = "melds";

    /// <summary>The key of the option for when the deck runs out.</summary>
    public const string Deck = "deck";

    /// <summary>The key of the jokers on the table option.</summary>
    public const string TableJokers = "tableJokers";

    /// <summary>The cards per player option's value for the number the style deals to that many players.</summary>
    public const string PerPlayers = "players";

    /// <summary>The game end option's value for a single round.</summary>
    public const string OneRound = "round";

    private const string TimerHint = "When time runs out, your last valid play is kept; without one, the table goes back as it was and you take a card. In Classic, after drawing you discard the card you drew, or your highest card";

    private static GameOptionDefaultBy ClassicDefault(string value) =>
        new(Style, new Dictionary<string, string> { [nameof(RummyStyle.Classic)] = value });

    /// <summary>
    /// All options, in the order they are shown.
    /// </summary>
    public static IReadOnlyList<GameOption> All { get; } =
    [
        new GameOption(
            Style,
            "Style",
            [
                new GameOptionChoice(nameof(RummyStyle.Tile), "Tile style",
                    "Two decks. Rearrange the sets on the table as you like; play cards or draw one. 2–4 players"),
                new GameOptionChoice(nameof(RummyStyle.Classic), "Classic",
                    "One deck. Draw from the deck or the discard pile, lay down sets and add to them, then discard. 2–6 players"),
            ],
            nameof(RummyStyle.Tile)),
        new GameOption(
            Look,
            "Play with",
            [
                new GameOptionChoice(Tiles, "Tiles", "Big numbers and letters in four colors"),
                new GameOptionChoice(PlayingCards, "Playing cards", "Cards in each player's own card style"),
            ],
            Tiles,
            ShownWhen: new GameOptionCondition(Style, nameof(RummyStyle.Tile)),
            DefaultBy: ClassicDefault(PlayingCards)),
        new GameOption(
            Cards,
            "Cards per player",
            [
                new GameOptionChoice(PerPlayers, "By number of players", "10 with 2 players, 7 with 3 or 4, 6 with 5 or 6"),
                .. new[] { 6, 7, 10, 14 }.Select(n => new GameOptionChoice(n.ToString(), $"{n} cards")),
            ],
            "14",
            DefaultBy: ClassicDefault(PerPlayers)),
        new GameOption(
            Jokers,
            "Jokers",
            [.. new[] { 0, 2, 4 }.Select(n => new GameOptionChoice(n.ToString(), $"{n} jokers"))],
            "2",
            DefaultBy: ClassicDefault("0")),
        new GameOption(
            Opening,
            "First play",
            [
                new GameOptionChoice("30", "30 points", "Each player's first play must add up to 30 points or more, from their own cards"),
                new GameOptionChoice("50", "50 points", "Each player's first play must add up to 50 points or more, from their own cards"),
                new GameOptionChoice("0", "Any", "Players may play any set at any time"),
            ],
            "30",
            DefaultBy: ClassicDefault("0")),
        new GameOption(
            OpeningRun,
            "First meld",
            [
                new GameOptionChoice("any", "Any sets"),
                new GameOptionChoice("run", "At least one run", "Your first play must include a run"),
            ],
            "any"),
        new GameOption(
            Values,
            "Face cards",
            [
                new GameOptionChoice(nameof(RummyValues.Classic), "Letters (J, Q, K = 10)", "J, Q and K count 10, an ace 1 (11 after a king, when aces can be high); a joker left in a hand 25"),
                new GameOptionChoice(nameof(RummyValues.Tile), "Numbers (11, 12, 13)", "J, Q and K count 11, 12 and 13, an ace 1 (14 after a king, when aces can be high), and tiles show these numbers; a joker left in a hand 30"),
            ],
            nameof(RummyValues.Tile),
            DefaultBy: ClassicDefault(nameof(RummyValues.Classic))),
        new GameOption(
            Ace,
            "Can an ace be high",
            [
                new GameOptionChoice("Low", "No, only low", "A-2-3 is a run, Q-K-A is not"),
                new GameOptionChoice("High", "Yes, also after a king", "Both A-2-3 and Q-K-A are runs"),
            ],
            "Low"),
        new GameOption(
            Melds,
            "How many new sets in a turn",
            [
                new GameOptionChoice("One", "One", "You can lay down one new set a turn, and add cards to sets on the table without limit"),
                new GameOptionChoice("Any", "Any number", "You can lay down as many new sets as you like"),
            ],
            "One",
            ShownWhen: new GameOptionCondition(Style, nameof(RummyStyle.Classic))),
        new GameOption(
            Deck,
            "When the deck runs out",
            [
                new GameOptionChoice("TurnOver", "Turn over the discard pile", "The discard pile, but its top card, becomes the new deck in the same order"),
                new GameOptionChoice("Shuffle", "Shuffle the discard pile", "The discard pile, but its top card, is shuffled into a new deck"),
            ],
            "TurnOver",
            ShownWhen: new GameOptionCondition(Style, nameof(RummyStyle.Classic))),
        new GameOption(
            TableJokers,
            "Jokers on the table",
            [
                new GameOptionChoice("Fixed", "Stay in their set", "Cards can be added to a set with a joker but not taken out; a joker leaves only for the card it stands for, from your hand"),
                new GameOptionChoice("Free", "Move freely", "Sets with a joker can be rearranged like any other"),
            ],
            "Fixed",
            ShownWhen: new GameOptionCondition(Style, nameof(RummyStyle.Tile))),
        new GameOption(
            End,
            "Game end",
            [
                new GameOptionChoice(OneRound, "One round", "The first to go out wins the game"),
                .. new[] { 50, 100, 200 }.Select(n => new GameOptionChoice(n.ToString(), $"{n} points")),
            ],
            "100"),
        new GameOption(
            Timer,
            "Turn timer",
            [
                new GameOptionChoice("60", "1 minute", TimerHint),
                new GameOptionChoice("120", "2 minutes", TimerHint),
                new GameOptionChoice("180", "3 minutes", TimerHint),
                new GameOptionChoice("0", "Off"),
            ],
            "120",
            DefaultBy: ClassicDefault("0")),
    ];

    /// <summary>
    /// Whether the cards are shown as tiles: in Tile style, the look option (tiles in a game saved without it); never in
    /// Classic.
    /// </summary>
    public static bool ShowsTiles(IReadOnlyDictionary<string, string> options) =>
        options.GetValueOrDefault(Style) != nameof(RummyStyle.Classic) && options.GetValueOrDefault(Look, Tiles) == Tiles;

    /// <summary>
    /// The rules for the chosen options (as kept by the session, with every option present and valid): the style's
    /// rules, with each option that does not follow the style.
    /// </summary>
    public static RummyRules RulesFrom(IReadOnlyDictionary<string, string> options)
    {
        var style = Enum.TryParse<RummyStyle>(options.GetValueOrDefault(Style), out var chosen) ? chosen : RummyStyle.Tile;
        var rules = RummyRules.For(style);
        int? Number(string key) => int.TryParse(options.GetValueOrDefault(key), out var n) ? n : null;
        var end = options.GetValueOrDefault(End);
        return rules with
        {
            HandSize = Number(Cards) ?? rules.HandSize,
            Jokers = Number(Jokers) ?? rules.Jokers,
            Opening = Number(Opening) ?? rules.Opening,
            OpeningRequiresRun = options.GetValueOrDefault(OpeningRun) == "run",
            Values = Enum.TryParse<RummyValues>(options.GetValueOrDefault(Values), out var values) ? values : rules.Values,
            Target = end == OneRound ? null : Number(End) ?? rules.Target,
            TurnSeconds = Number(Timer) ?? rules.TurnSeconds,
            AceHigh = options.GetValueOrDefault(Ace) == "High",
            OneMeldPerTurn = options.GetValueOrDefault(Melds) != "Any",
            ShuffleDiscards = options.GetValueOrDefault(Deck) == "Shuffle",
            FixedJokers = options.GetValueOrDefault(TableJokers) != "Free",
        };
    }
}
