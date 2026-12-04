import SwiftUI

/// A game's screen on the TV, as its page shows it on a TV (`?display=tv`): the shared top line with the game's `facts`,
/// the status line with `extra` at its end, and `content` (`width` wide) scaled down to fit the room left.
struct GameScreen<Facts: View, Extra: View, Content: View>: View {
    static var width: CGFloat { 1860 }

    let state: SessionState
    let texts: Texts
    let server: URL
    let status: Text
    @ViewBuilder let facts: Facts
    @ViewBuilder let extra: Extra
    @ViewBuilder let content: Content
    var contentFillsAvailableHeight = false

    var body: some View {
        ZStack {
            Theme.background.ignoresSafeArea()
            VStack(alignment: .leading, spacing: 20) {
                GameHeader(state: state, texts: texts, server: server) {
                    Spacer()
                    facts.font(.system(size: 40, weight: .bold).monospacedDigit())
                }
                HStack(spacing: 24) {
                    status
                        .font(.system(size: 34, weight: .semibold))
                        .frame(maxWidth: .infinity, alignment: .leading)
                    extra
                }
                .padding(.horizontal, 28)
                .padding(.vertical, 14)
                .background(Theme.surfaceSoft, in: RoundedRectangle(cornerRadius: 18))
                FitToScreen(fillsAvailableHeight: contentFillsAvailableHeight) {
                    content.frame(width: Self.width)
                }
            }
            .foregroundStyle(Theme.ink)
            .padding(.horizontal, 20)
        }
    }
}

extension GameScreen where Extra == EmptyView {
    init(state: SessionState, texts: Texts, server: URL, status: Text, contentFillsAvailableHeight: Bool = false,
         @ViewBuilder facts: () -> Facts, @ViewBuilder content: () -> Content) {
        self.init(state: state, texts: texts, server: server, status: status, facts: facts, extra: { EmptyView() },
                  content: content, contentFillsAvailableHeight: contentFillsAvailableHeight)
    }
}

extension View {
    /// The green felt of the card tables (`.rp-top`, `.rp-table` and `.spit-table` in styles.css), with light text.
    func felt(padding: CGFloat = 24) -> some View {
        self.padding(padding)
            .background(EllipticalGradient(colors: [Color(hex: 0x2F6B45), Color(hex: 0x173F27)], center: UnitPoint(x: 0.5, y: 0.3),
                                           startRadiusFraction: 0, endRadiusFraction: 0.75),
                        in: RoundedRectangle(cornerRadius: 22))
            .foregroundStyle(.white)
    }
}

/// The light text on the felt (`#e9f2ea`).
extension Color {
    static let feltInk = Color(hex: 0xE9F2EA)
}

/// A small label in a player's line (`.rp-tag` in styles.css), in the colors of its kind.
struct Tag: View {
    enum Kind {
        case plain, rich, poor, finished, call, pass, giving, given, queen, yaniv, assaf, protected
    }

    let text: String
    var kind = Kind.plain

    var body: some View {
        let (background, ink, bold): (Color, Color, Bool) = switch kind {
        case .plain: (Theme.surfaceSoft, Theme.ink, false)
        case .rich: (Theme.gold, Theme.ink, false)
        case .poor: (Color(hex: 0xD9D2C6), Theme.ink, false)
        case .finished, .given: (Color(hex: 0xD6EFD9), Color(hex: 0x1F6B35), false)
        case .call: (Color(hex: 0xFFF3D6), Theme.ink, true)
        case .pass: (Theme.surfaceSoft, Theme.muted, false)
        case .giving: (Color(hex: 0xFFF3D6), Theme.ink, false)
        case .queen: (Color(hex: 0xDBE6FB), Color(hex: 0x1D5BD6), true)
        case .yaniv: (Theme.gold, Theme.ink, true)
        case .assaf: (Color(hex: 0xD7262E), .white, true)
        case .protected: (Color(hex: 0xD6EFD9), Theme.ink, false)
        }
        Text(text)
            .font(.system(size: 24, weight: bold ? .heavy : .semibold))
            .lineLimit(1)
            .padding(.horizontal, 12)
            .padding(.vertical, 3)
            .background(background, in: Capsule())
            .foregroundStyle(ink)
    }
}

/// A line of the players' table (`.rp-players li` in styles.css): `start` (the player and their tags) and `end` (e.g.
/// cards left and points) at equal widths, with `middle` (e.g. their last call) between them; the player to play is
/// outlined in gold, and a player out of the game faded.
struct PlayerRow<Start: View, Middle: View, End: View>: View {
    var turn = false
    var faded = false
    var background = Color.white.opacity(0.92)
    @ViewBuilder let start: Start
    @ViewBuilder let middle: Middle
    @ViewBuilder let end: End

    var body: some View {
        HStack(spacing: 12) {
            HStack(spacing: 12) { start }.frame(maxWidth: .infinity, alignment: .leading)
            middle
            HStack(spacing: 14) { end }.frame(maxWidth: .infinity, alignment: .trailing)
        }
        .font(.system(size: 28, weight: .semibold))
        .lineLimit(1)
        .padding(.horizontal, 16)
        .padding(.vertical, 8)
        .background(background, in: RoundedRectangle(cornerRadius: 14))
        .overlay(RoundedRectangle(cornerRadius: 14).strokeBorder(turn ? Theme.gold : .clear, lineWidth: 4))
        .foregroundStyle(Theme.ink)
        .opacity(faded ? 0.65 : 1)
    }
}

extension PlayerRow where Middle == EmptyView {
    init(turn: Bool = false, faded: Bool = false, @ViewBuilder start: () -> Start, @ViewBuilder end: () -> End) {
        self.init(turn: turn, faded: faded, start: start, middle: { EmptyView() }, end: end)
    }
}

/// The players' table under a card game (`.rp-table` in styles.css): its head (e.g. the round) and a line per player,
/// in two columns when there are more than four.
struct PlayersTable<Rows: View>: View {
    let head: String
    let count: Int
    @ViewBuilder let rows: Rows

    var body: some View {
        VStack(alignment: .leading, spacing: 12) {
            Text(head).font(.system(size: 28, weight: .bold))
            LazyVGrid(columns: Array(repeating: GridItem(.flexible(), spacing: 14), count: count > 4 ? 2 : 1), spacing: 10) {
                rows
            }
        }
        .felt(padding: 18)
    }
}

/// A player's chip in the score row (`showScores` in common.js): what comes before the name (e.g. a mark), the icon and
/// name, the score and an extra (e.g. a pip count); the seat to act is outlined.
struct ScoreChip<Before: View>: View {
    let state: SessionState
    let seat: Int
    let fallback: String
    let texts: Texts
    let server: URL
    let score: Int
    var extra: String? = nil
    var acting = false
    @ViewBuilder let before: Before

    var body: some View {
        HStack(spacing: 14) {
            before
            SeatLabel(seat: state.seat(seat), fallback: fallback, texts: texts, server: server, size: 40)
            Text(String(score)).font(.system(size: 34, weight: .heavy).monospacedDigit())
            if let extra {
                Text(extra).font(.system(size: 24)).foregroundStyle(Theme.muted)
            }
        }
        .font(.system(size: 30, weight: .semibold))
        .lineLimit(1)
        .padding(.horizontal, 20)
        .padding(.vertical, 8)
        .background(Color.white.opacity(0.7), in: Capsule())
        .overlay(Capsule().strokeBorder(acting ? Theme.primary : .clear, lineWidth: 3))
    }
}

/// A die's face showing `value` (1 to 6) as dots on a 3 by 3 grid, or a blank face for 0, in a rounded square of `size`.
struct DieFace: View {
    static let pips: [Int: [(Int, Int)]] = [
        1: [(1, 1)], 2: [(0, 0), (2, 2)], 3: [(0, 0), (1, 1), (2, 2)], 4: [(0, 0), (2, 0), (0, 2), (2, 2)],
        5: [(0, 0), (2, 0), (1, 1), (0, 2), (2, 2)], 6: [(0, 0), (2, 0), (0, 1), (2, 1), (0, 2), (2, 2)],
    ]

    let value: Int
    var size: CGFloat = 80
    var fill = Color.white
    var pip = Color(hex: 0x2B2420)
    var stroke = Color(hex: 0x2B2420)
    var lineWidth: CGFloat = 2.5
    var dashed = false

    var body: some View {
        let shape = RoundedRectangle(cornerRadius: 0.18 * size)
        ZStack {
            shape.fill(fill)
            shape.strokeBorder(stroke, style: StrokeStyle(lineWidth: lineWidth, dash: dashed ? [8, 6] : []))
            ForEach(Array((Self.pips[value] ?? []).enumerated()), id: \.offset) { _, spot in
                Circle()
                    .fill(pip)
                    .frame(width: 0.19 * size, height: 0.19 * size)
                    .offset(x: CGFloat(spot.0 - 1) * 0.28 * size, y: CGFloat(spot.1 - 1) * 0.28 * size)
            }
        }
        .frame(width: size, height: size)
        .shadow(color: .black.opacity(0.2), radius: 2, y: 2)
    }
}
