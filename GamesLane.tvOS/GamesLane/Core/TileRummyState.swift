import Foundation

/// Tile Rummy's public state (`TileRummyState` in Sessions/TileRummySession.cs). Seats are session seats. Tiles are
/// short text such as "R7-1" (color letter K, B, R or O; number; copy) or "J-2" for a joker. `table` holds the sets with
/// the changes of the player to play, of which `played` came from their rack this turn.
struct TileRummyState: Decodable, Equatable {
    struct TileSet: Decodable, Equatable {
        let tiles: [String]
        let valid: Bool
    }

    struct Player: Decodable, Equatable {
        let seat: Int
        let tileCount: Int
        let opened: Bool
        let score: Int
    }

    struct Action: Decodable, Equatable {
        let seat: Int
        let kind: String
        let tiles: Int
    }

    struct ResultPlayer: Decodable, Equatable {
        let seat: Int
        let tiles: [String]
        let penalty: Int
        let points: Int
        let score: Int
    }

    struct Result: Decodable, Equatable {
        let round: Int
        let winnerSeat: Int?
        let blocked: Bool
        let players: [ResultPlayer]
    }

    let opening: Int
    let target: Int
    let turnSeconds: Int
    let roundNumber: Int
    let phase: String
    let turn: Int
    let table: [TileSet]
    let changed: Bool
    let played: [String]
    let draftValue: Int
    let lastPlayed: [String]
    let pool: Int
    let players: [Player]
    let lastAction: Action?
    let actions: Int
    let turnEndsAt: Date?
    let lastResult: Result?
    let winners: [Int]

    func player(_ seat: Int) -> Player? {
        players.first { $0.seat == seat }
    }
}

/// A tile's face: its number (0 for a joker) and color letter (empty for a joker).
struct RummyTileFace: Equatable {
    let number: Int
    let color: Character?

    var isJoker: Bool { color == nil }
}

extension RummyTileFace {
    init(_ text: String) {
        if text.hasPrefix("J") {
            number = 0
            color = nil
        } else {
            color = text.first
            number = Int(text.dropFirst().split(separator: "-").first ?? "") ?? 0
        }
    }
}

/// What the Tile Rummy screen says, as an observer sees it on the page (`tile-rummy.js` is the reference): the status,
/// what the player to play is doing or did, the pool and first play, the turn timer, and the round's results.
struct TileRummyTexts {
    let game: TileRummyState
    let state: SessionState
    let texts: Texts

    func seatName(_ seat: Int) -> String {
        state.name(seat) ?? texts.t("Seat {n}", ["n": seat + 1])
    }

    var status: String {
        switch game.phase {
        case "GameOver":
            return "🏆 " + game.winners.map { texts.t("{name} wins!", ["name": seatName($0)]) }.joined(separator: " ")
        case "RoundOver":
            return "🏁 " + texts.t("Round {n} is over.", ["n": game.roundNumber])
        default:
            return "⏳ " + texts.t("Waiting for {name}", ["name": seatName(game.turn)])
        }
    }

    /// While the player to play changes the table, that they do; otherwise what happened in the last turn.
    var message: String? {
        guard game.phase == "Playing" else {
            return nil
        }
        if game.changed {
            return texts.t("{name} is changing the table…", ["name": seatName(game.turn)])
        }
        guard let action = game.lastAction else {
            return nil
        }
        let values: [String: Any] = ["name": seatName(action.seat), "n": action.tiles]
        switch action.kind {
        case "Played": return texts.t("{name} played {n} tiles.", values)
        case "Drew": return texts.t("{name} drew a tile.", values)
        case "Passed": return texts.t("{name} passed.", values)
        case "TimedOut": return texts.t("{name}'s time ran out: they drew {n} tiles.", values)
        default: return texts.t("{name}'s turn was skipped.", values)
        }
    }

    /// The pool, and while the player to play has not made their first play, its points so far.
    var info: String {
        var parts = [texts.t("Pool: {n}", ["n": game.pool])]
        if game.phase == "Playing", game.opening > 0, game.player(game.turn)?.opened == false {
            parts.append(texts.t("First play: {n} of {total} points", ["n": game.draftValue, "total": game.opening]))
        }
        return parts.joined(separator: " · ")
    }

    /// The seconds left in the turn at `now`, or nil without a timer (or before the server has started it).
    func secondsLeft(at now: Date) -> Int? {
        guard game.phase == "Playing", let ends = game.turnEndsAt else {
            return nil
        }
        return max(0, Int(ends.timeIntervalSince(now).rounded(.up)))
    }

    static func clock(_ seconds: Int) -> String {
        "⏱ \(seconds / 60):\(String(format: "%02d", seconds % 60))"
    }

    /// The tiles to mark: those played from the rack during the draft; after a turn, those it played.
    var marked: Set<String> { Set(game.changed ? game.played : game.lastPlayed) }

    /// A result line's points: the points gained or lost, and the score after the round.
    func points(_ player: TileRummyState.ResultPlayer) -> String {
        "\(player.points > 0 ? "+" : "")\(player.points) · \(texts.t("{n} points", ["n": player.score]))"
    }
}
