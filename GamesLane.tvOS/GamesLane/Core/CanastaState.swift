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

    /// A line of a team's head: a player, and at its end the team's name or its score.
    struct HeadLine: Equatable {
        enum End: Equatable {
            case team(String)
            case score(String)
        }

        let seat: Int
        let end: End
    }

    /// A team's head: a line per player, the first one ending with the team's name when the team has two players, and
    /// the last one with the team's score.
    func headLines(_ team: CanastaState.Team) -> [HeadLine] {
        team.seats.enumerated().map { index, seat in
            HeadLine(seat: seat, end: index == team.seats.count - 1
                ? .score(texts.t("{points} points", ["points": team.score]))
                : .team(texts.t("Team {n}", ["n": team.team + 1])))
        }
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

    static let smallestMeldCardSize: CGFloat = 10
    static let smallestPileCardSize: CGFloat = 20
    static let pilesHeadHeight: CGFloat = 80
    static let pileLabelHeight: CGFloat = 30
    static let pileLabelSpacing: CGFloat = 6
    static let pileSpacing: CGFloat = 12
    /// The piles' column's height apart from the cards: the round and the target, the piles' counts, Frozen under a
    /// frozen discard pile, and the spaces around the piles.
    static func pilesFixedHeight(frozen: Bool) -> CGFloat {
        pilesHeadHeight + 3 * pileSpacing + CGFloat(frozen ? 3 : 2) * (pileLabelSpacing + pileLabelHeight)
    }
    static let columnSpacing: CGFloat = 20
    static let feltPadding: CGFloat = 19
    static let headSpacing: CGFloat = 14
    static let meldSpacing: CGFloat = 14
    static let meldPadding: CGFloat = 11
    static let meldTextSpacing: CGFloat = 10
    static let meldFontSize: CGFloat = 27
    /// Room kept free in a row of melds, since their texts' widths are estimated.
    static let meldRowSlack: CGFloat = 12

    /// The columns' widths in `width`: the piles' column a fifth of it, and each team's column two fifths.
    static func columnWidths(_ width: CGFloat) -> (piles: CGFloat, team: CGFloat) {
        let room = max(width - 2 * columnSpacing, 0)
        return (0.2 * room, 0.4 * room)
    }

    /// The piles' card size: as large as lets both piles (2.6 × 3.9 card sizes each, one above the other) fill `room`,
    /// the inside of their column, as on the web TV.
    static func pileCardSize(in room: CGSize, frozen: Bool) -> CGFloat {
        let size = min((room.height - pilesFixedHeight(frozen: frozen)) / (2 * 3.9), room.width / 2.6)
        return max(size.rounded(.down), smallestPileCardSize)
    }

    /// The largest card size, from `largest` (the piles' size) down to `smallestMeldCardSize`, at which every team's melds
    /// (laid out in centred rows as FlowLayout) fit `room`, the part of its column under its players and result.
    static func meldCardSize(_ teams: [[MeldItem]], in room: CGSize, largest: CGFloat) -> CGFloat {
        var size = largest
        while size > smallestMeldCardSize
                && !teams.allSatisfy({ meldsHeight($0, size: size, width: room.width - meldRowSlack).map { $0 <= room.height } ?? false }) {
            size -= 1
        }
        return size
    }

    /// A team's melds' height at card size `size` in `width`, or nil when one of its melds is wider than that.
    static func meldsHeight(_ items: [MeldItem], size: CGFloat, width: CGFloat) -> CGFloat? {
        var rows = 0
        var x: CGFloat = 0
        for item in items {
            let itemWidth = meldWidth(item, size: size)
            if itemWidth > width {
                return nil
            }
            if rows == 0 || x + meldSpacing + itemWidth > width {
                rows += 1
                x = itemWidth
            } else {
                x += meldSpacing + itemWidth
            }
        }
        let rowHeight = 4.15 * size + 2 * meldPadding
        return items.isEmpty ? 1.4 * meldFontSize : CGFloat(rows) * rowHeight + CGFloat(max(rows - 1, 0)) * meldSpacing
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
            tags.append(texts.t("Concealed out: 200 bonus points"))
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
            return "🏁 " + texts.t("Round {n} is over", ["n": game.roundNumber])
        default:
            if let taking = game.takingDiscardSeat {
                return "⏳ " + texts.t("{name} is taking the discard pile", ["name": name(taking)])
            }
            return "⏳ " + texts.t("Waiting for {name}", ["name": name(game.turn)])
        }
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
