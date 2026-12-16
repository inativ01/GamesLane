import Foundation

/// Final Card's public state (`FinalCardState` in Sessions/FinalCardSession.cs). Seats are session seats. Cards are
/// short text: a color letter (R, Y, G or B) and a value ("0" to "9", "S", "R", "+2", "+" or "*"), or "W" and a value
/// for the cards without a color ("W", "W+4", "W*", "WC", "W+3" or "W+3X"). Colors are "Red", "Yellow", "Green" and
/// "Blue". `events` are what the last action did.
struct FinalCardState: Decodable, Equatable {
    struct Player: Decodable, Equatable {
        let seat: Int
        let cardCount: Int
        let score: Int
        let handSize: Int
        let finished: Int?
        let protected: Bool
        let penaltyCards: Int
    }

    struct Event: Decodable, Equatable {
        let seat: Int
        let kind: String
        let card: String?
        let count: Int
        let color: String?
        let bySeat: Int?
    }

    struct Result: Decodable, Equatable {
        let seat: Int
        let points: Int
    }

    let style: String
    let end: String
    let handNumber: Int
    let phase: String
    let turn: Int
    let direction: Int
    let topCard: String
    let color: String
    let drawPile: Int
    let waitingForPenalty: Bool
    let anyCard: Bool
    let players: [Player]
    let events: [Event]
    let actions: Int
    let lastResult: Result?
    let winner: Int?
    let shuffles: Int

    func player(_ seat: Int) -> Player? {
        players.first { $0.seat == seat }
    }

    static let suits: [Character: String] = ["R": "♥", "Y": "♦", "G": "♣", "B": "♠"]
    private static let colors: [Character: String] = ["R": "Red", "Y": "Yellow", "G": "Green", "B": "Blue"]
    private static let colorlessFaces = ["W": "COLOR", "+4": "+4", "*": "STAR", "C": "CROWN", "+3": "+3", "+3X": "+3X"]

    /// A card's color ("Wild" for the cards without one) and value.
    static func parse(_ card: String) -> (color: String, value: String) {
        guard let first = card.first, first != "W" else {
            return ("Wild", card == "W" ? "W" : String(card.dropFirst()))
        }
        return (colors[first] ?? "", String(card.dropFirst()))
    }

    /// The GamesLane card a card is drawn as (`finalCard` in final-card.js): "R7" is 7♥, "R*" is a red star, "W" COLOR,
    /// "W*" a transparent star, "WC" CROWN and "W+4" +4.
    static func face(_ card: String) -> String {
        let (color, value) = parse(card)
        if color == "Wild" {
            return colorlessFaces[value] ?? value
        }
        return (value == "*" ? "STAR" : value) + (card.first.flatMap { suits[$0] } ?? "")
    }
}

/// What the Final Card screen says, as an observer sees it on the page (`final-card.js` is the reference): the status,
/// what the last action did, and the cards' and colors' names. Colors and cards named in a text are marked
/// (`\u{1}Red\u{2}Red ♥ 7\u{3}`) to be shown as labels in their color (see `parts`).
struct FinalCardTexts {
    private static let valueNames = ["S": "Stop", "R": "Change Direction", "+": "Plus", "*": "Star"]
    private static let colorlessNames = ["W": "Change Color", "+4": "Change Color +4", "*": "Transparent Star", "C": "Crown", "+3": "+3", "+3X": "+3 Breaker"]

    let game: FinalCardState
    let state: SessionState
    let texts: Texts

    func name(_ seat: Int?) -> String {
        seat.flatMap(state.name) ?? texts.t("Seat {n}", ["n": (seat ?? 0) + 1])
    }

    /// A color's name with its suit as text, e.g. "Red ♥".
    func colorText(_ color: String) -> String {
        "\(texts.t(color)) \(color.first.flatMap { FinalCardState.suits[$0] } ?? "")\u{FE0E}"
    }

    func cardName(_ card: String) -> String {
        let (color, value) = FinalCardState.parse(card)
        if color == "Wild" {
            return texts.t(Self.colorlessNames[value] ?? value)
        }
        return texts.t("{color} {value}", ["color": colorText(color), "value": Self.valueNames[value].map { texts.t($0) } ?? value])
    }

    static func marked(_ color: String, _ text: String) -> String {
        "\u{1}\(color)\u{2}\(text)\u{3}"
    }

    func markedColor(_ color: String) -> String {
        Self.marked(color, colorText(color))
    }

    func markedCardName(_ card: String) -> String {
        card.first == "W" ? cardName(card) : Self.marked(FinalCardState.parse(card).color, cardName(card))
    }

    /// A marked text's parts: plain text, and text to show as a label in a color.
    static func parts(_ text: String) -> [(text: String, color: String?)] {
        var parts: [(String, String?)] = []
        var rest = Substring(text)
        while let start = rest.firstIndex(of: "\u{1}"), let middle = rest[start...].firstIndex(of: "\u{2}"),
              let end = rest[middle...].firstIndex(of: "\u{3}") {
            if start > rest.startIndex {
                parts.append((String(rest[..<start]), nil))
            }
            parts.append((String(rest[rest.index(after: middle)..<end]), String(rest[rest.index(after: start)..<middle])))
            rest = rest[rest.index(after: end)...]
        }
        if !rest.isEmpty {
            parts.append((String(rest), nil))
        }
        return parts
    }

    var status: String {
        if game.phase == "GameOver" {
            return "🏆 " + (game.end == "Score"
                ? texts.t("{name} wins with {n} points!", ["name": name(game.winner), "n": game.winner.flatMap(game.player)?.score ?? 0])
                : texts.t("{name} wins!", ["name": name(game.winner)]))
        }
        if game.phase == "HandOver", let result = game.lastResult {
            return "🏁 " + texts.t("{name} wins hand {n} and scores {points} points",
                                   ["name": name(result.seat), "n": game.handNumber, "points": result.points])
        }
        if game.waitingForPenalty {
            let owing = game.players.filter { $0.penaltyCards > 0 }.map { name($0.seat) }
            return "⏳ " + texts.t("Waiting for {name} to draw cards", ["name": owing.joined(separator: ", ")])
        }
        return "⏳ " + texts.t("Waiting for {name}", ["name": name(game.turn)])
    }

    func eventText(_ event: FinalCardState.Event) -> String {
        let values: [String: Any] = ["name": name(event.seat), "n": event.count, "by": name(event.bySeat),
                                     "card": event.card.map(markedCardName) ?? "", "color": event.color.map(markedColor) ?? ""]
        switch event.kind {
        case "TurnedUp": return texts.t("{card} is turned up", values)
        case "Played": return texts.t(event.color == nil ? "{name} played {card}" : "{name} played {card} and chose {color}", values)
        case "Drew":
            return event.count == 0 ? texts.t("There are no cards left to draw")
                : texts.t(event.count == 1 ? "{name} drew a card" : "{name} drew {n} cards", values)
        case "Penalty": return texts.cards("{name} must draw {n} cards", event.count, values)
        case "Skipped": return texts.t("{name} misses a turn", values)
        case "Passed": return texts.t("{name} kept the card", values)
        case "CalledFinalCard": return texts.t("{name} called Final Card!", values)
        case "ClosedStar": return texts.t("{name} closed the Star", values)
        case "Caught": return texts.cards("{by} caught {name} without Final Card: {name} must draw {n} cards", event.count, values)
        case "ChallengeWon": return texts.cards("{name} challenged the Change Color +4 and was right: {by} draws {n} cards", event.count, values)
        case "ChallengeLost": return texts.cards("{name} challenged the Change Color +4 and was wrong: {name} draws {n} cards", event.count, values)
        case "NewCards": return texts.t("{name} played all their cards and got {n} new ones", values)
        case "Finished": return game.end == "Pyramid" ? texts.t("{name} finished in place {n}!", values) : ""
        default: return ""
        }
    }

    var message: String {
        game.events.map(eventText).sentences
    }

    /// The players beside the piles (see `PlayersBesidePiles`).
    var sides: (start: [FinalCardState.Player], end: [FinalCardState.Player]) {
        TVSides.split(game.players)
    }
}

/// How the players are put in the two columns beside the piles on a TV (`tvPlayerSides` in common.js): all in the column
/// at the start of the screen (its end in Hebrew) or, with more than 5, the second half in the other column.
enum TVSides {
    static let firstColumnPlayers = 5

    static func split<T>(_ players: [T]) -> (start: [T], end: [T]) {
        let start = players.count > firstColumnPlayers ? (players.count + 1) / 2 : players.count
        return (Array(players.prefix(start)), Array(players.dropFirst(start)))
    }
}
