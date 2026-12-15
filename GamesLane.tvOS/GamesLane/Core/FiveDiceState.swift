import Foundation

/// FiveDice's public state (`FiveDiceState` in Sessions/FiveDiceSession.cs). Seats are session seats; each player's `scores` and
/// the player to play's `possibleScores` follow the boxes' order (`FiveDiceTexts.boxes`), nil for a box not scored (or that
/// cannot be scored). `dice` are 0 until rolled.
struct FiveDiceState: Decodable, Equatable {
    struct Player: Decodable, Equatable {
        let seat: Int
        let scores: [Int?]
        let upperTotal: Int
        let upperBonus: Int
        let lowerTotal: Int
        let fiveDiceBonus: Int
        let total: Int
    }

    struct Turn: Decodable, Equatable {
        let seat: Int
        let category: String
        let points: Int
        let bonus: Bool
    }

    let round: Int
    let turn: Int
    let dice: [Int]
    let held: [Bool]
    let rollsLeft: Int
    let rolls: Int
    let possibleScores: [Int?]
    let players: [Player]
    let lastTurn: Turn?
    let isOver: Bool
    let winners: [Int]
}

/// What the FiveDice screen says, as an observer sees it on the page (`fiveDice.js` is the reference): the status, the last
/// turn, the round, and the scorecard's boxes.
struct FiveDiceTexts {
    struct Box {
        let key: String
        let label: String
        var note: String?
    }

    static let rounds = 13
    static let upper = 6
    static let boxes = [
        Box(key: "Ones", label: "Ones"), Box(key: "Twos", label: "Twos"), Box(key: "Threes", label: "Threes"),
        Box(key: "Fours", label: "Fours"), Box(key: "Fives", label: "Fives"), Box(key: "Sixes", label: "Sixes"),
        Box(key: "ThreeOfAKind", label: "Three of a kind", note: "Total of all dice"),
        Box(key: "FourOfAKind", label: "Four of a kind", note: "Total of all dice"),
        Box(key: "FullHouse", label: "Full house", note: "25"),
        Box(key: "SmallStraight", label: "Small straight", note: "30"),
        Box(key: "LargeStraight", label: "Large straight", note: "40"),
        Box(key: "FiveDice", label: "Five of a kind", note: "50"),
        Box(key: "Chance", label: "Chance", note: "Total of all dice"),
    ]

    let game: FiveDiceState
    let state: SessionState
    let texts: Texts

    func name(_ seat: Int) -> String {
        state.name(seat) ?? texts.t("Seat {n}", ["n": seat + 1])
    }

    func boxName(_ key: String) -> String {
        texts.t(Self.boxes.first { $0.key == key }?.label ?? key)
    }

    var status: String {
        guard game.isOver else {
            return "⏳ " + texts.t("Waiting for {name}", ["name": name(game.turn)])
        }
        let best = game.players.first { $0.seat == game.winners.first }?.total ?? 0
        if game.players.count == 1 {
            return "🏆 " + texts.t("Game over: {n} points", ["n": best])
        }
        if game.winners.count == 1 {
            return "🏆 " + texts.t("{name} wins with {n} points!", ["name": name(game.winners[0]), "n": best])
        }
        return "🤝 " + texts.t("A tie at {n} points: {names}", ["n": best, "names": game.winners.map(name).joined(separator: ", ")])
    }

    var message: String {
        guard let last = game.lastTurn else {
            return ""
        }
        let scored = texts.t("{name} scored {points} in {box}", ["name": name(last.seat), "points": last.points, "box": boxName(last.category)])
        return last.bonus ? [scored, texts.t("5 Dice bonus: +100!")].sentences : scored
    }

    var round: String {
        game.isOver ? texts.t("Final scores") : texts.t("Round {n} of {total}", ["n": game.round, "total": Self.rounds])
    }

    /// A sum's text in the scorecard: "+35", or "–" for none.
    static func plus(_ points: Int) -> String {
        points > 0 ? "+\(points)" : "–"
    }
}
