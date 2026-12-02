import Foundation

/// Backgammon's public state (`BackgammonState` in Sessions/BackgammonSession.cs). Seat 0 plays white, seat 1 black.
/// `points` lists the 24 points from white's side (white's checkers positive, black's negative); `bar`, `off` and `pips`
/// are per seat. Moves are numbered from the mover's side: 1 to 24, 25 for the bar and 0 for off the board.
struct BackgammonState: Decodable, Equatable {
    struct Move: Decodable, Equatable {
        let from: Int
        let to: Int
    }

    struct Turn: Decodable, Equatable {
        let seat: Int
        let dice: [Int]
        let moves: [Move]
    }

    struct Result: Decodable, Equatable {
        let seat: Int
        let points: Int
        let kind: String
    }

    let matchLength: Int
    let cubeEnabled: Bool
    let gameNumber: Int
    let scores: [Int]
    let points: [Int]
    let bar: [Int]
    let off: [Int]
    let pips: [Int]
    let phase: String
    let turn: Int
    let dice: [Int]
    let diceLeft: [Int]
    let openingRoll: [Int]?
    let openingDice: [Int?]
    let rolls: Int
    let played: [Move]
    let lastTurn: Turn?
    let cubeValue: Int
    let cubeOwner: Int?
    let isCrawford: Bool
    let result: Result?

    static let bar = 25
    static let off = 0

    var isOpeningTie: Bool { openingDice.count == 2 && openingDice[0] != nil && openingDice[0] == openingDice[1] }

    var isOver: Bool { phase == "GameOver" || phase == "MatchOver" }

    /// The seat that must act now: the seat to move, or while a double is offered, the other seat; during the opening
    /// roll, white until it has rolled, then black.
    var actingSeat: Int {
        if phase == "Opening" {
            return openingDice.first.flatMap { $0 } == nil || isOpeningTie ? 0 : 1
        }
        return phase == "Doubled" ? 1 - turn : turn
    }

    /// The last checker moved (this turn's, or the last turn's), with its seat.
    var lastMove: (seat: Int, move: Move)? {
        if let move = played.last {
            return (turn, move)
        }
        return lastTurn.flatMap { turn in turn.moves.last.map { (turn.seat, $0) } }
    }

    /// The seat's point `p` as black numbers it (the bar and off the board stay the same).
    static func toBlack(_ p: Int, _ seat: Int) -> Int {
        seat == 1 || p == bar || p == off ? p : 25 - p
    }

    /// The checkers on black's point `p` (1 to 24): their seat and count, or nil when it is empty.
    func checkers(_ p: Int) -> (seat: Int, count: Int)? {
        let value = points.indices.contains(24 - p) ? points[24 - p] : 0
        return value == 0 ? nil : (value > 0 ? 0 : 1, abs(value))
    }
}

/// What the Backgammon screen says, as an observer sees it on the page (`backgammon.js` is the reference): the status,
/// the message under the board and the match facts.
struct BackgammonTexts {
    let game: BackgammonState
    let state: SessionState
    let texts: Texts

    func colorName(_ seat: Int) -> String {
        texts.t(seat == 0 ? "White" : "Black")
    }

    func name(_ seat: Int) -> String {
        state.name(seat) ?? colorName(seat)
    }

    func pointsText(_ n: Int) -> String {
        n == 1 ? texts.t("1 point") : texts.t("{n} points", ["n": n])
    }

    private func waiting(_ name: String) -> String {
        "⏳ " + texts.t("Waiting for {name}", ["name": name])
    }

    var status: String {
        switch game.phase {
        case "Opening":
            return waiting([0, 1].filter { game.openingDice[$0] == nil || game.isOpeningTie }.map(name).joined(separator: texts.t(" and ")))
        case "Rolling":
            return waiting("\(name(game.turn)) (\(colorName(game.turn)))")
        case "Doubled":
            return texts.t("{name} doubles to {n}.", ["name": name(game.turn), "n": game.cubeValue * 2]) + " " + waiting(name(1 - game.turn))
        case "Moving":
            return waiting("\(name(game.turn)) (\(colorName(game.turn)))") + ": " + game.dice.map(String.init).joined(separator: "-")
        case "GameOver":
            return "🏁 " + texts.t("Game {n} is over.", ["n": game.gameNumber])
        default:
            guard let result = game.result else {
                return ""
            }
            return "🏆 " + texts.t("{name} wins the match {a}–{b}!",
                                   ["name": name(result.seat), "a": game.scores[result.seat], "b": game.scores[1 - result.seat]])
        }
    }

    var message: String {
        if game.phase == "Opening" {
            if game.isOpeningTie {
                return texts.t("Both rolled {n}: roll again.", ["n": game.openingDice[0] ?? 0])
            }
            return [0, 1].compactMap { seat in game.openingDice[seat].map { texts.t("{name} rolled {n}.", ["name": name(seat), "n": $0]) } }
                .joined(separator: " ")
        }
        if let result = game.result {
            let points = pointsText(result.points)
            switch result.kind {
            case "Gammon": return texts.t("{name} wins a gammon: {points}.", ["name": name(result.seat), "points": points])
            case "Backgammon": return texts.t("{name} wins a backgammon: {points}.", ["name": name(result.seat), "points": points])
            case "Dropped":
                return texts.t("{loser} dropped the double: {winner} wins {points}.",
                               ["loser": name(1 - result.seat), "winner": name(result.seat), "points": points])
            default: return texts.t("{name} wins the game: {points}.", ["name": name(result.seat), "points": points])
            }
        }
        if let roll = game.openingRoll, roll.count == 2 {
            return texts.t("Opening roll: White {white}, Black {black}. {name} starts.", ["white": roll[0], "black": roll[1], "name": name(game.turn)])
        }
        return ""
    }

    var facts: String {
        [texts.t("Match to {points}", ["points": pointsText(game.matchLength)]), texts.t("Game {n}", ["n": game.gameNumber]),
         game.isCrawford ? texts.t("Crawford game") : ""].filter { !$0.isEmpty }.joined(separator: " · ")
    }
}
