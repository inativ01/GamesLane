import Foundation

/// Yaniv's public state (`YanivState` in Sessions/YanivSession.cs). Seats are session seats. Cards are short text such
/// as "10♥", or "JOKER". `caller` is the seat that called Yaniv in this round, if any.
struct YanivState: Decodable, Equatable {
    struct Player: Decodable, Equatable {
        let seat: Int
        let cardCount: Int
        let score: Int
        let isOut: Bool
    }

    struct Turn: Decodable, Equatable {
        let seat: Int
        let cards: [String]
        let tookOpen: Bool
        let taken: String?
        let skipped: Bool
        let passed: Bool
    }

    struct RoundPlayer: Decodable, Equatable {
        let seat: Int
        let cards: [String]
        let handScore: Int
        let points: Int
        let bonus: Bool
        let bonusPoints: Int
        let isOut: Bool
    }

    struct Result: Decodable, Equatable {
        let callerSeat: Int
        let winnerSeat: Int
        let assaf: Bool
        let players: [RoundPlayer]
    }

    let end: String
    let target: Int
    let roundNumber: Int
    let phase: String
    let turn: Int
    let caller: Int?
    let openTop: String?
    let closedPile: Int
    let players: [Player]
    let lastTurn: Turn?
    let lastResult: Result?
    let winner: Int?
    let shuffles: Int
}

/// What the Yaniv screen says, as an observer sees it on the page (`yaniv.js` is the reference): the status, the last
/// turn and the Yaniv call, and the round.
struct YanivTexts {
    let game: YanivState
    let state: SessionState
    let texts: Texts

    func name(_ seat: Int?) -> String {
        seat.flatMap(state.name) ?? texts.t("Seat {n}", ["n": (seat ?? 0) + 1])
    }

    func cardText(_ card: String) -> String {
        card == "JOKER" ? texts.t("Joker") : card
    }

    var status: String {
        switch game.phase {
        case "GameOver": return "🏆 " + texts.t("{name} wins!", ["name": name(game.winner)])
        case "RoundOver": return "🏁 " + roundText
        default: return "⏳ " + texts.t("Waiting for {name}", ["name": name(game.turn)])
        }
    }

    /// How the last round ended: the caller won it, or was Assaf and the lowest hand won it.
    var roundText: String {
        guard let result = game.lastResult else {
            return ""
        }
        return result.assaf ? "\(texts.t("Assaf!")) \(assafText)"
            : texts.t("{name} called Yaniv and wins round {n}", ["name": name(result.callerSeat), "n": game.roundNumber])
    }

    var assafText: String {
        texts.t("{name} has the lowest hand and wins round {n}", ["name": name(game.lastResult?.winnerSeat), "n": game.roundNumber])
    }

    var callText: String {
        texts.t("{name} called Yaniv!", ["name": name(game.caller)])
    }

    var message: String {
        var parts: [String] = []
        if let turn = game.lastTurn {
            let values: [String: Any] = ["name": name(turn.seat), "cards": turn.cards.map(cardText).joined(separator: " "),
                                         "card": turn.taken.map(cardText) ?? ""]
            parts.append(turn.skipped ? texts.t("{name}'s turn was skipped", values)
                : turn.passed ? texts.t("{name} called Assaf", values)
                : turn.tookOpen ? texts.t("{name} discarded {cards} and took {card}", values)
                : texts.t("{name} discarded {cards} and took a card from the closed pile", values))
        }
        if game.caller != nil && game.phase == "Playing" {
            parts.append(callText)
        }
        return parts.sentences
    }

    var round: String {
        [texts.t("Round {n}", ["n": game.roundNumber]), game.end == "Score" ? texts.t("To {n} points", ["n": game.target]) : ""]
            .filter { !$0.isEmpty }.joined(separator: " · ")
    }
}
