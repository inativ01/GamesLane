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

    func cardCount(_ seat: Int) -> Int {
        game.playersState.first { $0.seat == seat }?.cardCount ?? 0
    }

    /// A box on a team's side of the table: a label (only for red 3's, black 3's and a wild-card meld, since the cards
    /// show the other ranks), its cards (for a complete canasta, highlighted, only the card on top of its pile, its color
    /// showing the canasta's kind), and a meld's number of cards.
    struct MeldItem: Equatable {
        let label: String?
        let cards: [String]
        let stacked: Bool
        let note: String?
    }

    /// A team's red 3's, then its complete canastas, then its other melds, each from most cards to fewest.
    func items(_ team: CanastaState.Team) -> [MeldItem] {
        let threes: [MeldItem] = team.redThrees.isEmpty ? [] : [MeldItem(
            label: texts.t(game.variant == "ModernAmerican" ? "3's" : "Red 3's"), cards: team.redThrees, stacked: false, note: nil)]
        let melds = team.melds.enumerated().sorted { first, second in
            first.element.isCanasta != second.element.isCanasta ? first.element.isCanasta
                : first.element.cards.count != second.element.cards.count ? first.element.cards.count > second.element.cards.count
                : first.offset < second.offset
        }
        return threes + melds.map { entry in
            let meld = entry.element
            let label = meld.rank == 3 || meld.rank == 2 ? rank(meld.rank) : nil
            return MeldItem(label: label, cards: meld.isCanasta ? [Self.topCard(meld)] : meld.cards, stacked: meld.isCanasta,
                            note: "×\(meld.cards.count)")
        }
    }

    /// The card on top of a complete canasta squared up as at the table: a red natural card on a natural canasta, a
    /// black one on a mixed canasta.
    static func topCard(_ meld: CanastaState.Meld) -> String {
        let naturals = meld.cards.filter { card in
            let face = RummyState.face(card)
            return face != "JOKER" && !face.hasPrefix("2")
        }
        let red = { (card: String) in RummyState.face(card).hasSuffix("♥") || RummyState.face(card).hasSuffix("♦") }
        return naturals.first { red($0) == meld.isNatural } ?? naturals.first ?? meld.cards[0]
    }

    static let pileCardSize: CGFloat = 30
    static let smallestMeldCardSize: CGFloat = 10
    static let teamSpacing: CGFloat = 24
    static let teamPadding: CGFloat = 18
    static let teamHeadHeight: CGFloat = 52
    static let meldSpacing: CGFloat = 12
    static let meldPadding: CGFloat = 10
    static let meldTextSpacing: CGFloat = 8
    static let meldFontSize: CGFloat = 20

    /// The largest card size, from the piles' size down to `smallestMeldCardSize`, at which every team's boxes (laid out
    /// in rows as FlowLayout) fit its side of the table, `room`.
    static func meldCardSize(_ teams: [[MeldItem]], in room: CGSize) -> CGFloat {
        var size = pileCardSize
        while size > smallestMeldCardSize && !teams.allSatisfy({ teamFits($0, size: size, in: room) }) {
            size -= 1
        }
        return size
    }

    private static func teamFits(_ items: [MeldItem], size: CGFloat, in room: CGSize) -> Bool {
        let width = room.width - 2 * teamPadding
        var rows = 0
        var x: CGFloat = 0
        for item in items {
            let itemWidth = meldWidth(item, size: size)
            if itemWidth > width {
                return false
            }
            if rows == 0 || x + meldSpacing + itemWidth > width {
                rows += 1
                x = itemWidth
            } else {
                x += meldSpacing + itemWidth
            }
        }
        let rowHeight = 4.15 * size + 2 * meldPadding
        let height = teamHeadHeight + 12 + CGFloat(rows) * rowHeight + CGFloat(max(rows - 1, 0)) * meldSpacing
        return height + 2 * teamPadding <= room.height
    }

    // A box's width: its cards (overlapping as RummyCardRow, or a pile's top card and its edges), and its texts at about
    // 0.6 of the font size a character.
    static func meldWidth(_ item: MeldItem, size: CGFloat) -> CGFloat {
        let cards = item.stacked ? 2.84 * size : (2.6 + 0.9 * CGFloat(max(item.cards.count - 1, 0))) * size
        let texts = [item.label, item.note].compactMap { $0 }
        return cards + texts.reduce(0) { $0 + CGFloat($1.count) * 0.6 * meldFontSize + meldTextSpacing } + 2 * meldPadding
    }

    /// The round's result, shown between rounds (`renderResult` in canasta.js).
    var shownResult: CanastaState.Result? {
        guard game.phase != "Playing", let result = game.lastResult, result.round == game.roundNumber else {
            return nil
        }
        return result
    }

    /// A team's tags in the round's result: how it went out (concealed or with a special hand) and whether it won.
    func resultTags(_ team: CanastaState.Team) -> [String] {
        guard let result = shownResult else {
            return []
        }
        let out = result.outSeat.map(team.seats.contains) ?? false
        var tags: [String] = []
        if out && result.concealed {
            tags.append(texts.t("Concealed out: 200 bonus points."))
        }
        if out, let special = result.specialHand {
            tags.append(texts.t("Special hand: {hand}", ["hand": texts.t(Self.specialHands[special] ?? special)]))
        }
        if team.seats.contains(where: game.winners.contains) {
            tags.append("🏆 \(texts.t("Winner"))")
        }
        return tags
    }

    /// A team's points gained or lost in the round's result, and its score.
    func resultPoints(_ team: CanastaState.Team) -> String {
        guard let result = shownResult, team.team < result.points.count, team.team < result.scores.count else {
            return ""
        }
        let points = result.points[team.team]
        return "\(points > 0 ? "+" : "")\(points) · \(texts.t("{n} points", ["n": result.scores[team.team]]))"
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
        case 3: return texts.t("Black 3's")
        case 11: return "J"
        case 12: return "Q"
        case 13: return "K"
        case 14: return "A"
        default: return String(rank)
        }
    }
}
