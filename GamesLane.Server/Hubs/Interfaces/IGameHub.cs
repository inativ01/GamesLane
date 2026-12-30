using GamesLane.Server.Games.FinalCard;
using GamesLane.Server.Games.FiveDice;
using GamesLane.Server.Moderation;
using GamesLane.Server.Sessions;
using GamesLane.Server.Tv;

namespace GamesLane.Server.Hubs;

/// <summary>
/// Methods clients can call on the game hub.
/// </summary>
public interface IGameHub
{
    /// <summary>
    /// Opens a session page: subscribes to updates and, for a logged-in user, reconnects them to their seats. A logged-in
    /// user opening a private game for the first time while it is in the lobby takes the next empty seat, if there is
    /// one. Anyone with a private game's code can watch it; public games can be entered only by their seated players and
    /// watched by a TV linked to one of those players.
    /// </summary>
    Task<SessionEntry> EnterSession(string sessionId);

    /// <summary>
    /// Tells whether the caller's page is out of view (e.g. the iPhone app in the background), so the iPhone app's user
    /// is notified when their turn comes (see <see cref="Notifications.ITurnNotifier"/>).
    /// </summary>
    Task SetPageHidden(bool hidden);

    /// <summary>
    /// TVs only (the TV apps). Marks the TV open and returns its status: its pairing code, the users paired with it,
    /// and the user whose games it shows. Later changes arrive as <see cref="TvService.TvUpdated"/>; the TV calls this
    /// again when its code expires.
    /// </summary>
    Task<TvStatus> TvConnect();

    /// <summary>
    /// Saved users only. Shows the caller's games on their paired TV <paramref name="tvId"/> (Watch on TV), in
    /// <paramref name="language"/>, starting with the session <paramref name="sessionId"/> that the page has open (null
    /// on the site's other pages). Each page calls it when it connects, so the TV follows the user from page to page.
    /// Refused when the TV is not open or shows another user's games. The caller's other TVs keep showing their games.
    /// </summary>
    Task WatchOnTv(string tvId, string? sessionId, string? language);

    /// <summary>
    /// Stops showing the caller's games on their TV <paramref name="tvId"/>.
    /// </summary>
    Task StopWatchOnTv(string tvId);

    /// <summary>
    /// Saved users only: guests are refused. Creates a session and returns its code. The session starts with the
    /// creator's saved options for the game, if they have any. The creator is seated.
    /// </summary>
    Task<string> CreateSession(GameType gameType, bool isPublic);

    /// <summary>
    /// Seats the caller in a random public game of <paramref name="gameType"/> that is in its lobby, and returns its code,
    /// or null if there is none. The game starts if this fills its seats.
    /// </summary>
    Task<string?> JoinPublicGame(GameType gameType);

    /// <summary>
    /// The games in progress where the caller holds a seat but is not connected, most recently active first.
    /// </summary>
    Task<IReadOnlyList<WaitingGame>> WaitingGames();

    /// <summary>
    /// The caller's Saved games, most recently active first, and their limit; none, with a limit of 0, for guests.
    /// </summary>
    Task<SavedGameList> SavedGames();

    /// <summary>
    /// Saved users only. Adds a private game, in any state, to the caller's Saved games, whether or not they hold a seat
    /// in it. Refused when they already have their limit (<c>User.SavedGameLimit</c>) of saved games that can be opened.
    /// </summary>
    Task SaveGame(string sessionId);

    /// <summary>
    /// Saved users only. Replaces one of their saved private games with another private game.
    /// </summary>
    Task ReplaceSavedGame(string sessionId, string replacedSessionId);

    /// <summary>
    /// Removes a game from the caller's Saved games.
    /// </summary>
    Task RemoveSavedGame(string sessionId);

    /// <summary>
    /// Takes the next available seat (in the lobby, the first empty one; during a game, for a user offered a seat, the
    /// first absent seat of the game) as the logged-in user, using their display name. Not in public games, which are
    /// joined from the main screen.
    /// </summary>
    Task TakeSeat(string sessionId);

    /// <summary>
    /// Takes the empty seat <paramref name="seat"/> of a private game's lobby, as <see cref="TakeSeat"/> does (used where
    /// the seats have their own roles, <see cref="SessionState.SeatNames"/>).
    /// </summary>
    Task ChooseSeat(string sessionId, int seat);

    /// <summary>
    /// In the lobby of a private game whose seats have their own roles (<see cref="SessionState.SeatNames"/>), moves the
    /// caller from their seat <paramref name="from"/> to the empty seat <paramref name="to"/>.
    /// </summary>
    Task MoveSeat(string sessionId, int from, int to);

    /// <summary>
    /// Logged-in users offered a seat of a game in progress they watch (<see cref="SessionState.SeatOffers"/>). Takes the
    /// absent game seat <paramref name="seat"/> and continues that player's game.
    /// </summary>
    Task TakeOfferedSeat(string sessionId, int seat);

    /// <summary>
    /// Declines the caller's seat offer: they watch the game until they open it or reconnect again.
    /// </summary>
    Task DeclineSeatOffer(string sessionId);

    /// <summary>
    /// Players in the game only. Skips the turn of <paramref name="seat"/>, an absent seat the game waits for
    /// (<see cref="SessionState.WaitingSeats"/>), in a game that can skip it (<see cref="SessionState.CanSkipWaiting"/>).
    /// </summary>
    Task SkipPlayer(string sessionId, int seat);

    /// <summary>
    /// Gives up one of the caller's seats (used for Leave seat and Stand up).
    /// </summary>
    Task LeaveSeat(string sessionId, int seat);

    /// <summary>
    /// Stops receiving updates and gives up all the caller's seats (used when going back to the main screen, and by a
    /// TV moving to another game). The connection no longer counts as an observer.
    /// </summary>
    Task LeaveSession(string sessionId);

    /// <summary>
    /// Seated users only. Starts a new game for everyone seated, replacing game <paramref name="gameNumber"/>
    /// (0 before the first game). If that game has already been replaced, nothing changes.
    /// </summary>
    Task NewGame(string sessionId, int gameNumber);

    /// <summary>
    /// Saved users in the session (in a public game, its creator; guests are refused), in the lobby. Sets the game's options for the next new game;
    /// options left out get their default. In a game the user created, they are also saved as the user's options, which
    /// their new games of this type start with.
    /// </summary>
    Task SetOptions(string sessionId, Dictionary<string, string>? options);

    /// <summary>
    /// Seated users only. Ends the game in progress and takes everyone back to the session lobby,
    /// so other users can join and a new game can be started.
    /// </summary>
    Task EndGame(string sessionId);

    /// <summary>
    /// Seated users only. After a game has ended, takes everyone back to the session lobby.
    /// </summary>
    Task ReturnToLobby(string sessionId);

    /// <summary>
    /// Logged-in users who have the session open (players and watchers). Sends a chat message of 1 to
    /// <see cref="GameSession.MaxChatLength"/> characters to everyone in the session. Not in public games, which have no chat.
    /// Those who blocked the caller do not receive it, and a message with offensive words is refused.
    /// </summary>
    Task SendChatMessage(string sessionId, string text);

    /// <summary>
    /// Logged-in users (guests too). Reports another player of the session, or one of their chat messages, to the admins,
    /// and blocks the player if asked to.
    /// </summary>
    Task ReportPlayer(string sessionId, ReportRequest report);

    /// <summary>
    /// Logged-in users (guests too). Blocks another player of the session, and reports it to the admins.
    /// <paramref name="messageNumber"/> is the chat message it was done from, if any. The caller then enters the session
    /// again, to get it without the player's messages.
    /// </summary>
    Task BlockPlayer(string sessionId, string playerId, int? messageNumber);

    /// <summary>
    /// Tic-tac-toe: places the mark of <paramref name="seat"/>, which the caller must hold, in <paramref name="cell"/> (0-8).
    /// </summary>
    Task MakeMove(string sessionId, int seat, int cell);

    /// <summary>
    /// Tic-tac-toe: starts the round after <paramref name="round"/>; backgammon: the game of the
    /// match after game <paramref name="round"/>; Rich Man, Poor Man: the game after game <paramref name="round"/>; Final Card:
    /// the hand after hand <paramref name="round"/>. If it has already started, nothing changes.
    /// </summary>
    Task NextRound(string sessionId, int round);

    /// <summary>
    /// Wolf and Sheep: moves a piece from (<paramref name="fromRow"/>, <paramref name="fromColumn"/>) to
    /// (<paramref name="toRow"/>, <paramref name="toColumn"/>).
    /// </summary>
    Task MoveWolfAndSheep(string sessionId, int seat, int fromRow, int fromColumn, int toRow, int toColumn);

    /// <summary>
    /// Mancala: sows the seeds in <paramref name="pit"/>.
    /// </summary>
    Task SowMancala(string sessionId, int seat, int pit);

    /// <summary>
    /// Nine Men's Morris: places a piece at <paramref name="point"/>.
    /// </summary>
    Task PlaceNineMensMorris(string sessionId, int seat, int point);

    /// <summary>
    /// Nine Men's Morris: moves a piece from <paramref name="from"/> to <paramref name="to"/>.
    /// </summary>
    Task MoveNineMensMorris(string sessionId, int seat, int from, int to);

    /// <summary>
    /// Nine Men's Morris: removes an opponent's piece at <paramref name="point"/>.
    /// </summary>
    Task RemoveNineMensMorris(string sessionId, int seat, int point);

    /// <summary>
    /// Backgammon: <paramref name="seat"/>, which the caller must hold, rolls the dice.
    /// </summary>
    Task Roll(string sessionId, int seat);

    /// <summary>
    /// Backgammon: <paramref name="seat"/> moves a checker from <paramref name="from"/> to <paramref name="to"/>, in its
    /// own point numbering (1 to 24, 25 for the bar, 0 for off the board).
    /// </summary>
    Task MoveChecker(string sessionId, int seat, int from, int to);

    /// <summary>
    /// Backgammon: <paramref name="seat"/> takes back the last checker it moved in this turn.
    /// </summary>
    Task UndoMove(string sessionId, int seat);

    /// <summary>
    /// Backgammon: <paramref name="seat"/> ends its turn, once it has used as many dice as the rules require.
    /// </summary>
    Task EndTurn(string sessionId, int seat);

    /// <summary>
    /// Backgammon: <paramref name="seat"/> offers to double before rolling.
    /// </summary>
    Task OfferDouble(string sessionId, int seat);

    /// <summary>
    /// Backgammon: <paramref name="seat"/> takes the double; the cube doubles and it owns the cube.
    /// </summary>
    Task TakeDouble(string sessionId, int seat);

    /// <summary>
    /// Backgammon: <paramref name="seat"/> drops the double and loses the game at the cube's value.
    /// </summary>
    Task DropDouble(string sessionId, int seat);

    /// <summary>
    /// Rich Man, Poor Man: <paramref name="seat"/>, which the caller must hold, throws <paramref name="cards"/> (short
    /// text such as "10♥"), all of one number.
    /// </summary>
    Task ThrowCards(string sessionId, int seat, string[]? cards);

    /// <summary>
    /// Rich Man, Poor Man: <paramref name="seat"/>, which the caller must hold, passes its turn.
    /// </summary>
    Task Pass(string sessionId, int seat);

    /// <summary>
    /// Rich Man, Poor Man, in the exchange: <paramref name="seat"/>, which the caller must hold, gives
    /// <paramref name="cards"/> to its exchange partner. The poorer player of a pair must give its highest cards.
    /// </summary>
    Task GiveCards(string sessionId, int seat, string[]? cards);

    /// <summary>
    /// Rich Man, Poor Man, in the exchange: the logged-in caller asks to join the next game.
    /// </summary>
    Task RequestSeat(string sessionId);

    /// <summary>
    /// Rich Man, Poor Man: the caller withdraws their request to join.
    /// </summary>
    Task CancelSeatRequest(string sessionId);

    /// <summary>
    /// Rich Man, Poor Man, in the exchange: a player accepts the request of <paramref name="playerId"/>, who joins at
    /// <paramref name="place"/> (1 for #1); the cards are dealt again for the new number of players.
    /// </summary>
    Task AcceptSeat(string sessionId, string playerId, int place);

    /// <summary>
    /// Rich Man, Poor Man: a player declines the request of <paramref name="playerId"/>.
    /// </summary>
    Task DeclineSeat(string sessionId, string playerId);

    /// <summary>
    /// Poker Heist: <paramref name="seat"/> takes a chip of the current stage, from the middle or from another player.
    /// </summary>
    Task TakeChip(string sessionId, int seat, int chip);

    /// <summary>
    /// Poker Heist: <paramref name="seat"/> puts its chip of the current stage back in the middle.
    /// </summary>
    Task ReturnChip(string sessionId, int seat);

    /// <summary>
    /// Poker Heist: marks <paramref name="seat"/> ready (or not) to end the current stage, together with the caller's other
    /// seats (each user is ready once).
    /// </summary>
    Task SetReady(string sessionId, int seat, bool ready);

    /// <summary>
    /// Poker Heist, Coordinator: <paramref name="seat"/>, which the caller must hold, picks its card number
    /// <paramref name="cardIndex"/> (from 0) to pass to the next player.
    /// </summary>
    Task PassCard(string sessionId, int seat, int cardIndex);

    /// <summary>
    /// Poker Heist, Con Artist: <paramref name="seat"/>, which the caller must hold, has seen its cards (and so have the
    /// caller's other seats).
    /// </summary>
    Task ConfirmSeen(string sessionId, int seat);

    /// <summary>
    /// Poker Heist: <paramref name="seat"/>, which the caller must hold, proposes a choice for the group decision of
    /// <paramref name="card"/>: a seat and/or a value (a card value such as "9", or a hand ranking such as "Pair").
    /// </summary>
    Task Propose(string sessionId, int seat, string card, int? targetSeat, string? value);

    /// <summary>
    /// Poker Heist: <paramref name="seat"/>, which the caller must hold, agrees (or no longer agrees) to the proposal, for
    /// all the caller's seats that vote (each user votes once).
    /// </summary>
    Task Agree(string sessionId, int seat, string card, bool agree);

    /// <summary>
    /// Poker Heist, Informant: the chosen <paramref name="seat"/> secretly shows its card number <paramref name="cardIndex"/>
    /// to <paramref name="toSeat"/>.
    /// </summary>
    Task ShowCard(string sessionId, int seat, int cardIndex, int toSeat);

    /// <summary>
    /// Poker Heist, Hacker and Jack: the chosen <paramref name="seat"/> discards its card number <paramref name="cardIndex"/>.
    /// </summary>
    Task DiscardCard(string sessionId, int seat, int cardIndex);

    /// <summary>
    /// Poker Heist, with jokers: <paramref name="seat"/>, which the caller must hold, picks card <paramref name="index"/>
    /// (0 or 1) of the two offered for its joker; picking an offered joker swaps it for two more cards.
    /// </summary>
    Task ChooseJokerCard(string sessionId, int seat, int index);

    /// <summary>
    /// Poker Heist, Motion Detector and Laser Tripwires: <paramref name="seat"/>, which the caller must hold, confirms it
    /// got new pocket cards.
    /// </summary>
    Task ConfirmRedraw(string sessionId, int seat);

    /// <summary>
    /// FiveDice: <paramref name="seat"/>, which the caller must hold, rolls the dice that are not held (all five on the
    /// turn's first roll), up to three times per turn.
    /// </summary>
    Task RollDice(string sessionId, int seat);

    /// <summary>
    /// FiveDice: <paramref name="seat"/>, which the caller must hold, holds (or releases) die <paramref name="die"/>
    /// (0 to 4) between rolls.
    /// </summary>
    Task HoldDie(string sessionId, int seat, int die, bool held);

    /// <summary>
    /// FiveDice: <paramref name="seat"/>, which the caller must hold, scores the dice in <paramref name="category"/>,
    /// which ends its turn.
    /// </summary>
    Task Score(string sessionId, int seat, FiveDiceCategory category);

    /// <summary>
    /// Final Card: <paramref name="seat"/>, which the caller must hold, plays <paramref name="card"/> (short text such as "R7",
    /// "GS", "B+2", "W", "W+4", or in Israeli Style "R+", "R*", "W*", "WC", "W+3" or "W+3X"), choosing
    /// <paramref name="color"/> for a Change Color, a Change Color +4, or a Transparent Star after a Crown. In Israeli Style, any
    /// seat can play a +3 Breaker on a +3 nobody has answered yet, in or out of turn.
    /// </summary>
    Task PlayCard(string sessionId, int seat, string? card, FinalCardColor? color);

    /// <summary>
    /// Final Card: <paramref name="seat"/>, which the caller must hold, draws its penalty cards (at any time during a hand), or
    /// else on its turn the cards stacked for it, or a card (or, with the option, cards until it can play). If it can play
    /// the card drawn, it plays or keeps it; otherwise its turn ends. In Israeli Style the card drawn is never played on
    /// that turn, and drawing on a +3 gives the seat 3 cards and every other seat but the one of the +3 3 penalty cards.
    /// </summary>
    Task DrawCard(string sessionId, int seat);

    /// <summary>
    /// Final Card, Israeli Style: <paramref name="seat"/>, which the caller must hold and whose turn it is, closes its Star:
    /// the action of the Star's last card is carried out.
    /// </summary>
    Task CloseStar(string sessionId, int seat);

    /// <summary>
    /// Final Card: <paramref name="seat"/>, which the caller must hold, keeps the card it drew, which ends its turn.
    /// </summary>
    Task PassAfterDraw(string sessionId, int seat);

    /// <summary>
    /// Final Card, with the challenge option: <paramref name="seat"/>, which the caller must hold and whose turn it is,
    /// challenges the Change Color +4 played on it. If its player held a card of the color that was to play, they have the
    /// cards as penalty cards instead; otherwise <paramref name="seat"/> has them and 2 more, and misses its turn.
    /// </summary>
    Task Challenge(string sessionId, int seat);

    /// <summary>
    /// Final Card: <paramref name="seat"/>, which the caller must hold, calls Final Card, at any time during a hand: it protects
    /// the seat on its final card (or on its turn before playing its second to last), and every other seat holding one card
    /// unprotected has 2 penalty cards to draw (4 in Israeli Style).
    /// </summary>
    Task CallFinalCard(string sessionId, int seat);

    /// <summary>
    /// Yaniv: <paramref name="seat"/>, which the caller must hold, discards <paramref name="cards"/> (short text such as
    /// "10♥" or "JOKER": one card, 2 to 4 of the same value, or 3 or more in a row of one suit; a joker stands for a card in a
    /// straight, and in the others only with the jokers option) and takes the open pile's
    /// top card (<paramref name="takeOpen"/>) or a card from the closed pile.
    /// </summary>
    Task Discard(string sessionId, int seat, string[]? cards, bool takeOpen);

    /// <summary>
    /// Yaniv: <paramref name="seat"/>, which the caller must hold, calls Yaniv on its turn with a hand score within the call limit option (5 or 7).
    /// </summary>
    Task CallYaniv(string sessionId, int seat);

    /// <summary>
    /// Yaniv: <paramref name="seat"/>, which the caller must hold, passes its last turn after a Yaniv call (with the last turns option), keeping its hand.
    /// </summary>
    Task PassLastTurn(string sessionId, int seat);

    /// <summary>
    /// Trick-taking games: <paramref name="seat"/>, which the caller must hold, plays <paramref name="card"/> (short text
    /// such as "10♥") to the trick on its turn, following the suit led if it can.
    /// </summary>
    Task PlayTrickCard(string sessionId, int seat, string? card);

    /// <summary>
    /// Hearts: <paramref name="seat"/>, which the caller must hold, passes <paramref name="cards"/> (3 of its cards, short
    /// text such as "Q♠") before the hand's play. Once every seat has, each gets the cards passed to it.
    /// </summary>
    Task PassCards(string sessionId, int seat, string[]? cards);

    /// <summary>
    /// Hearts: <paramref name="seat"/>, which the caller must hold and which shot the moon, chooses how it scores: 26 for
    /// every other seat (<paramref name="addToOthers"/>), or 26 off its own score.
    /// </summary>
    Task ChooseMoonScore(string sessionId, int seat, bool addToOthers);

    /// <summary>

    /// Spades, while bidding with Blind Nil: <paramref name="seat"/>, which the caller must hold, looks at its cards, so it
    /// can no longer bid Blind Nil.
    /// </summary>
    Task LookAtCards(string sessionId, int seat);

    /// <summary>
    /// Spades: <paramref name="seat"/>, which the caller must hold and whose turn it is to bid, bids
    /// <paramref name="tricks"/> (1 to 13, or 0 for Nil with the option), <paramref name="blind"/> for Blind Nil.
    /// </summary>
    Task Bid(string sessionId, int seat, int tricks, bool blind);

    /// <summary>
    /// Spades, while exchanging after a Blind Nil: <paramref name="seat"/>, which the caller must hold, gives its partner
    /// <paramref name="cards"/> (2 of its cards, short text such as "Q♠"; none for a Blind Nil bidder who keeps its cards).
    /// </summary>
    Task ExchangeCards(string sessionId, int seat, string[]? cards);

    /// <summary>
    /// Dominoes: <paramref name="seat"/>, which the caller must hold, plays <paramref name="tile"/> (short text such as
    /// "3-5") on its turn: at the left end (<paramref name="target"/> 0), right end (1), north arm (2) or south arm (3).
    /// </summary>
    Task PlayTile(string sessionId, int seat, string? tile, int target);

    /// <summary>
    /// Dominoes: <paramref name="seat"/>, which the caller must hold and which cannot play, draws a tile from the boneyard.
    /// </summary>
    Task DrawTile(string sessionId, int seat);

    /// <summary>
    /// Dominoes: <paramref name="seat"/>, which the caller must hold and which cannot play or draw, passes.
    /// </summary>
    Task PassTurn(string sessionId, int seat);

    /// <summary>
    /// Rummy: <paramref name="seat"/>, which the caller must hold, moves <paramref name="card"/> (short text such as
    /// "7♥#2" or "JOKER#1": the card and its copy) on its turn, from its hand or the table, to the set at index
    /// <paramref name="target"/> on the table, to a new set (-1), or back to its hand (-2, only a card it played this
    /// turn).
    /// </summary>
    Task MoveRummyCard(string sessionId, int seat, string? card, int target);

    /// <summary>
    /// Rummy: <paramref name="seat"/>, which the caller must hold, undoes its last change this turn.
    /// </summary>
    Task UndoRummyMove(string sessionId, int seat);

    /// <summary>
    /// Rummy: <paramref name="seat"/>, which the caller must hold, puts the table and its hand back as they were when its
    /// turn started (in Classic, after drawing).
    /// </summary>
    Task ResetRummyTurn(string sessionId, int seat);

    /// <summary>
    /// Rummy: <paramref name="seat"/>, which the caller must hold, draws a card: in Tile style, with no changes this
    /// turn, ending its turn (or passes when the deck is empty); in Classic, from the deck or
    /// (<paramref name="fromDiscard"/>) the discard pile's top card, at the start of its turn.
    /// </summary>
    Task DrawRummyCard(string sessionId, int seat, bool fromDiscard);

    /// <summary>
    /// Rummy, Classic: <paramref name="seat"/>, which the caller must hold and which has drawn, discards
    /// <paramref name="card"/>, ending its turn with the table as it changed it.
    /// </summary>
    Task DiscardRummyCard(string sessionId, int seat, string? card);

    /// <summary>
    /// Rummy: <paramref name="seat"/>, which the caller must hold, ends its turn with the table as it changed it (in
    /// Classic, only by playing its last card).
    /// </summary>
    Task EndRummyTurn(string sessionId, int seat);

    /// <summary>
    /// Canasta: <paramref name="seat"/> draws from the stock.
    /// </summary>
    Task DrawCanastaCard(string sessionId, int seat);

    /// <summary>
    /// Canasta: <paramref name="seat"/> starts taking the discard pile: its top card goes into the hand and the rest
    /// waits face down until the top card is melded.
    /// </summary>
    Task TakeCanastaDiscard(string sessionId, int seat);

    /// <summary>
    /// Canasta: <paramref name="seat"/> gives up taking the discard pile, putting back the hand, the melds and the pile.
    /// </summary>
    Task UndoCanastaTakingDiscard(string sessionId, int seat);

    /// <summary>
    /// Canasta: <paramref name="seat"/> melds <paramref name="cards"/> as the chosen rank.
    /// </summary>
    Task MeldCanastaCards(string sessionId, int seat, int rank, string[]? cards);

    /// <summary>
    /// Canasta: <paramref name="seat"/> melds cards of multiple ranks; <paramref name="wildRanks"/> gives, for each wild
    /// card in <paramref name="cards"/> in order, the rank of the meld it joins.
    /// </summary>
    Task MeldCanastaMultiple(string sessionId, int seat, string[]? cards, int[]? wildRanks);

    /// <summary>
    /// Canasta: <paramref name="seat"/> discards <paramref name="card"/> to end its turn.
    /// </summary>
    Task DiscardCanastaCard(string sessionId, int seat, string? card);

    /// <summary>
    /// Canasta: <paramref name="seat"/> plays <paramref name="card"/> as a red three and draws a replacement.
    /// </summary>
    Task PlayCanastaRedThree(string sessionId, int seat, string? card);

    /// <summary>
    /// Canasta: <paramref name="seat"/> plays all red threes, including replacements.
    /// </summary>
    Task PlayCanastaRedThrees(string sessionId, int seat);

    /// <summary>
    /// Modern American Canasta: <paramref name="seat"/> goes out at once with a special hand (a straight, seven pairs or
    /// garbage) before its team has melded.
    /// </summary>
    Task DeclareCanastaSpecialHand(string sessionId, int seat);

    /// <summary>
    /// Four-player Canasta: <paramref name="seat"/> asks its partner for permission to go out.
    /// </summary>
    Task AskCanastaPartnerToGoOut(string sessionId, int seat);

    /// <summary>
    /// Four-player Canasta: <paramref name="seat"/> approves or declines its partner's request to go out.
    /// </summary>
    Task AnswerCanastaGoOut(string sessionId, int seat, bool approve);

    /// <summary>
    /// Spit: <paramref name="seat"/>, which the caller must hold, calls Spit: to start the deal, or once neither player
    /// can play (refused while a card can still be played). Once both seats have called, the cards turn up after a
    /// countdown of 3 seconds.
    /// </summary>
    Task CallSpit(string sessionId, int seat);

    /// <summary>
    /// Spit: <paramref name="seat"/>, which the caller must hold, plays <paramref name="card"/> (short text such as "10♥",
    /// the top card of one of its stock piles) on centre pile <paramref name="pile"/> (0 or 1): one rank above or below
    /// its top card, the ace on the king or the two.
    /// </summary>
    Task PlaySpitCard(string sessionId, int seat, string? card, int pile);

    /// <summary>
    /// Spit: <paramref name="seat"/>, which the caller must hold, moves the top card of its stock pile
    /// <paramref name="from"/> to its stock pile <paramref name="to"/> (0 to 4), which is empty or has a card of the same
    /// rank on top.
    /// </summary>
    Task MoveSpitCard(string sessionId, int seat, int from, int to);

    /// <summary>
    /// Spit: <paramref name="seat"/>, which the caller must hold, turns face up the face-down card on top of its stock
    /// pile <paramref name="pile"/> (0 to 4), so it can be played or moved.
    /// </summary>
    Task TurnUpSpitCard(string sessionId, int seat, int pile);

    /// <summary>
    /// Spit, at the end of a deal: <paramref name="seat"/>, the one that chooses, takes centre pile <paramref name="pile"/>;
    /// the other seat takes the other one, and the next deal is laid out.
    /// </summary>
    Task TakeSpitPile(string sessionId, int seat, int pile);

    /// <summary>
    /// Speed: <paramref name="seat"/>, which the caller must hold, calls Flip: to start, or once neither player can play
    /// (refused while a card can still be played or drawn). Once both seats have called, a card turns up on each centre pile after
    /// a countdown of 3 seconds.
    /// </summary>
    Task CallSpeed(string sessionId, int seat);

    /// <summary>
    /// Speed: <paramref name="seat"/>, which the caller must hold, plays <paramref name="card"/> (short text such as "10♥")
    /// from its hand on centre pile <paramref name="pile"/> (0 or 1): one rank above or below its top card, the ace on the
    /// king or the two. When cards are drawn for the players, the hand then fills up to 5 from the draw pile.
    /// </summary>
    Task PlaySpeedCard(string sessionId, int seat, string? card, int pile);

    /// <summary>
    /// Speed, when players draw by hand: <paramref name="seat"/>, which the caller must hold, draws the top card of its
    /// draw pile into its hand, which must have fewer than 5 cards.
    /// </summary>
    Task DrawSpeedCard(string sessionId, int seat);

    /// <summary>
    /// Poker Heist: reveals the next hand, if <paramref name="revealed"/> hands have been revealed so far.
    /// </summary>
    Task RevealNext(string sessionId, int revealed);

    /// <summary>
    /// Poker Heist: deals the heist after <paramref name="heist"/>, once its hands are revealed.
    /// </summary>
    Task NextHeist(string sessionId, int heist);
}
