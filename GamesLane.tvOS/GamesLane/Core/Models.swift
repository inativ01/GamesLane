import Foundation

/// What the TV shows (`TvStatus` on the server): its pairing code and when it expires, the users paired with it, and
/// the user whose games it shows, or nil.
struct TvStatus: Decodable, Equatable {
    let code: String
    let codeExpiresAt: Date
    let pairedWith: [String]
    let viewer: TvViewer?
}

/// The user whose games the TV shows: their name, icon (an emoji, or a picture's address starting with `/`), language,
/// the session they have open and its game, or nil, and the style of their cards in it (`New`, `Classic` or `Tiles`) and card colors (`Four`
/// or `BlackRed`), which the TV draws the cards with (`CardLook`).
struct TvViewer: Decodable, Equatable {
    let name: String
    let icon: String
    let language: String
    let sessionId: String?
    let gameType: String?
    var cards: String?
    var cardColors: String?
}

/// A seat of a session: its holder's player ID, name, icon and connection (`Present`, `Reconnecting` or `Away`).
struct SeatInfo: Decodable, Equatable {
    let playerId: String
    let name: String
    let icon: String
    let status: String
}

/// A moment of a game worth a quick banner (`GameMoment` on the server): its key within the game, its English text (with
/// `{name}` for the names of `seats` and the other placeholders for `values`), and the sound everyone hears ("Fanfare" or
/// "OhOh"), if any; the sounds of the players it cheers or disappoints are not for a TV.
struct GameMoment: Decodable, Equatable {
    let key: String
    let text: String
    let seats: [Int]
    let values: [String: Int]
    let everyone: String?
}

/// A finished game's result (`GameResult` on the server): its places, best first (rank, seats and score, if any), or for
/// a cooperative game, whether the crew won.
struct GameResult: Decodable, Equatable {
    struct Place: Decodable, Equatable {
        let place: Int
        let seats: [Int]
        let score: Int?
    }

    let places: [Place]
    let crewWon: Bool?

    /// Whether every side shares first place.
    var isDraw: Bool { places.count > 1 && places.allSatisfy { $0.place == 1 } }
}

/// The public session state (see "Session state" in the developer guide), without the game's own state, which is read
/// separately (`TvGame`).
struct SessionState: Decodable, Equatable {
    let sessionId: String
    let gameType: String
    let phase: String
    let minSeats: Int
    let maxSeats: Int
    let seats: [SeatInfo?]
    let gameNumber: Int
    let isPublic: Bool
    let hostPlayerId: String?
    let notice: String?
    let seatNames: [String]?
    var moments: [GameMoment]?
    var result: GameResult?

    var inLobby: Bool { phase == "Lobby" }

    /// The seat's holder's name, or nil for an empty seat.
    func name(_ seat: Int) -> String? {
        seat >= 0 && seat < seats.count ? seats[seat]?.name : nil
    }

    func seat(_ seat: Int) -> SeatInfo? {
        seat >= 0 && seat < seats.count ? seats[seat] : nil
    }

    /// The names of `seats`, joined with "and".
    func names(_ seats: [Int], _ texts: Texts) -> String {
        seats.map { name($0) ?? texts.t("Empty seat") }.joined(separator: texts.t(" and "))
    }
}

/// The game's own state in a session state, as `T`.
struct GameEnvelope<T: Decodable>: Decodable {
    let game: T?
}

/// The answer to `EnterSession`; the TV only reads the state.
struct SessionEntry<State: Decodable>: Decodable {
    let state: State
}

/// The games, by the server's `GameType`: their English names (keys of the translations) and their pictures
/// (`wwwroot/images/games/<name>.svg`, in the asset catalog's Games folder).
enum Games {
    static let names: [String: String] = [
        "WolfAndSheep": "Wolf and Sheep",
        "Mancala": "Mancala",
        "NineMensMorris": "Nine Men's Morris",
        "TicTacToe": "Tic-tac-toe",
        "PokerHeist": "Poker Heist",
        "Backgammon": "Backgammon",
        "RichManPoorMan": "Rich Man, Poor Man",
        "FiveDice": "5 Dice",
        "FinalCard": "Final Card",
        "Yaniv": "Yaniv",
        "Hearts": "Hearts",
        "Spades": "Spades",
        "Dominoes": "Dominoes",
        "TileRummy": "Tile Rummy",
        "ClassicRummy": "Classic Rummy",
        "Spit": "Spit",
        "Speed": "Speed",
        "Canasta": "Canasta",
    ]

    static let pictures: [String: String] = [
        "WolfAndSheep": "wolf-and-sheep",
        "Mancala": "mancala",
        "NineMensMorris": "nine-mens-morris",
        "TicTacToe": "tictactoe",
        "PokerHeist": "poker-heist",
        "Backgammon": "backgammon",
        "RichManPoorMan": "rich-man-poor-man",
        "FiveDice": "five-dice",
        "FinalCard": "final-card",
        "Yaniv": "yaniv",
        "Hearts": "hearts",
        "Spades": "spades",
        "Dominoes": "dominoes",
        "TileRummy": "tile-rummy",
        "ClassicRummy": "classic-rummy",
        "Spit": "spit",
        "Speed": "speed",
        "Canasta": "canasta",
    ]
}
