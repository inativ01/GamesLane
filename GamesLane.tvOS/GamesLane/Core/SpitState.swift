import Foundation

/// Spit's public state (`SpitState` in Sessions/SpitSession.cs). Seats are session seats; each player's five stock piles
/// are on the table. `phase` is "Ready", "Countdown", "Playing", "Choosing" or "Over"; `countdowns` counts the countdowns
/// started. When `slap`, at the end of a deal both players tap a centre pile (`claims` are the seats that have tapped
/// each pile, nil for none, and nobody chooses); otherwise the `chooser` takes one.
struct SpitState: Decodable, Equatable {
    struct StockPile: Decodable, Equatable {
        let faceUp: [String]
        let faceDown: Int
    }

    struct Player: Decodable, Equatable {
        let seat: Int
        let cards: Int
        let called: Bool
        let stock: [StockPile]
        let spitCards: Int
    }

    struct Pile: Decodable, Equatable {
        let top: String?
        let count: Int
    }

    struct Play: Decodable, Equatable {
        let seat: Int
        let card: String
        let pile: Int
    }

    struct DealPlayer: Decodable, Equatable {
        let seat: Int
        let taken: Int
        let cards: Int
    }

    struct Deal: Decodable, Equatable {
        let firstOut: Int?
        let blocked: Bool
        let players: [DealPlayer]
    }

    let phase: String
    let deal: Int
    let piles: [Pile]
    let onePile: Int?
    let players: [Player]
    let stuck: Bool
    let countdowns: Int
    let lastPlay: Play?
    let actions: Int
    let chooser: Int?
    let lastDeal: Deal?
    let winner: Int?
    let shuffles: Int
    let slap: Bool
    let firstOut: Int?
    let claims: [Int?]

    /// The player at the bottom (for observers, the first) and the one at the top.
    var near: Player? { players.first }
    var far: Player? { players.dropFirst().first }
}

/// The centre piles of a deal that has just ended, which slide to the players who took them (`flyPiles` in spit.js):
/// the piles as they were, the seats that had tapped each, and the seat that took each (nil for none).
struct SpitLeaving: Equatable {
    let piles: [SpitState.Pile]
    let claims: [Int?]
    let owners: [Int?]

    init?(from old: SpitState, to new: SpitState) {
        guard new.deal != old.deal, let deal = new.lastDeal else {
            return nil
        }
        piles = old.piles
        claims = old.claims
        owners = old.piles.indices.map { i in deal.players.first { $0.taken == i }?.seat }
    }
}

/// What the Spit screen says, as an observer sees it on the page (`spit.js` is the reference).
struct SpitTexts {
    let game: SpitState
    let state: SessionState
    let texts: Texts

    func name(_ seat: Int?) -> String {
        seat.flatMap(state.name) ?? texts.t("Seat {n}", ["n": (seat ?? 0) + 1])
    }

    /// The call that starts a deal.
    var callWord: String { texts.t("Spit!") }

    var status: String {
        let waiting = game.players.filter { !$0.called }.map { name($0.seat) }.joined(separator: ", ")
        switch game.phase {
        case "Over": return "🏆 " + texts.t("{name} wins!", ["name": name(game.winner)])
        case "Choosing":
            return "⏳ " + (game.slap ? texts.t("Taking the piles…") : texts.t("{name} chooses a centre pile", ["name": name(game.chooser)]))
        case "Countdown": return "⏳ " + texts.t("Get ready…")
        case "Ready": return "⏳ " + texts.t("Waiting for {name}", ["name": waiting])
        default: return game.stuck ? texts.t("Nobody can play") : "⚡ " + texts.t("Both players play at once")
        }
    }

    /// How the last deal ended, while the next one is about to start.
    var message: String {
        guard let deal = game.lastDeal, game.phase == "Ready" || game.phase == "Over" else {
            return ""
        }
        var parts = [deal.blocked ? texts.t("Nobody could play, and no spit cards were left")
            : texts.t("{name} played all their stock cards first", ["name": name(deal.firstOut)])]
        if game.phase == "Ready" {
            parts += deal.players.map { texts.cards("{name} now has {n} cards", $0.cards, ["name": name($0.seat), "n": $0.cards]) }
            if game.onePile != nil {
                parts.append(texts.t("This deal has one centre pile"))
            }
        }
        return parts.sentences
    }

    /// Whether a player's call shows by their name: once they have called, until the cards turn up.
    func showsCall(_ player: SpitState.Player) -> Bool {
        player.called && (game.phase == "Ready" || game.phase == "Playing")
    }

    /// Whether the piles show their counts: not in a slap, where a pile shows only its thickness, one point for each card,
    /// as the page does.
    var showsCounts: Bool { !game.slap }

    /// Whether a centre pile shows: all of them, except in a deal with one pile the other empty one.
    func showsPile(_ index: Int) -> Bool {
        !(game.onePile != nil && game.onePile != index && game.piles[index].count == 0)
    }
}
