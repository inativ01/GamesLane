import Foundation

/// A trick (`TrickState` in Sessions/TrickTakingSession.cs): the cards played to it by seat, and once complete, its
/// winner.
struct TrickState: Decodable, Equatable {
    struct Card: Decodable, Equatable {
        let seat: Int
        let card: String
    }

    let cards: [Card]
    let winnerSeat: Int?
}

/// The trick-taking games' shared state (tricks.js): the trick in progress, and the last one completed in this hand.
protocol TrickGame {
    var handNumber: Int { get }
    var trick: TrickState { get }
    var lastTrick: TrickState? { get }
}

extension TrickGame {
    /// The trick on the table: the one being played; between tricks, the last one completed, until the next card.
    var shownTrick: TrickState {
        !trick.cards.isEmpty || lastTrick == nil ? trick : lastTrick!
    }

    /// Between tricks, who won the last one; otherwise nil.
    var lastTrickWinner: Int? {
        trick.cards.isEmpty ? lastTrick?.winnerSeat : nil
    }
}

/// Hearts' public state (`HeartsState` in Sessions/HeartsSession.cs). Seats are session seats; `pass` is "Left",
/// "Right", "Across" or "Hold".
struct HeartsState: Decodable, Equatable, TrickGame {
    struct Player: Decodable, Equatable {
        let seat: Int
        let cardCount: Int
        let score: Int
        let hasPassed: Bool
        let heartsTaken: Int
        let tookQueen: Bool
    }

    struct ResultPlayer: Decodable, Equatable {
        let seat: Int
        let points: Int
        let score: Int
    }

    struct Result: Decodable, Equatable {
        let players: [ResultPlayer]
        let moonSeat: Int?
    }

    let target: Int
    let handNumber: Int
    let phase: String
    let pass: String
    let turn: Int
    let heartsBroken: Bool
    let trick: TrickState
    let lastTrick: TrickState?
    let players: [Player]
    let lastResult: Result?
    let winners: [Int]
    let shuffles: Int

    func player(_ seat: Int) -> Player? {
        players.first { $0.seat == seat }
    }

    /// Whether the Q♠ was played in this hand: on the table, or taken by a player.
    var queenPlayed: Bool {
        (trick.cards + (lastTrick?.cards ?? [])).contains { $0.card == "Q♠" } || players.contains(where: \.tookQueen)
    }
}

/// Spades' public state (`SpadesState` in Sessions/SpadesSession.cs). Seats are session seats; `teams` are the two
/// pairs of partners. A bid of 0 is Nil (Blind Nil when `blind`); nil before the player has bid.
struct SpadesState: Decodable, Equatable, TrickGame {
    struct Player: Decodable, Equatable {
        let seat: Int
        let team: Int
        let cardCount: Int
        let bid: Int?
        let blind: Bool
        let tricks: Int
    }

    struct Team: Decodable, Equatable {
        let team: Int
        let seats: [Int]
        let score: Int
        let bags: Int
    }

    struct TeamResult: Decodable, Equatable {
        let team: Int
        let bid: Int
        let tricks: Int
        let made: Bool
        let points: Int
        let bagPenalty: Bool
        let score: Int
    }

    struct NilResult: Decodable, Equatable {
        let seat: Int
        let blind: Bool
        let made: Bool
    }

    struct Result: Decodable, Equatable {
        let teams: [TeamResult]
        let nils: [NilResult]
    }

    let target: Int
    let handNumber: Int
    let phase: String
    let dealer: Int
    let bidder: Int
    let turn: Int
    let spadesBroken: Bool
    let trick: TrickState
    let lastTrick: TrickState?
    let players: [Player]
    let teams: [Team]
    let lastResult: Result?
    let winner: Int?
    let shuffles: Int

    func player(_ seat: Int) -> Player? {
        players.first { $0.seat == seat }
    }

    /// The seat to bid or play, outlined at the table, or nil after a hand.
    var acting: Int? {
        phase == "Playing" ? turn : phase == "Bidding" ? bidder : nil
    }
}
