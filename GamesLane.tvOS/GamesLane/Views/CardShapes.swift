import SwiftUI

/// The shapes of the GamesLane cards, from common.js: the suits in a 100 × 100 box (`SUIT_SHAPES`), the ranks as
/// script roads in a 60 × 80 box (`ROAD_RANKS`), the plus and digit ranks side by side (`WIDE_ROAD_RANKS`), and the crown
/// in its own box (`BOXED_ROADS`).
enum CardShapes {
    static let suitColors: [Character: Color] = [
        "♥": Color(hex: 0xD62828),
        "♣": Color(hex: 0x23913A),
        "♦": Color(hex: 0xE5A400),
        "♠": Color(hex: 0x1D5BD6),
    ]

    static let ink = Color(hex: 0x1D1A17)

    static func star() -> Path {
        let points: [(CGFloat, CGFloat)] = [
            (50, 4), (61, 37), (96, 37), (68, 58), (79, 92),
            (50, 71), (21, 92), (32, 58), (4, 37), (39, 37),
        ]
        var path = Path()
        path.move(to: CGPoint(x: points[0].0, y: points[0].1))
        for point in points.dropFirst() {
            path.addLine(to: CGPoint(x: point.0, y: point.1))
        }
        path.closeSubpath()
        return path
    }

    static let roadRanks: [String: String] = [
        "A": "M4 74C19 50 33 22 42 6C41 28 43 52 46 74M17 48C28 44 40 46 49 42",
        "2": "M16 22C20 10 31 4 41 6C52 8 54 22 43 34C33 46 16 58 4 72C19 66 28 71 39 68",
        "3": "M17 16C25 6 42 2 48 12C52 22 39 34 27 36C41 36 51 46 44 60C37 74 14 78 4 68",
        "4": "M33 76C37 56 43 30 51 6C36 22 18 38 4 52C18 50 36 50 52 48",
        "5": "M57 6C46 8 34 8 26 8C22 18 18 28 14 38C30 30 49 34 46 52C42 70 20 78 6 70",
        "6": "M52 10C46 2 29 4 20 18C12 32 8 52 11 64C15 76 35 76 42 62C48 48 38 40 28 42C17 44 12 52 10 58",
        "7": "M14 10C26 8 46 8 61 6C45 24 28 48 17 74",
        "8": "M34 40C15 34 16 8 35 4C52 0 53 24 30 40C10 52 5 76 23 74C44 72 50 48 34 40",
        "9": "M48 22C48 8 29 4 21 16C12 28 18 40 30 38C41 36 46 28 48 22C45 44 35 66 15 74",
        "10": "M11 26C16 20 21 12 24 6C18 30 12 54 7 76M48 6C40 6 32 28 30 42C26 60 27 76 34 76C41 76 47 58 51 40C55 22 55 6 48 6Z",
        "J": "M32 10C41 4 53 4 54 8C48 32 38 58 26 70C16 80 3 76 3 64",
        "Q": "M37 6C21 6 10 28 8 42C4 60 12 72 24 72C38 72 49 56 52 40C56 22 51 6 37 6ZM20 60C27 64 34 72 45 76",
        "K": "M25 6C20 28 14 52 5 74M57 6C44 20 29 34 15 44C27 44 33 56 39 74",
        "0": "M37 6C23 6 12 28 9 44C6 62 11 76 23 76C35 76 46 58 50 40C54 22 51 6 37 6Z",
        "1": "M22 20C29 16 36 10 43 4C36 28 30 52 23 76",
        "S": "M30 12C14 12 6 26 6 40C6 56 18 68 30 68C46 68 54 54 54 40C54 24 44 12 30 12ZM13 58L47 22",
        "R": "M10 36C10 18 24 10 42 12M34 3L43 12L34 21M50 44C50 62 36 70 18 68M26 59L17 68L26 77",
        "+": "M4 40H56M30 12V68",
    ]

    /// How a rank shows in a card's corners: Skip and Reverse as symbols.
    static let rankLabels = ["S": "⊘", "R": "⇄", "STAR": "★"]

    static let plusRoad = "M4 40H30M17 27V53"
    /// The slash across a crossed-out +3, in the +3's box.
    static let crossOut = "M4 78L96 2"

    /// A rank's road: its parts (path data, moved right by an offset), its box, and its size as a multiple of the card's
    /// font size (`.card-road` in styles.css), or nil for a rank without one.
    struct Road {
        let parts: [(data: String, dx: CGFloat)]
        let viewBox: CGRect
        let width: CGFloat
        let height: CGFloat
    }

    static func road(_ rank: String) -> Road? {
        switch rank {
        case "CROWN":
            let parts = [
                "M14 66L6 24C16 34 24 40 30 40C36 32 44 20 50 8C56 20 64 32 70 40C76 40 84 34 94 24L86 66C66 71 34 71 14 66Z",
                "M0 14a4 4 0 1 0 8 0a4 4 0 1 0 -8 0M46 -2a4 4 0 1 0 8 0a4 4 0 1 0 -8 0M92 14a4 4 0 1 0 8 0a4 4 0 1 0 -8 0",
                "M47 50a3 3 0 1 0 6 0a3 3 0 1 0 -6 0",
            ]
            return Road(parts: parts.map { ($0, 0) }, viewBox: CGRect(x: -12, y: -14, width: 124, height: 100), width: 2.1, height: 1.7)
        case "+2", "+3", "+4":
            guard let digit = roadRanks[String(rank.dropFirst())] else {
                return nil
            }
            return Road(parts: [(plusRoad, 0), (digit, 40)], viewBox: CGRect(x: -6, y: -6, width: 112, height: 92), width: 2.1, height: 2.3)
        default:
            return roadRanks[rank].map { Road(parts: [($0, 0)], viewBox: CGRect(x: -6, y: -6, width: 72, height: 92), width: 1.8, height: 2.3) }
        }
    }

    /// A suit's shape in its 100 × 100 box, or nil for a suit without one (e.g. Poker Heist's suitless "★").
    static func suit(_ suit: Character) -> Path? {
        switch suit {
        case "♥":
            return SVGPath.path("M50 92C22 70 4 52 4 31C4 15 16 5 30 5C40 5 47 11 50 19C53 11 60 5 70 5C84 5 96 15 96 31C96 52 78 70 50 92Z")
        case "♦":
            return SVGPath.path("M50 3L88 50L50 97L12 50Z")
        case "♠":
            return SVGPath.path("M50 3C34 28 6 42 6 64C6 78 17 86 29 86C37 86 44 82 47 75L40 97H60L53 75C56 82 63 86 71 86C83 86 94 78 94 64C94 42 66 28 50 3Z")
        case "♣":
            var path = SVGPath.path("M46 52H54L62 96H38Z")
            for (x, y, r) in [(50.0, 29.0, 21.0), (27, 60, 21), (73, 60, 21), (50, 52, 14)] {
                path.addEllipse(in: CGRect(x: x - r, y: y - r, width: 2 * r, height: 2 * r))
            }
            return path
        default:
            return nil
        }
    }
}

/// A suit's shape scaled to its frame, filled in the current color.
struct SuitShape: Shape {
    let suit: Character

    func path(in rect: CGRect) -> Path {
        guard let path = CardShapes.suit(suit) else {
            return Path()
        }
        let scale = min(rect.width, rect.height) / 100
        return path.applying(CGAffineTransform(translationX: rect.midX - 50 * scale, y: rect.midY - 50 * scale).scaledBy(x: scale, y: scale))
    }
}

struct StarShape: Shape {
    func path(in rect: CGRect) -> Path {
        let scale = min(rect.width, rect.height) / 100
        return CardShapes.star().applying(CGAffineTransform(translationX: rect.midX - 50 * scale, y: rect.midY - 50 * scale).scaledBy(x: scale, y: scale))
    }
}

/// A rank drawn as a road (see `roadRank` in common.js): a dark kerb, a rim in the suit's color (or each part's own in
/// `rims`), black asphalt and a dashed yellow centre line, sized from `size` (the card's font size); a crossed-out +3
/// has a red slash edged in white across it.
struct RoadView: View {
    let road: CardShapes.Road
    let color: Color
    let size: CGFloat
    var rims: [Color] = []
    var crossed = false

    var body: some View {
        let width = road.width * size, height = road.height * size
        let scale = min(width / road.viewBox.width, height / road.viewBox.height)
        ZStack {
            layer(Color(hex: 0x3A2A10), 14 * scale)
            ForEach(road.parts.indices, id: \.self) { i in
                part(i).stroke(i < rims.count ? rims[i] : color, style: StrokeStyle(lineWidth: 12 * scale, lineCap: .round, lineJoin: .round))
            }
            layer(Color(hex: 0x1B1B1B), 7.5 * scale)
            ForEach(road.parts.indices, id: \.self) { i in
                part(i).stroke(Color(hex: 0xF5C518), style: StrokeStyle(lineWidth: 1.2 * scale, lineCap: .butt, dash: [3 * scale, 2.6 * scale]))
            }
            if crossed {
                let slash = SVGShape(data: CardShapes.crossOut, viewBox: road.viewBox)
                slash.stroke(.white, style: StrokeStyle(lineWidth: 15 * scale, lineCap: .round))
                slash.stroke(Color(hex: 0xD62828), style: StrokeStyle(lineWidth: 9 * scale, lineCap: .round))
            }
        }
        .frame(width: width, height: height)
        .shadow(color: .black.opacity(0.4), radius: 0.04 * size, y: 0.03 * size)
    }

    private func part(_ i: Int) -> some Shape {
        SVGShape(data: road.parts[i].data, viewBox: road.viewBox.offsetBy(dx: -road.parts[i].dx, dy: 0))
    }

    private func layer(_ color: Color, _ width: CGFloat) -> some View {
        ForEach(road.parts.indices, id: \.self) { i in
            part(i).stroke(color, style: StrokeStyle(lineWidth: width, lineCap: .round, lineJoin: .round))
        }
    }
}
