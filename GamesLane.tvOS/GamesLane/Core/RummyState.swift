import Foundation

/// Rummy's public state (`RummyState` in Sessions/RummySession.cs). Seats are session seats. Cards are short text such
/// as "7♥#2" or "JOKER#1": the card (as `CardView` draws it) and its copy. `table` holds the sets with the changes of the
/// player to play, of which `played` came from their hand this turn. `style` is "Tile" or "Classic" (with the discard
/// pile), `tiles` whether the viewer sees tiles (set by `GameView` from their `CardLook`, not by the server), and `values` ("Tile" or "Classic") whether a tile shows J, Q, K and
/// an ace as numbers or letters; `target` is nil for a single round. While the turn timer is paused (the player to play is disconnected),
/// `turnPausedSeconds` holds the seconds left and `turnEndsAt` is nil.
struct RummyState: Decodable, Equatable {
    struct CardSet: Decodable, Equatable {
        let cards: [String]
        let valid: Bool
    }

    struct Player: Decodable, Equatable {
        let seat: Int
        let cardCount: Int
        let opened: Bool
        let score: Int
    }

    /// The last turn: `cards` played (or drawn, for "Drew"), the card discarded, and the cards taken when it timed out.
    struct Action: Decodable, Equatable {
        let seat: Int
        let kind: String
        let cards: Int
        let discard: String?
        let drawn: Int?
    }

    struct ResultPlayer: Decodable, Equatable {
        let seat: Int
        let cards: [String]
        let penalty: Int
        let points: Int
        let score: Int
    }

    struct Result: Decodable, Equatable {
        let round: Int
        let winnerSeat: Int?
        let blocked: Bool
        let players: [ResultPlayer]
    }

    let style: String
    var tiles: Bool?
    let values: String?
    let opening: Int
    let target: Int?
    let turnSeconds: Int
    let roundNumber: Int
    let phase: String
    let turn: Int
    let hasDrawn: Bool
    let tookDiscard: String?
    let table: [CardSet]
    let changed: Bool
    let played: [String]
    let draftValue: Int
    let lastPlayed: [String]
    let deck: Int
    let discard: String?
    let players: [Player]
    let lastAction: Action?
    let actions: Int
    let turnEndsAt: Date?
    let turnPausedSeconds: Int?
    let lastResult: Result?
    let winners: [Int]

    var isClassic: Bool { style == "Classic" }
    var piece: RummyPiece { tiles == true ? .tile : .card }
    /// Whether a tile shows J, Q, K and an ace as 11, 12, 13 and 1 (the "Numbers 11, 12, 13" option), not as letters.
    var numbers: Bool { values != "Classic" }

    /// The same game shown as tiles or as cards.
    func shown(tiles: Bool) -> RummyState {
        var game = self
        game.tiles = tiles
        return game
    }

    func player(_ seat: Int) -> Player? {
        players.first { $0.seat == seat }
    }

    /// A card's own text, without its copy: "7♥#2" is "7♥", as `CardView` draws it.
    static func face(_ card: String) -> String {
        card.split(separator: "#").first.map(String.init) ?? card
    }
}

/// How the cards are shown, with their measures in card sizes (a CardView's `size`): playing cards that overlap, or
/// numbered tiles side by side (`.card-tile` in styles.css). `step` is from one card's start to the next one's in a set.
enum RummyPiece {
    case card, tile

    var width: CGFloat { self == .tile ? 1.7 : 2.6 }
    var height: CGFloat { self == .tile ? 2.3 : 3.9 }
    var step: CGFloat { self == .tile ? 1.8 : 0.9 }

    private static let numbers = ["A": "1", "J": "11", "Q": "12", "K": "13"]

    /// What a card's tile shows (`tileRank` in rummy.js): with `numbers`, "K♥" is "13"; otherwise "K".
    static func rank(_ face: String, numbers: Bool) -> String {
        let rank = String(face.dropLast())
        return numbers ? self.numbers[rank] ?? rank : rank
    }
}

/// What the Rummy screen says, as an observer sees it on the page (`rummy.js` is the reference): the status, what the
/// player to play is doing or did, the deck and first play, the turn timer, and the round's results.
struct RummyTexts {
    let game: RummyState
    let state: SessionState
    let texts: Texts

    func cardName(_ card: String) -> String {
        let face = RummyState.face(card)
        if face == "JOKER" {
            return texts.t("Joker")
        }
        return game.piece == .tile ? RummyPiece.rank(face, numbers: game.numbers) + face.suffix(1) : face
    }

    /// A text that says "card", in tiles when the viewer sees tiles (`tileText` in rummy.js): English swaps the word, and the
    /// other languages have the whole text again, under "Tiles: " and the text with cards.
    func words(_ text: String, _ values: [String: Any] = [:]) -> String {
        guard game.piece == .tile else {
            return texts.t(text, values)
        }
        if texts.code == "en" {
            return texts.t(text.replacingOccurrences(of: #"(?<!\{)\bcard"#, with: "tile", options: .regularExpression)
                .replacingOccurrences(of: #"\bCard"#, with: "Tile", options: .regularExpression), values)
        }
        let key = "Tiles: \(text)"
        return texts.t(texts.table[key] == nil ? text : key, values)
    }

    /// `words` for a text with a `{n} cards` count, in the singular when `n` is 1.
    func words(_ text: String, count n: Int, _ values: [String: Any]) -> String {
        words(n == 1 ? text.replacingOccurrences(of: "{n} cards", with: "1 card") : text, values)
    }

    func seatName(_ seat: Int) -> String {
        state.name(seat) ?? texts.t("Seat {n}", ["n": seat + 1])
    }

    var status: String {
        switch game.phase {
        case "GameOver":
            return "🏆 " + game.winners.map { texts.t("{name} wins!", ["name": seatName($0)]) }.joined(separator: " ")
        case "RoundOver":
            return "🏁 " + texts.t("Round {n} is over", ["n": game.roundNumber])
        default:
            return "⏳ " + texts.t("Waiting for {name}", ["name": seatName(game.turn)])
        }
    }

    /// While the player to play changes the table (or, in Classic, has drawn), that they do; otherwise what happened in
    /// the last turn.
    var message: String? {
        guard game.phase == "Playing" else {
            return nil
        }
        let name = seatName(game.turn)
        if game.changed {
            return texts.t("{name} is changing the table…", ["name": name])
        }
        if game.hasDrawn {
            return game.tookDiscard.map { words("{name} took {card} from the discard pile", ["name": name, "card": cardName($0)]) }
                ?? words("{name} drew a card", ["name": name])
        }
        guard let action = game.lastAction else {
            return nil
        }
        let values: [String: Any] = ["name": seatName(action.seat), "n": action.cards, "card": action.discard.map(cardName) ?? ""]
        switch action.kind {
        case "Played": return words("{name} played {n} cards", count: action.cards, values)
        case "Drew": return words("{name} drew a card", values)
        case "Passed": return texts.t("{name} passed", values)
        case "Discarded":
            return words(action.cards > 0 ? "{name} played {n} cards and discarded {card}" : "{name} discarded {card}", count: action.cards, values)
        case "TimedOut":
            let key = action.cards > 0 && action.discard != nil ? "{name}'s time ran out: they played {n} cards and discarded {card}"
                : action.cards > 0 ? "{name}'s time ran out: they played {n} cards"
                : action.discard != nil ? "{name}'s time ran out: they discarded {card}"
                : (action.drawn ?? 0) > 0 ? "{name}'s time ran out: they drew a card"
                : "{name}'s time ran out"
            return words(key, count: action.cards, values)
        default: return texts.t("{name}'s turn was skipped", values)
        }
    }

    /// The deck, and while the player to play has not made their first play, its points so far.
    var info: String {
        var parts = [texts.t("Deck: {n}", ["n": game.deck])]
        if game.phase == "Playing", game.opening > 0, game.player(game.turn)?.opened == false {
            parts.append(texts.t("First play: {n} of {total} points", ["n": game.draftValue, "total": game.opening]))
        }
        return parts.joined(separator: " · ")
    }

    /// Whether the turn timer is paused (the player to play is disconnected).
    var isPaused: Bool { game.phase == "Playing" && game.turnPausedSeconds != nil }

    /// The seconds left in the turn at `now` (while paused, the seconds it keeps), or nil without a timer (or before the
    /// server has started it).
    func secondsLeft(at now: Date) -> Int? {
        guard game.phase == "Playing" else {
            return nil
        }
        if let paused = game.turnPausedSeconds {
            return paused
        }
        guard let ends = game.turnEndsAt else {
            return nil
        }
        return max(0, Int(ends.timeIntervalSince(now).rounded(.up)))
    }

    static func clock(_ seconds: Int, paused: Bool = false) -> String {
        "\(paused ? "⏸" : "⏱") \(seconds / 60):\(String(format: "%02d", seconds % 60))"
    }

    /// The cards to mark (`markedCards` in rummy.js): those played from the hand during the draft, or until the player to
    /// play does something (changes the table, or draws), those the turn before played.
    var marked: Set<String> {
        if game.changed {
            return Set(game.played)
        }
        let acted = game.phase == "Playing" && game.hasDrawn
        guard !acted, let action = game.lastAction, action.cards > 0, action.kind != "Drew" else {
            return []
        }
        return Set(game.lastPlayed)
    }

    /// The players' table head: the round, and the target or One round.
    var round: String {
        let end = game.target.map { texts.t("To {n} points", ["n": $0]) } ?? texts.t("One round")
        return "\(texts.t("Round {n}", ["n": game.roundNumber])) · \(end)"
    }

    /// A result line's points: the points gained or lost, and the score after the round.
    func points(_ player: RummyState.ResultPlayer) -> String {
        "\(player.points > 0 ? "+" : "")\(player.points) · \(texts.t("{n} points", ["n": player.score]))"
    }

    /// The cards' size on the table (a CardView's `size`), and on the deck and the discard pile.
    /// The page's card size on a TV (`--rummy-card`, 4.8rem), and the smallest the TV shrinks the cards to.
    static let largestCardSize: CGFloat = 154
    static let smallestCardSize: CGFloat = 15
    /// The room around each set's cards, and between the sets.
    static let setPadding: CGFloat = 13
    static let setSpacing: CGFloat = 13
    /// The Classic piles' height beyond their cards (the label and the gap under the info line).
    static let pilesExtra: CGFloat = 8 + 34 + 13

    /// The largest card size, from `largestCardSize` down to `smallestCardSize`, at which the sets (`counts` cards each,
    /// rows of `piece`s as RummyCardRow, laid out in rows as FlowLayout), and in Classic the piles above them, fit `room`.
    static func tableCardSize(_ counts: [Int], piece: RummyPiece = .card, piles: Bool = false, in room: CGSize) -> CGFloat {
        var size = largestCardSize
        while size > smallestCardSize && !tableFits(counts, piece: piece, size: size, piles: piles, in: room) {
            size -= 1
        }
        return size
    }

    /// The height of the sets (and in Classic the piles) at card size `size` in `width`, as `tableCardSize` counts it.
    static func tableHeight(_ counts: [Int], piece: RummyPiece = .card, piles: Bool, size: CGFloat, width: CGFloat) -> CGFloat {
        let rows = tableRows(counts, piece: piece, size: size, width: width) ?? 0
        let sets = counts.isEmpty ? 0 : CGFloat(rows) * (piece.height * size + 2 * setPadding) + CGFloat(max(rows - 1, 0)) * setSpacing
        return sets + (piles ? piece.height * size + pilesExtra : 0)
    }

    private static func tableFits(_ counts: [Int], piece: RummyPiece, size: CGFloat, piles: Bool, in room: CGSize) -> Bool {
        tableRows(counts, piece: piece, size: size, width: room.width) != nil
            && tableHeight(counts, piece: piece, piles: piles, size: size, width: room.width) <= room.height
    }

    /// The rows the sets take at card size `size` in `width`, or nil when a set is wider than it.
    private static func tableRows(_ counts: [Int], piece: RummyPiece, size: CGFloat, width room: CGFloat) -> Int? {
        var rows = 0
        var x: CGFloat = 0
        for count in counts {
            let width = (piece.width + piece.step * CGFloat(max(count - 1, 0))) * size + 2 * setPadding
            if width > room {
                return nil
            }
            if rows == 0 || x + setSpacing + width > room {
                rows += 1
                x = width
            } else {
                x += setSpacing + width
            }
        }
        return rows
    }
}
