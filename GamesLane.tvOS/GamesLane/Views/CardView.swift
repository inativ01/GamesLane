import SwiftUI

/// A playing card such as "10♥" in the new GamesLane style (`cardElement` in common.js): rank and suit in block letters
/// in the top left and bottom right corners, the suit's faint silhouette with the rank drawn as a road in the middle,
/// all in the suit's color. "JOKER" is the joker; nil is a face-down card. Also Final Card's cards: "0♥" to "9♥", "S♥"
/// (Skip), "R♥" (Reverse), "+2♥", "+♥", "STAR♥" (a star-shaped road), and like the joker "COLOR", "+4", "+3", "+3X"
/// (crossed out), "STAR" (a transparent star-shaped road) and "CROWN". Everything is sized from `size`, the card's font size (the card
/// is 2.6 × 3.9 of it). The cards follow the `cardLook` of the environment: in black and red, or Byron Knoll's classic
/// cards, which have no pictures for Final Card's cards, so those stay GamesLane cards, or a tile (`TileView`) in the card's
/// place.
struct CardView: View {
    let text: String?
    var size: CGFloat = 30
    @Environment(\.cardLook) private var look

    private var twoColors: Bool { look.twoColors }

    /// How far the corner's rank and suit are from the card's edges, in card sizes: 0.2 of the corner's font (0.55), as
    /// `.card-corner` has it in styles.css.
    static var cornerInset: CGFloat { 0.2 * 0.55 }

    static let jokerColors: [Color] = [Color(hex: 0xD62828), Color(hex: 0x23913A), Color(hex: 0xE5A400), Color(hex: 0x1D5BD6)]

    var body: some View {
        if look.tiles {
            TileView(face: text, size: 1.5 * size).frame(width: 2.6 * size, height: 3.9 * size)
        } else {
            card
        }
    }

    private var card: some View {
        let shape = RoundedRectangle(cornerRadius: 0.3 * size)
        return ZStack {
            if let text, let picture = look.classicPicture(text) {
                Color.white
                Image(picture).resizable().scaledToFit()
            } else if let text {
                shape.fill(LinearGradient(stops: [.init(color: .white, location: 0.6), .init(color: Color(hex: 0xF3EEE6), location: 1)],
                                          startPoint: UnitPoint(x: 0.33, y: 0), endPoint: UnitPoint(x: 0.67, y: 1)))
                switch text {
                case "JOKER", "COLOR":
                    jokerCard(word: text) {
                        Image("Logo").resizable().scaledToFit().frame(width: 2.15 * size, height: 2.15 * size)
                    }
                case "+4", "+3", "+3X":
                    plusDraw(text)
                case "STAR":
                    jokerCard(word: "★", transparentStar: true) {
                        CardShapes.road("STAR").map { RoadView(road: $0, color: CardShapes.ink, size: size) }
                    }
                case "CROWN":
                    crown
                default:
                    face(text)
                }
            } else {
                Image("CardBack").resizable().scaledToFill()
            }
        }
        .frame(width: 2.6 * size, height: 3.9 * size)
        .clipShape(shape)
        .overlay(shape.stroke(.black.opacity(text == nil ? 0 : 0.1), lineWidth: 1))
        .shadow(color: .black.opacity(0.3), radius: 2.5, y: 2)
        .environment(\.layoutDirection, .leftToRight)
        .accessibilityLabel(text ?? "")
    }

    private func face(_ text: String) -> some View {
        let suit = text.last ?? " "
        let rank = String(text.dropLast())
        let color = twoColors ? Self.twoColorSuit(suit) : (CardShapes.suitColors[suit] ?? CardShapes.ink)
        return ZStack {
            if CardShapes.suit(suit) != nil {
                SuitShape(suit: suit).fill(color.opacity(0.2)).frame(width: 2.5 * size, height: 2.5 * size)
            }
            if let road = CardShapes.road(rank) {
                RoadView(road: road, color: color, size: size)
            } else {
                Text(rank).font(.system(size: 1.4 * size, weight: .black)).foregroundStyle(color)
            }
            corner(rank, suit, color)
                .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .topLeading)
                .padding(Self.cornerInset * size)
            corner(rank, suit, color)
                .rotationEffect(.degrees(180))
                .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .bottomTrailing)
                .padding(Self.cornerInset * size)
        }
    }

    static func twoColorSuit(_ suit: Character) -> Color {
        suit == "♥" || suit == "♦" ? CardLook.red : CardShapes.ink
    }

    private func corner(_ rank: String, _ suit: Character, _ color: Color) -> some View {
        let font = 0.55 * size
        return VStack(spacing: 0.06 * font) {
            Text(CardShapes.rankLabels[rank] ?? rank)
                .font(.system(size: font, weight: .bold))
                .kerning(-0.04 * font)
            if CardShapes.suit(suit) != nil {
                SuitShape(suit: suit).frame(width: 0.8 * font, height: 0.8 * font)
            } else {
                Text(String(suit)).font(.system(size: 0.8 * font, weight: .black))
            }
        }
        .foregroundStyle(color)
        .fixedSize()
    }

    // A joker-like card: a faint octagon in the four suit colors with `centre` on it (e.g. the GamesLane logo), and `word`
    // written downwards in the top left and (upside down) bottom right corners, each character in a suit color in turn.
    private func jokerCard<Centre: View>(word: String, transparentStar: Bool = false, @ViewBuilder centre: () -> Centre) -> some View {
        ZStack {
            Octagon(twoColors: twoColors).opacity(transparentStar ? 0.55 : 0.28).frame(width: 2.6 * size, height: 2.6 * size)
            centre()
            corners(jokerWord(word), top: 0.22 * 0.34, side: 0.2 * 0.34)
        }
    }

    private func jokerWord(_ word: String) -> some View {
        let colors = twoColors ? CardLook.blackAndRed : Self.jokerColors
        return VStack(spacing: -0.05 * 0.34 * size) {
            ForEach(Array(word.enumerated()), id: \.offset) { index, character in
                Text(String(character))
                    .font(.system(size: 0.34 * size, weight: .black))
                    .foregroundStyle(colors[index % colors.count])
            }
        }
        .fixedSize()
    }

    // `word` in the top left and, upside down, in the bottom right corner (`bottom` there, if it differs), `top` and `side`
    // card sizes from the edges: as the page's `em`s, which are the word's own font size's.
    private func corners<Word: View, Bottom: View>(_ word: Word, _ bottom: Bottom, top: CGFloat, side: CGFloat) -> some View {
        ZStack {
            word
                .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .topLeading)
                .padding(.top, top * size).padding(.leading, side * size)
            bottom
                .rotationEffect(.degrees(180))
                .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .bottomTrailing)
                .padding(.bottom, top * size).padding(.trailing, side * size)
        }
    }

    private func corners<Word: View>(_ word: Word, top: CGFloat, side: CGFloat) -> some View {
        corners(word, word, top: top, side: side)
    }

    // Wild Draw Four and the +3 cards: the octagon with a road "+4" or "+3" in the middle, and "+4" or "+3" across the
    // corners, red and green in the top left, blue and yellow in the bottom right; a crossed-out +3 has a red slash across
    // the middle, and a yellow and a green one through the corners.
    private func plusDraw(_ text: String) -> some View {
        let rank = String(text.prefix(2))
        let crossed = text == "+3X"
        func word(_ colors: [Color], slash: Color) -> some View {
            HStack(spacing: -0.04 * 0.55 * size) {
                ForEach(Array(rank.enumerated()), id: \.offset) { index, letter in
                    Text(String(letter)).font(.system(size: 0.55 * size, weight: .bold)).foregroundStyle(colors[index])
                }
            }
            .fixedSize()
            .overlay {
                if crossed {
                    Capsule().fill(slash).frame(height: 0.14 * 0.55 * size).padding(.horizontal, -0.06 * size)
                        .overlay(Capsule().stroke(.white, lineWidth: 0.04 * 0.6 * size))
                        .rotationEffect(.degrees(-35))
                }
            }
        }
        let colors = Self.jokerColors
        return ZStack {
            Octagon().opacity(0.28).frame(width: 2.6 * size, height: 2.6 * size)
            CardShapes.road(rank).map { RoadView(road: $0, color: CardShapes.ink, size: size, crossed: crossed) }
            corners(word([colors[0], colors[1]], slash: colors[2]), word([colors[3], colors[2]], slash: colors[1]), top: 0.2 * 0.55, side: 0.2 * 0.55)
        }
    }

    // The crown: the octagon with a crown rimmed in gold in the middle, and a gold ♛ in the corners.
    private var crown: some View {
        ZStack {
            Octagon().opacity(0.28).frame(width: 2.6 * size, height: 2.6 * size)
            CardShapes.road("CROWN").map { RoadView(road: $0, color: Theme.gold, size: size) }
            corners(Text("♛\u{FE0E}").font(.system(size: 0.6 * size)).foregroundStyle(Theme.gold).fixedSize(), top: 0.2 * 0.6, side: 0.2 * 0.6)
        }
    }
}

/// How cards are drawn: the cards in this game and the card colors of the user whose games the TV shows (`TvViewer`).
/// GamesLane cards in four colors by default.
struct CardLook: Equatable {
    /// Byron Knoll's classic cards rather than GamesLane cards.
    var classic = false
    /// Black clubs and spades and red hearts and diamonds rather than four suit colors.
    var twoColors = false
    /// Tiles, in colors of their own, rather than cards.
    var tiles = false

    static let red = Color(hex: 0xC0281B)
    static let blackAndRed: [Color] = [red, CardShapes.ink]

    init(classic: Bool = false, twoColors: Bool = false, tiles: Bool = false) {
        self.classic = classic
        self.twoColors = twoColors
        self.tiles = tiles
    }

    /// The viewer's cards, or the default ones without a viewer or for unknown values.
    init(_ viewer: TvViewer?) {
        self.init(classic: viewer?.cards == "Classic", twoColors: viewer?.cardColors == "BlackRed", tiles: viewer?.cards == "Tiles")
    }

    private static let ranks: [String: String] = ["2": "2", "3": "3", "4": "4", "5": "5", "6": "6", "7": "7", "8": "8", "9": "9",
                                                  "10": "10", "J": "jack", "Q": "queen", "K": "king", "A": "ace"]
    private static let suits: [Character: String] = ["♣": "clubs", "♦": "diamonds", "♥": "hearts", "♠": "spades"]

    /// The picture of a classic card in the assets (`ByronKnoll/<name>`, as `bkCardImagePath` in common.js), or nil for
    /// GamesLane cards and the cards it has no picture for. The pictures in four colors end with `_four` (hearts are the
    /// same in both).
    func classicPicture(_ text: String) -> String? {
        guard classic else { return nil }
        let four = twoColors ? "" : "_four"
        if text == "JOKER" { return "ByronKnoll/black_joker\(four)" }
        guard let suitCharacter = text.last, let suit = Self.suits[suitCharacter] else { return nil }
        guard let name = Self.ranks[String(text.dropLast())] else { return nil }
        return "ByronKnoll/\(name)_of_\(suit)\(suit == "hearts" ? "" : four)"
    }
}

extension EnvironmentValues {
    /// How the cards below are drawn (see `CardLook`).
    @Entry var cardLook = CardLook()
}

/// Eight slices from the middle in the four suit colors in turn (the joker's silhouette).
struct Octagon: View {
    var twoColors = false

    var body: some View {
        Canvas { context, size in
            let colors = twoColors ? CardLook.blackAndRed : CardView.jokerColors
            let scale = min(size.width, size.height) / 100
            func corner(_ i: Int) -> CGPoint {
                let angle = (22.5 + 45 * Double(i)) * .pi / 180
                return CGPoint(x: (50 + 48 * cos(angle)) * scale, y: (50 + 48 * sin(angle)) * scale)
            }
            for i in 0..<8 {
                var slice = Path()
                slice.move(to: CGPoint(x: 50 * scale, y: 50 * scale))
                slice.addLine(to: corner(i))
                slice.addLine(to: corner(i + 1))
                slice.closeSubpath()
                context.fill(slice, with: .color(colors[i % colors.count]))
            }
        }
    }
}

/// A shared slot: one card, or the 2 or 3 cards that replaced a joker, stacked in one column in a gold frame, each
/// covering the one before it except its top, at a slight angle; tiles lie side by side instead.
struct CardSlotView: View {
    let cards: [String]?
    var size: CGFloat = 30
    @Environment(\.cardLook) private var look

    /// The size, at most `largest`, at which `slots` fit side by side in `width`, `spacing` apart.
    static func size(of slots: [[String]?], tiles: Bool, largest: CGFloat, width: CGFloat, spacing: CGFloat) -> CGFloat {
        let widths = slots.map { cards -> CGFloat in
            let count = CGFloat(cards?.count ?? 1)
            if count <= 1 { return 2.6 }
            return (tiles ? 2.75 * count - 0.15 : 2.6) + 0.3
        }
        return min(largest, (width - spacing * CGFloat(slots.count - 1)) / widths.reduce(0, +))
    }

    var body: some View {
        if let cards, cards.count > 1 {
            let layout = look.tiles ? AnyLayout(HStackLayout(spacing: 0.15 * size)) : AnyLayout(VStackLayout(spacing: -2.4 * size))
            layout {
                ForEach(Array(cards.enumerated()), id: \.offset) { index, card in
                    CardView(text: card, size: size).rotationEffect(.degrees(look.tiles || index == 0 ? 0 : index == 1 ? 5 : -5))
                }
            }
            .padding(0.15 * size)
            .background(Theme.gold.opacity(0.25), in: RoundedRectangle(cornerRadius: 0.4 * size))
            .overlay(RoundedRectangle(cornerRadius: 0.4 * size).stroke(Theme.gold, lineWidth: 2))
        } else {
            CardView(text: cards?.first, size: size)
        }
    }
}
