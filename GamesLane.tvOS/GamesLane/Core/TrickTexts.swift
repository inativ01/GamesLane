import Foundation

/// What the Hearts screen says, as an observer sees it on the page (`hearts.js` and `tricks.js` are the reference).
struct HeartsTexts {
    let game: HeartsState
    let state: SessionState
    let texts: Texts

    func name(_ seat: Int) -> String {
        state.name(seat) ?? texts.t("Seat {n}", ["n": seat + 1])
    }

    var status: String {
        switch game.phase {
        case "GameOver": return "🏆 " + game.winners.map { texts.t("{name} wins!", ["name": name($0)]) }.joined(separator: " ")
        case "HandOver": return "🏁 " + texts.t("Hand {n} is over", ["n": game.handNumber])
        case "Passing": return "⏳ " + texts.t("Waiting for the others to pass their cards")
        case "MoonChoice":
            return "⏳ " + texts.t("{name} shot the moon and is choosing how it scores", ["name": name(game.moonShooter ?? game.turn)])
        default: return "⏳ " + texts.t("Waiting for {name}", ["name": name(game.turn)])
        }
    }

    /// Under the table: who won the last trick, or that the cards are not passed in this hand.
    var message: String {
        guard game.phase == "Playing" else {
            return ""
        }
        if game.pass == "Hold" && game.trick.cards.isEmpty && game.lastTrick == nil {
            return texts.t("No passing in this hand")
        }
        return game.lastTrickWinner.map { texts.t("{name} won the trick", ["name": name($0)]) } ?? ""
    }

    var head: String {
        "\(texts.t("Hand {n}", ["n": game.handNumber])) · \(texts.t("To {n} points", ["n": game.target]))"
    }

    /// After a hand, each player's points in it (-26 for a shooter who took 26 off their own score) and their score.
    func points(_ player: HeartsState.ResultPlayer) -> String {
        "\(player.points >= 0 ? "+" : "")\(player.points) · \(texts.t("{n} points", ["n": player.score]))"
    }
}

/// What the Spades screen says, as an observer sees it on the page (`spades.js` and `tricks.js` are the reference).
struct SpadesTexts {
    let game: SpadesState
    let state: SessionState
    let texts: Texts

    func name(_ seat: Int) -> String {
        state.name(seat) ?? texts.t("Seat {n}", ["n": seat + 1])
    }

    func teamNames(_ team: Int) -> String {
        (game.teams.first { $0.team == team }?.seats ?? []).map(name).joined(separator: " & ")
    }

    /// A bid: "Nil", "Blind Nil" or the number of tricks.
    func bidText(_ player: SpadesState.Player) -> String {
        guard let bid = player.bid else {
            return "…"
        }
        return bid == 0 ? texts.t(player.blind ? "Blind Nil" : "Nil") : String(bid)
    }

    var status: String {
        switch game.phase {
        case "GameOver": return "🏆 " + texts.t("{name} win!", ["name": teamNames(game.winner ?? 0)])
        case "HandOver": return "🏁 " + texts.t("Hand {n} is over", ["n": game.handNumber])
        case "Bidding": return "⏳ " + texts.t("Waiting for {name} to bid", ["name": name(game.bidder)])
        case "Exchanging": return "⏳ " + texts.t("Waiting for {name} to give cards", ["name": game.giving.map(name).joined(separator: " & ")])
        default: return "⏳ " + texts.t("Waiting for {name}", ["name": name(game.turn)])
        }
    }

    var message: String {
        guard game.phase == "Playing" else {
            return ""
        }
        return game.lastTrickWinner.map { texts.t("{name} won the trick", ["name": name($0)]) } ?? ""
    }

    var head: String {
        "\(texts.t("Hand {n}", ["n": game.handNumber])) · \(texts.t("To {n} points", ["n": game.target]))"
    }

    /// A player's tags at the table: dealer while bidding, their bid, and the tricks they took (Giving cards instead while
    /// they give cards to their partner).
    func facts(_ seat: Int) -> [(text: String, isBid: Bool)] {
        guard let player = game.player(seat) else {
            return []
        }
        var facts: [(String, Bool)] = []
        if game.dealer == seat && game.phase == "Bidding" {
            facts.append((texts.t("Dealer"), false))
        }
        facts.append((player.bid == nil ? "…" : texts.t("Bid: {bid}", ["bid": bidText(player)]), true))
        if game.phase == "Exchanging" && player.toGive > 0 {
            facts.append((texts.t("Giving cards"), false))
        } else if game.phase != "Bidding" {
            facts.append((texts.t("Tricks: {n}", ["n": player.tricks]), false))
        }
        return facts
    }

    /// A team's players on a TV, the one at the top or on the left first (the North or West line), then the other.
    func tvSeats(_ team: SpadesState.Team) -> [Int] {
        let first = team.seats.first { $0 == 1 || $0 == 2 } ?? team.seats.first ?? 0
        return [first] + team.seats.filter { $0 != first }
    }

    /// A seat's compass point on a TV, which sees the table from seat 0 at the bottom (`tableSeats` in tricks.js).
    func compass(_ seat: Int) -> String {
        texts.t(["South:", "West:", "North:", "East:"][seat % 4])
    }

    /// A team's bid in the teams' table: the sum of its bids, or … until both have bid.
    func teamBid(_ team: SpadesState.Team) -> String {
        let bids = team.seats.map { game.player($0)?.bid }
        return bids.contains { $0 == nil } ? "…" : String(bids.compactMap { $0 }.reduce(0, +))
    }

    func teamTricks(_ team: SpadesState.Team) -> Int {
        team.seats.compactMap { game.player($0)?.tricks }.reduce(0, +)
    }

    /// After a hand, a team's tags: its bid made or missed, its Nil bids, a bag penalty and the winner.
    func resultTags(_ result: SpadesState.TeamResult) -> [(text: String, good: Bool)] {
        var tags: [(String, Bool)] = [(texts.t(result.made ? "Bid made" : "Bid missed"), result.made)]
        for nilBid in game.lastResult?.nils ?? [] where game.player(nilBid.seat)?.team == result.team {
            let key = nilBid.blind ? (nilBid.made ? "{name}: Blind Nil made" : "{name}: Blind Nil missed")
                : (nilBid.made ? "{name}: Nil made" : "{name}: Nil missed")
            tags.append((texts.t(key, ["name": name(nilBid.seat)]), nilBid.made))
        }
        if result.bagPenalty {
            tags.append((texts.t("10 bags: −100"), false))
        }
        if game.winner == result.team {
            tags.append(("🏆 \(texts.t("Winner"))", true))
        }
        return tags
    }

    func resultPoints(_ result: SpadesState.TeamResult) -> String {
        "\(texts.t("Bid {bid}, took {tricks}", ["bid": result.bid, "tricks": result.tricks])) · \(result.points >= 0 ? "+" : "")\(result.points) · "
            + texts.t("{n} points", ["n": result.score])
    }
}
