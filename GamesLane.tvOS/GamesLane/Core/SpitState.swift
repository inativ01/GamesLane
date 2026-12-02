import Foundation

/// Spit / Speed's public state (`SpitState` in Sessions/SpitSession.cs). Seats are session seats; `style` is "Spit"
/// (each player's five stock piles on the table) or "Speed" (a hidden hand and a draw pile). `phase` is "Ready",
/// "Countdown", "Playing", "Choosing" or "Over"; `countdowns` counts the countdowns started.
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
        let hand: Int
        let draw: Int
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
        let cards: Int
    }

    struct Deal: Decodable, Equatable {
        let firstOut: Int?
        let blocked: Bool
        let players: [DealPlayer]
    }

    let style: String
    let phase: String
    let deal: Int
    let piles: [Pile]
    let onePile: Int?
    let sidePiles: [Int]
    let players: [Player]
    let stuck: Bool
    let countdowns: Int
    let lastPlay: Play?
    let actions: Int
    let chooser: Int?
    let lastDeal: Deal?
    let winner: Int?
    let shuffles: Int

    var isSpeed: Bool { style == "Speed" }

    /// The player at the bottom (for observers, the first) and the one at the top.
    var near: Player? { players.first }
    var far: Player? { players.dropFirst().first }
}

/// What the Spit / Speed screen says, as an observer sees it on the page (`spit.js` is the reference).
struct SpitTexts {
    let game: SpitState
    let state: SessionState
    let texts: Texts

    func name(_ seat: Int?) -> String {
        seat.flatMap(state.name) ?? texts.t("Seat {n}", ["n": (seat ?? 0) + 1])
    }

    /// The call that starts a deal: Spit! (Flip! in Speed).
    var callWord: String {
        texts.t(game.isSpeed ? "Flip!" : "Spit!")
    }

    var status: String {
        let waiting = game.players.filter { !$0.called }.map { name($0.seat) }.joined(separator: ", ")
        switch game.phase {
        case "Over": return "🏆 " + texts.t("{name} wins!", ["name": name(game.winner)])
        case "Choosing": return "⏳ " + texts.t("{name} chooses a centre pile.", ["name": name(game.chooser)])
        case "Countdown": return "⏳ " + texts.t("Get ready…")
        case "Ready": return "⏳ " + texts.t("Waiting for {name}", ["name": waiting])
        default: return game.stuck ? texts.t("Nobody can play.") : "⚡ " + texts.t("Both players play at once.")
        }
    }

    /// How the last Spit deal ended, while the next one is about to start.
    var message: String {
        guard let deal = game.lastDeal, game.phase == "Ready" || game.phase == "Over" else {
            return ""
        }
        var parts = [deal.blocked ? texts.t("Nobody could play, and no spit cards were left.")
            : texts.t("{name} played all their stock cards first.", ["name": name(deal.firstOut)])]
        if game.phase == "Ready" {
            parts += deal.players.map { texts.t("{name} now has {n} cards.", ["name": name($0.seat), "n": $0.cards]) }
            if game.onePile != nil {
                parts.append(texts.t("This deal has one centre pile."))
            }
        }
        return parts.joined(separator: " ")
    }

    /// Whether a player's call shows by their name: once they have called, until the cards turn up.
    func showsCall(_ player: SpitState.Player) -> Bool {
        player.called && (game.phase == "Ready" || game.phase == "Playing")
    }

    /// Whether a centre pile shows: all of them, except in a deal with one pile the other empty one.
    func showsPile(_ index: Int) -> Bool {
        !(game.onePile != nil && game.onePile != index && game.piles[index].count == 0)
    }
}
