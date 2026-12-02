import Foundation

/// Dominoes' public state (`DominoesState` in Sessions/DominoesSession.cs). Seats are session seats; a side is a player,
/// or a team of two. Tiles are text such as "3-5" (in a line or train, in the direction laid). In Mexican Train, each
/// player's train (and the Mexican train, without a seat) starts from the round's engine.
struct DominoesState: Decodable, Equatable {
    struct Player: Decodable, Equatable {
        let seat: Int
        let side: Int
        let tileCount: Int
    }

    struct Side: Decodable, Equatable {
        let side: Int
        let seats: [Int]
        let score: Int
    }

    struct Train: Decodable, Equatable {
        let seat: Int?
        let tiles: [String]
        let marker: Bool
    }

    struct Action: Decodable, Equatable {
        let seat: Int
        let kind: String
        let tile: String?
        let points: Int
    }

    struct ResultPlayer: Decodable, Equatable {
        let seat: Int
        let tiles: [String]
        let pips: Int
    }

    struct Result: Decodable, Equatable {
        let round: Int
        let dominoSeat: Int?
        let blocked: Bool
        let players: [ResultPlayer]
        let points: [Int]
        let scores: [Int]
    }

    let style: String
    let teams: Bool
    let target: Int
    let totalRounds: Int?
    let roundNumber: Int
    let phase: String
    let turn: Int
    let line: [String]
    let engine: Int?
    let trains: [Train]
    let boneyard: Int
    let players: [Player]
    let sideScores: [Side]
    let lastAction: Action?
    let actions: Int
    let lastResult: Result?
    let winners: [Int]

    func player(_ seat: Int) -> Player? {
        players.first { $0.seat == seat }
    }

    func seats(_ side: Int) -> [Int] {
        sideScores.first { $0.side == side }?.seats ?? []
    }

    /// A tile's two ends: "3-5" is 3 and 5.
    static func ends(_ tile: String) -> [Int] {
        tile.split(separator: "-").compactMap { Int($0) }
    }
}

/// What the Dominoes screen says, as an observer sees it on the page (`dominoes.js` is the reference).
struct DominoesTexts {
    let game: DominoesState
    let state: SessionState
    let texts: Texts

    func name(_ seat: Int) -> String {
        state.name(seat) ?? texts.t("Seat {n}", ["n": seat + 1])
    }

    func sideNames(_ side: Int) -> String {
        game.seats(side).map(name).joined(separator: " & ")
    }

    var status: String {
        switch game.phase {
        case "GameOver":
            return "🏆 " + (game.teams
                ? texts.t("{names} win the game!", ["names": game.winners.map(sideNames).joined(separator: ", ")])
                : game.winners.map { texts.t("{name} wins!", ["name": name(game.seats($0).first ?? 0)]) }.joined(separator: " "))
        case "RoundOver": return "🏁 " + texts.t("Round {n} is over.", ["n": game.roundNumber])
        default: return "⏳ " + texts.t("Waiting for {name}", ["name": name(game.turn)])
        }
    }

    var message: String {
        guard let action = game.lastAction, game.phase == "Playing" else {
            return ""
        }
        let values: [String: Any] = ["name": name(action.seat), "tile": action.tile ?? "", "n": action.points]
        switch action.kind {
        case "Played": return texts.t(action.points > 0 ? "{name} played {tile} and scored {n}." : "{name} played {tile}.", values)
        case "Drew": return texts.t("{name} drew a tile.", values)
        case "Passed": return texts.t("{name} passed.", values)
        default: return texts.t("{name}'s turn was skipped.", values)
        }
    }

    /// The players' table head: the round (of the rounds in Mexican Train), the target, and the boneyard.
    var head: String {
        let round = game.totalRounds.map { texts.t("Round {n} of {total}", ["n": game.roundNumber, "total": $0]) }
            ?? texts.t("Round {n}", ["n": game.roundNumber])
        return ([round] + (game.totalRounds == nil ? [texts.t("To {n} points", ["n": game.target])] : [])
            + [texts.t("Boneyard: {n}", ["n": game.boneyard])]).joined(separator: " · ")
    }

    /// The round's result, shown after it.
    var result: DominoesState.Result? {
        game.phase != "Playing" && game.lastResult?.round == game.roundNumber ? game.lastResult : nil
    }

    /// After a round, a side's tags: who played their last tile, the fewest pips after a block, and the winners.
    func resultTags(_ side: Int) -> [String] {
        guard let result else {
            return []
        }
        let seats = game.seats(side)
        var tags: [String] = []
        if result.dominoSeat.map(seats.contains) == true {
            tags.append(texts.t("Domino!"))
        }
        if result.blocked && game.style != "MexicanTrain" && side < result.points.count && result.points[side] > 0 {
            tags.append(texts.t("Fewest pips"))
        }
        if game.winners.contains(side) {
            tags.append("🏆 \(texts.t("Winner"))")
        }
        return tags
    }

    func resultPoints(_ side: Int) -> String {
        guard let result, side < result.points.count, side < result.scores.count else {
            return ""
        }
        return "+\(result.points[side]) · \(texts.t("{n} points", ["n": result.scores[side]]))"
    }
}
