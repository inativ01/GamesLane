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
        let redThrees: [String]
        let melds: [Meld]
    }

    struct Result: Decodable, Equatable {
        let round: Int
        let outSeat: Int?
        let concealed: Bool
        let points: [Int]
        let scores: [Int]
        let cardsLeft: [Int]
        let specialHand: String?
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
    let variant: String?
    let takingDiscardSeat: Int?
}

struct CanastaTexts {
    static let specialHands = [
        "Straight": "Straight", "Pairs": "Seven pairs", "PairsWithWilds": "Seven pairs with wild cards", "Garbage": "Garbage",
    ]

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
            if let taking = game.takingDiscardSeat {
                return "⏳ " + texts.t("{name} is taking the discard pile.", ["name": name(taking)])
            }
            return "⏳ " + texts.t("Waiting for {name}", ["name": name(game.turn)])
        }
    }

    var info: String {
        texts.t("Round {round} · Stock: {stock} · Discard pile: {discard}",
                ["round": game.roundNumber, "stock": game.deck, "discard": game.discardCount])
            + " · " + texts.t(game.variant == "ModernAmerican" ? "Modern American Canasta" : "Classic (Traditional) Canasta")
            + " · " + texts.t("{points} points", ["points": game.target])
    }

    func rank(_ rank: Int) -> String {
        switch rank {
        case 2: return texts.t("Wild cards")
        case 3: return texts.t("Black threes")
        case 11: return "J"
        case 12: return "Q"
        case 13: return "K"
        case 14: return "A"
        default: return String(rank)
        }
    }
}
