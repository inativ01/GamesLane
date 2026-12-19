import Foundation

/// Speed's public state (`SpeedState` in Sessions/SpeedSession.cs). Seats are session seats; each player's hand is
/// hidden, so only its size shows. `phase` is "Ready", "Countdown", "Playing" or "Over"; `countdowns` counts the
/// countdowns started. `round`, `wins` (in player order) and `target` are the match's (`Match` on the server): with
/// `byPoints`, the players' points and the points that win, otherwise their wins and the wins that win. `gained` is the
/// points the winner of the game scores.
struct SpeedState: Decodable, Equatable {
    struct Player: Decodable, Equatable {
        let seat: Int
        let called: Bool
        let hand: Int
        let draw: Int
    }

    struct Pile: Decodable, Equatable {
        let top: String?
        let count: Int
    }

    let phase: String
    let piles: [Pile]
    let sidePiles: [Int]
    let players: [Player]
    let stuck: Bool
    let countdowns: Int
    let actions: Int
    let winner: Int?
    let shuffles: Int
    let round: Int
    let wins: [Int]
    let target: Int
    let byPoints: Bool
    let gained: Int
}

/// What the Speed screen says, as an observer sees it on the page (`speed.js` is the reference).
struct SpeedTexts {
    let game: SpeedState
    let state: SessionState
    let texts: Texts

    func name(_ seat: Int?) -> String {
        seat.flatMap(state.name) ?? texts.t("Seat {n}", ["n": (seat ?? 0) + 1])
    }

    /// The call that turns up the cards.
    var callWord: String { texts.t("Flip!") }

    var status: String {
        let waiting = game.players.filter { !$0.called }.map { name($0.seat) }.joined(separator: ", ")
        switch game.phase {
        case "Over": return "🏆 " + wonText
        case "Countdown": return "⏳ " + texts.t("Get ready…")
        case "Ready": return "⏳ " + texts.t("Waiting for {name}", ["name": waiting])
        default: return game.stuck ? texts.t("Nobody can play") : "⚡ " + texts.t("Both players play at once")
        }
    }

    /// Who won the game, with the points they scored in a match to points.
    private var wonText: String {
        guard game.byPoints else {
            return texts.t("{name} wins!", ["name": name(game.winner)])
        }
        return texts.t(game.gained == 1 ? "{name} wins and scores 1 point" : "{name} wins and scores {n} points",
                       ["name": name(game.winner), "n": game.gained])
    }

    /// Whether a player's call shows by their name: once they have called, until the cards turn up.
    func showsCall(_ player: SpeedState.Player) -> Bool {
        player.called && (game.phase == "Ready" || game.phase == "Playing")
    }

    /// The cards in a player's hand, and in their draw pile.
    func handText(_ player: SpeedState.Player) -> String {
        texts.t("Hand: {n}", ["n": player.hand])
    }

    /// A player's wins (or points) in a match, or nil in a single game.
    func winsText(_ player: SpeedState.Player) -> String? {
        guard game.target != 1, let index = game.players.firstIndex(of: player), game.wins.indices.contains(index) else {
            return nil
        }
        return texts.t(game.byPoints ? "Points: {n}" : "Wins: {n}", ["n": game.wins[index]])
    }

    /// The match's facts over the players, or nil in a single game.
    var facts: String? {
        game.target == 1 ? nil : MatchFacts.lines(round: game.round, target: game.target, texts: texts, byPoints: game.byPoints).joined(separator: " · ")
    }

    func drawText(_ player: SpeedState.Player) -> String {
        texts.cards("Draw pile: {n} cards", player.draw, ["n": player.draw])
    }
}
