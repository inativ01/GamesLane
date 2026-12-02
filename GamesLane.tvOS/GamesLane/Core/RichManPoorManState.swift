import Foundation

/// Rich man, poor man's public state (`RichManPoorManState` in Sessions/RichManPoorManSession.cs). Seats are session
/// seats; `players` are in place order (1 is the rich man). Cards are short text such as "10♥".
struct RichManPoorManState: Decodable, Equatable {
    struct Throw: Decodable, Equatable {
        let seat: Int
        let cards: [String]
    }

    struct Player: Decodable, Equatable {
        let seat: Int
        let place: Int
        let cardCount: Int
        let passed: Bool
        let roundThrow: [String]?
        let finished: Int?
        let isActive: Bool
        let exchangeCount: Int
        let hasGiven: Bool
    }

    let gameNumber: Int
    let phase: String
    let players: [Player]
    let turn: Int
    let currentThrow: Throw?
    let lastThrow: Throw?
    let `throws`: Int
    let lastRoundWinner: Int?
    let ranking: [Int]
    let shuffles: Int

    func player(_ seat: Int) -> Player? {
        players.first { $0.seat == seat }
    }

    /// The seats whose hands are empty (not the last player's, who keeps their cards).
    var emptied: [Int] {
        players.filter { $0.finished != nil && $0.cardCount == 0 }.map(\.seat)
    }

    /// A card's value without its suit: "10♥" is "10".
    static func value(_ card: String) -> String {
        String(card.dropLast())
    }
}

/// What the Rich man, poor man screen says, as an observer sees it on the page (`rich-man-poor-man.js` is the
/// reference): the status, the middle of the table and each player's tags.
struct RichManPoorManTexts {
    static let minPlayers = 4

    let game: RichManPoorManState
    let state: SessionState
    let texts: Texts

    func name(_ seat: Int) -> String {
        state.name(seat) ?? texts.t("A player who left")
    }

    var status: String {
        if game.phase == "Exchanging" {
            let givers = game.players.filter { $0.exchangeCount > 0 }
            return "🔄 " + texts.t("Card exchange: {given}/{total} given", ["given": givers.filter(\.hasGiven).count, "total": givers.count])
        }
        if game.phase == "GameOver" {
            return "🏁 " + texts.t("Game {n} is over.", ["n": game.gameNumber])
        }
        return "⏳ " + texts.t("Waiting for {name}", ["name": name(game.turn)])
    }

    /// Who threw the cards in the middle of the table (or won the round with them), or the hint shown instead.
    var pileText: String {
        switch game.phase {
        case "Exchanging": return texts.t("The pairs are exchanging cards. Nobody gets new cards until all have given.")
        case "GameOver": return ranked.isEmpty ? "" : texts.t("The next game's places:")
        default:
            if let current = game.currentThrow {
                return texts.t("{name} threw:", ["name": name(current.seat)])
            }
            if game.lastThrow != nil, let winner = game.lastRoundWinner {
                return texts.t("{name} won the round.", ["name": name(winner)])
            }
            return texts.t("No cards on the table yet.")
        }
    }

    /// The cards in the middle of the table, and whether they are the last round's (faded).
    var pileCards: (cards: [String], faded: Bool)? {
        guard game.phase == "Playing" else {
            return nil
        }
        if let current = game.currentThrow {
            return (current.cards, false)
        }
        if let last = game.lastThrow, game.lastRoundWinner != nil {
            return (last.cards, true)
        }
        return nil
    }

    /// After a game, the next game's places of the players still seated.
    var ranked: [Int] {
        game.ranking.filter { state.seat($0) != nil }
    }

    /// After a game, the note that the next game goes back to the lobby, when fewer than 4 players are left.
    var fewPlayersNote: String? {
        let staying = game.players.filter { state.seat($0.seat) != nil }.count
        return game.phase == "GameOver" && staying < Self.minPlayers
            ? texts.t("Fewer than 4 players are left: Next game goes back to the lobby.") : nil
    }

    /// A player's last call in this round: Pass, or what they threw (e.g. "2×9").
    func call(_ player: RichManPoorManState.Player) -> (text: String, passed: Bool)? {
        guard game.phase == "Playing" else {
            return nil
        }
        if player.passed {
            return (texts.t("Pass"), true)
        }
        return player.roundThrow.flatMap { cards in cards.first.map { ("\(cards.count)×\(RichManPoorManState.value($0))", false) } }
    }

    /// During the exchange, what a player gives to their pair (#1 and the last place, #2 and the one before it, …).
    func exchange(_ player: RichManPoorManState.Player) -> String? {
        guard game.phase == "Exchanging", player.exchangeCount > 0 else {
            return nil
        }
        let n = player.exchangeCount
        let values: [String: Any] = ["n": n, "place": "#\(game.players.count + 1 - player.place)"]
        return player.hasGiven
            ? "✓ " + texts.t(n == 1 ? "Gave 1 card to {place}" : "Gave {n} cards to {place}", values)
            : texts.t(n == 1 ? "Gives 1 card to {place}" : "Gives {n} cards to {place}", values)
    }

    /// The banner for a player who has just emptied their hand.
    func finishedBanner(_ seat: Int) -> String {
        "🏁 " + texts.t("{name} finished in place {n}!", ["name": name(seat), "n": game.player(seat)?.finished ?? 0])
    }
}
