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
/// the session they have open and its game, or nil, and their card style (`New` or `Classic`) and card colors (`Four`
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

    var inLobby: Bool { phase == "Lobby" }

    /// The seat's holder's name, or nil for an empty seat.
    func name(_ seat: Int) -> String? {
        seat >= 0 && seat < seats.count ? seats[seat]?.name : nil
    }

    func seat(_ seat: Int) -> SeatInfo? {
        seat >= 0 && seat < seats.count ? seats[seat] : nil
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
        "Rummy": "Rummy",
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
        "Rummy": "rummy",
        "Spit": "spit",
        "Speed": "speed",
        "Canasta": "canasta",
    ]
}
