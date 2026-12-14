import Foundation

struct CanastaState: Decodable, Equatable {
    struct Player: Decodable, Equatable {
        let seat: Int
        let team: Int
        let cardCount: Int
    }

    struct Meld: Decodable, Equatable {
        let rank: Int
        let cards: [String]
        let isCanasta: Bool
        let isNatural: Bool
    }

    struct Team: Decodable, Equatable {
        let team: Int
        let seats: [Int]
        let score: Int
        let hasMelded: Bool
        let redThrees: Int
        let melds: [Meld]
    }

    struct Result: Decodable, Equatable {
        let round: Int
        let outSeat: Int?
        let concealed: Bool
        let points: [Int]
        let scores: [Int]
        let cardsLeft: [Int]
    }

    let players: Int
    let target: Int
    let roundNumber: Int
    let phase: String
    let dealer: Int
    let turn: Int
    let deck: Int
    let discard: String?
    let discardCount: Int
    let discardFrozen: Bool
    let playersState: [Player]
    let teams: [Team]
    let actions: Int
    let lastResult: Result?
    let winners: [Int]
}

struct CanastaTexts {
    let game: CanastaState
    let state: SessionState
    let texts: Texts

    func name(_ seat: Int) -> String {
        state.name(seat) ?? texts.t("Seat {n}", ["n": seat + 1])
    }

    var status: String {
        switch game.phase {
        case "GameOver":
            guard let winner = game.winners.first else { return "🏆" }
            return "🏆 " + (game.players == 2
                ? texts.t("{name} wins!", ["name": name(winner)])
                : texts.t("{name}'s team wins!", ["name": name(winner)]))
        case "RoundOver":
            return "🏁 " + texts.t("Round {n} is over.", ["n": game.roundNumber])
        default:
            return "⏳ " + texts.t("Waiting for {name}", ["name": name(game.turn)])
        }
    }

    var info: String {
        texts.t("Round {round} · Stock: {stock} · Discard pile: {discard}",
                ["round": game.roundNumber, "stock": game.deck, "discard": game.discardCount])
    }

    func rank(_ rank: Int) -> String {
        switch rank {
        case 3: return texts.t("Black threes")
        case 11: return "J"
        case 12: return "Q"
        case 13: return "K"
        case 14: return "A"
        default: return String(rank)
        }
    }
}
