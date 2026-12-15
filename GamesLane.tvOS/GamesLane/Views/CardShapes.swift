import SwiftUI

/// The shapes of the GamesLane cards, from common.js: the suits in a 100 × 100 box (`SUIT_SHAPES`), the ranks as
/// script roads in a 60 × 80 box (`ROAD_RANKS`), the plus and digit ranks side by side (`WIDE_ROAD_RANKS`), and the Star
/// and crown in their own boxes (`BOXED_ROADS`).
enum CardShapes {
    static let suitColors: [Character: Color] = [
        "♥": Color(hex: 0xD62828),
        "♣": Color(hex: 0x23913A),
        "♦": Color(hex: 0xE5A400),
        "♠": Color(hex: 0x1D5BD6),
    ]

    static let ink = Color(hex: 0x1D1A17)

    static let starRoad = "M50 4L61 37L96 37L68 58L79 92L50 71L21 92L32 58L4 37L39 37Z"
    static let roadRanks: [String: String] = [
        "A": "M-2 72C-2 77 4 78 6 72C16 50 28 26 40 6C40 30 42 52 46 70C48 76 52 76 54 72M6 52C8 44 18 42 26 45C34 48 40 46 48 42",
        "2": "M20 24C13 26 9 19 14 13C20 5 35 3 43 8C52 14 50 28 40 38C30 48 16 58 5 72C18 66 30 76 42 72C48 70 52 66 55 62",
        "3": "M12 20C10 12 18 6 28 5C42 3 52 12 46 24C42 32 34 35 27 36C41 36 52 45 48 58C44 72 27 78 15 74C6 71 5 63 11 62",
        "4": "M40 76C42 56 44 30 48 6C34 22 18 40 6 54C22 52 40 52 57 50",
        "5": "M56 6C46 8 36 8 27 8C24 18 21 27 18 36C34 28 52 34 50 52C48 70 29 78 15 74C6 71 5 63 11 62",
        "6": "M50 12C46 4 34 2 24 12C14 24 10 44 12 60C14 74 30 78 40 68C50 58 46 42 34 40C24 38 16 46 14 54",
        "7": "M8 18C6 10 13 6 20 9C31 12 45 10 58 6C46 22 35 40 29 56C25 66 25 72 27 76",
        "8": "M32 38C18 33 17 14 29 8C41 2 54 11 47 23C41 33 27 40 19 50C11 61 18 76 32 74C47 72 50 50 32 38",
        "9": "M48 24C48 10 32 4 22 14C14 24 18 38 30 38C40 38 46 30 48 24C48 42 42 62 30 72C22 78 12 76 10 68",
        "10": "M7 24C13 20 19 14 23 6C19 30 14 54 10 76M46 6C36 6 30 28 28 44C26 62 30 76 38 76C46 76 52 58 54 40C56 22 54 6 46 6Z",
        "J": "M14 14C24 4 42 12 58 4M44 8C42 32 38 54 30 68C24 78 10 78 6 70C4 64 10 60 16 62",
        "Q": "M34 6C18 6 8 26 8 42C8 58 16 70 28 70C42 70 52 54 52 36C52 18 46 6 34 6ZM20 58C30 62 36 74 48 76C52 77 56 74 58 70",
        "K": "M24 6C20 28 14 52 6 72C4 78 -2 77 -2 72M54 10C50 2 42 8 36 14C28 24 20 34 12 44C24 42 30 52 34 66C36 74 42 78 51 72",
        "0": "M36 6C22 6 12 28 10 44C8 62 14 76 26 76C38 76 48 58 50 40C52 22 48 6 36 6Z",
        "1": "M20 22C28 18 36 12 42 4C38 28 34 52 30 76",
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
        case "STAR":
            return Road(parts: [(starRoad, 0)], viewBox: CGRect(x: -8, y: -8, width: 116, height: 116), width: 2.1, height: 2.1)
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
            return roadRanks[rank].map { Road(parts: [($0, 0)], viewBox: CGRect(x: -9, y: -9, width: 78, height: 98), width: 1.9, height: 2.4) }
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
            layer(Color(hex: 0x3A2A10), 17 * scale)
            ForEach(road.parts.indices, id: \.self) { i in
                part(i).stroke(i < rims.count ? rims[i] : color, style: StrokeStyle(lineWidth: 15 * scale, lineCap: .round, lineJoin: .round))
            }
            layer(Color(hex: 0x1B1B1B), 9.5 * scale)
            ForEach(road.parts.indices, id: \.self) { i in
                part(i).stroke(Color(hex: 0xF5C518), style: StrokeStyle(lineWidth: 1.3 * scale, lineCap: .butt, dash: [3 * scale, 2.6 * scale]))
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
