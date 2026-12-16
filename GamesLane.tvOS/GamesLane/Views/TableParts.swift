import SwiftUI

/// A game's screen on the TV, as its page shows it on a TV (`?display=tv`): the shared top bar, the status bar with
/// `extra` after the status and the `scores` row under it (for the games whose page shows its scores there), and
/// `content` (`width` wide) scaled down to fit the room left.
struct GameScreen<Extra: View, Scores: View, Content: View>: View {
    static var width: CGFloat { 1860 }
    /// The gap between a column at the screen's start and the rest, and the column's width: a quarter of the screen's
    /// (`.rp-table` of the trick-taking games in styles.css, on a TV).
    static var columnSpacing: CGFloat { 24 }
    static var sideWidth: CGFloat { (width - columnSpacing) / 4 }

    let state: SessionState
    let texts: Texts
    let server: URL
    let status: Text
    @ViewBuilder let extra: Extra
    @ViewBuilder let scores: Scores
    @ViewBuilder let content: Content
    var contentFillsAvailableHeight = false

    var body: some View {
        ZStack {
            Theme.background.ignoresSafeArea()
            VStack(spacing: 20) {
                ScreenTop(state: state, texts: texts, server: server, status: status, extra: { extra }, scores: { scores })
                FitToScreen(fillsAvailableHeight: contentFillsAvailableHeight) {
                    content.frame(width: Self.width)
                }
                .padding(.horizontal, 30)
            }
            .foregroundStyle(Theme.ink)
            .ignoresSafeArea()
        }
    }
}

extension GameScreen where Extra == EmptyView, Scores == EmptyView {
    init(state: SessionState, texts: Texts, server: URL, status: Text, contentFillsAvailableHeight: Bool = false,
         @ViewBuilder content: () -> Content) {
        self.init(state: state, texts: texts, server: server, status: status, extra: { EmptyView() }, scores: { EmptyView() },
                  content: content, contentFillsAvailableHeight: contentFillsAvailableHeight)
    }
}

extension GameScreen where Scores == EmptyView {
    init(state: SessionState, texts: Texts, server: URL, status: Text, contentFillsAvailableHeight: Bool = false,
         @ViewBuilder content: () -> Content, @ViewBuilder extra: () -> Extra) {
        self.init(state: state, texts: texts, server: server, status: status, extra: extra, scores: { EmptyView() },
                  content: content, contentFillsAvailableHeight: contentFillsAvailableHeight)
    }
}

extension GameScreen where Extra == EmptyView {
    init(state: SessionState, texts: Texts, server: URL, status: Text, contentFillsAvailableHeight: Bool = false,
         @ViewBuilder scores: () -> Scores, @ViewBuilder content: () -> Content) {
        self.init(state: state, texts: texts, server: server, status: status, extra: { EmptyView() }, scores: scores,
                  content: content, contentFillsAvailableHeight: contentFillsAvailableHeight)
    }
}

/// The top of every game screen, as the page's sticky top on a TV (`.masthead`): the top bar and the status bar, with
/// a shadow under them.
struct ScreenTop<Extra: View, Scores: View>: View {
    let state: SessionState
    let texts: Texts
    let server: URL
    let status: Text
    @ViewBuilder let extra: Extra
    @ViewBuilder let scores: Scores

    var body: some View {
        VStack(spacing: 0) {
            GameHeader(state: state, texts: texts, server: server)
            StatusBar(status: status, extra: { extra }, scores: { scores })
        }
        .compositingGroup()
        .shadow(color: .black.opacity(0.25), radius: 8, y: 4)
    }
}

extension ScreenTop where Extra == EmptyView, Scores == EmptyView {
    init(state: SessionState, texts: Texts, server: URL, status: Text) {
        self.init(state: state, texts: texts, server: server, status: status, extra: { EmptyView() }, scores: { EmptyView() })
    }
}

extension View {
    /// The green felt of the card tables (`.rp-top`, `.rp-table` and `.spit-table` in styles.css), with light text.
    func felt(padding: CGFloat = 24) -> some View {
        felt(horizontal: padding, vertical: padding)
    }

    func felt(horizontal: CGFloat, vertical: CGFloat) -> some View {
        self.padding(.horizontal, horizontal)
            .padding(.vertical, vertical)
            .background(EllipticalGradient(colors: [Color(hex: 0x2F6B45), Color(hex: 0x173F27)], center: UnitPoint(x: 0.5, y: 0.3),
                                           startRadiusFraction: 0, endRadiusFraction: 0.75),
                        in: RoundedRectangle(cornerRadius: 24))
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
            .font(.system(size: 26, weight: bold ? .heavy : .regular))
            .lineLimit(1)
            .padding(.horizontal, 12)
            .padding(.vertical, 1)
            .background(background, in: Capsule())
            .foregroundStyle(ink)
    }
}

/// A player as a block of two lines beside the piles on a TV (`.tv-player` in styles.css): the player and their tags on
/// the first, the cards at the line's start and the points at its end on the second; the player to play is outlined.
struct TVPlayerPill<Tags: View>: View {
    let state: SessionState
    let seat: Int
    let fallback: String
    let texts: Texts
    let server: URL
    let cards: String
    var points: String? = nil
    var turn = false
    var faded = false
    var width: CGFloat = 380
    @ViewBuilder let tags: Tags

    var body: some View {
        VStack(spacing: 4) {
            HStack(spacing: 10) {
                SeatLabel(seat: state.seat(seat), fallback: fallback, texts: texts, server: server, size: 38)
                tags
            }
            .frame(maxWidth: .infinity, alignment: .leading)
            HStack(spacing: 24) {
                Text(cards)
                Spacer(minLength: 0)
                if let points {
                    Text(points)
                }
            }
            .bold()
        }
        .environment(\.layoutDirection, texts.isRightToLeft ? .rightToLeft : .leftToRight)
        .font(.system(size: 30, weight: .semibold))
        .lineLimit(1)
        .padding(.horizontal, 16)
        .padding(.vertical, 8)
        .frame(width: width)
        .background(turn ? Theme.gold.opacity(0.35) : Color.black.opacity(0.25), in: RoundedRectangle(cornerRadius: 22))
        .overlay(RoundedRectangle(cornerRadius: 22).strokeBorder(turn ? Theme.gold : .clear, lineWidth: 3))
        .foregroundStyle(Color.feltInk)
        .opacity(faded ? 0.65 : 1)
    }
}

extension TVPlayerPill where Tags == EmptyView {
    init(state: SessionState, seat: Int, fallback: String, texts: Texts, server: URL, cards: String, points: String? = nil,
         turn: Bool = false, faded: Bool = false) {
        self.init(state: state, seat: seat, fallback: fallback, texts: texts, server: server, cards: cards, points: points,
                  turn: turn, faded: faded, tags: { EmptyView() })
    }
}

/// The piles with the players' blocks in a column on each side (`tvPlayerSides` in common.js): all the players in the
/// column at the start of the screen (its end in Hebrew) or, when there are too many, the second half in the other
/// column, next to the piles. Every column's blocks are at its start.
struct PlayersBesidePiles<Piles: View, Start: View, End: View>: View {
    let rtl: Bool
    @ViewBuilder let piles: Piles
    @ViewBuilder let start: Start
    @ViewBuilder let end: End

    var body: some View {
        HStack(spacing: 30) {
            if rtl {
                column(end)
                piles
                column(start)
            } else {
                column(start)
                piles
                column(end)
            }
        }
        .environment(\.layoutDirection, .leftToRight)
    }

    private func column(_ content: some View) -> some View {
        VStack(spacing: 10) { content }.frame(maxWidth: .infinity, alignment: rtl ? .trailing : .leading)
    }
}

/// A line of the players' table (`.rp-players li` in styles.css): `start` (the player and their tags) and `end` (e.g.
/// cards left and points) at equal widths, with `middle` (e.g. their last call) between them; the player to play is
/// outlined in gold, and a player out of the game faded.
struct PlayerRow<Start: View, Middle: View, End: View>: View {
    var turn = false
    var faded = false
    var background = Color.white.opacity(0.92)
    /// Whether `middle` and `end` are on a line under `start`, for a narrow table.
    var stacked = false
    @ViewBuilder let start: Start
    @ViewBuilder let middle: Middle
    @ViewBuilder let end: End

    var body: some View {
        Group {
            if stacked {
                VStack(alignment: .leading, spacing: 4) {
                    HStack(spacing: 12) { start }
                    HStack(spacing: 12) {
                        middle
                        HStack(spacing: 14) { end }.frame(maxWidth: .infinity, alignment: .trailing)
                    }
                }
                .frame(maxWidth: .infinity, alignment: .leading)
            } else {
                HStack(spacing: 12) {
                    HStack(spacing: 12) { start }.frame(maxWidth: .infinity, alignment: .leading)
                    middle
                    HStack(spacing: 14) { end }.frame(maxWidth: .infinity, alignment: .trailing)
                }
            }
        }
        .font(.system(size: 29))
        .lineLimit(1)
        .padding(.horizontal, 14)
        .padding(.vertical, 8)
        .background(background, in: RoundedRectangle(cornerRadius: 20))
        .overlay(RoundedRectangle(cornerRadius: 20).strokeBorder(turn ? Theme.gold : .clear, lineWidth: 6))
        .foregroundStyle(Theme.ink)
        .opacity(faded ? 0.65 : 1)
    }
}

extension PlayerRow where Middle == EmptyView {
    init(turn: Bool = false, faded: Bool = false, stacked: Bool = false, @ViewBuilder start: () -> Start, @ViewBuilder end: () -> End) {
        self.init(turn: turn, faded: faded, stacked: stacked, start: start, middle: { EmptyView() }, end: end)
    }
}

/// The players' table under a card game (`.rp-table` in styles.css): its head (e.g. the round) and a line per player,
/// in two columns when there are more than four.
struct PlayersTable<Rows: View>: View {
    let head: String
    let count: Int
    /// The rows on a line: two for more than four rows, unless the page says otherwise.
    var columns: Int? = nil
    @ViewBuilder let rows: Rows

    var body: some View {
        VStack(alignment: .leading, spacing: 13) {
            Text(head).font(.system(size: 29, weight: .bold))
            LazyVGrid(columns: Array(repeating: GridItem(.flexible(), spacing: 14), count: columns ?? (count > 4 ? 2 : 1)), spacing: 10) {
                rows
            }
        }
        .felt(horizontal: 19, vertical: 16)
    }
}

/// A player's chip in the score row (`showScores` in common.js, `.score-chip` in styles.css): what comes before the name
/// (e.g. a mark, in bold), the icon and name, the score and an extra (e.g. a pip count); the seat to act is outlined.
/// In the status bar the chip is see-through white; beside a board (`main .score-chip`) it is in the soft surface color.
struct ScoreChip<Before: View>: View {
    let state: SessionState
    let seat: Int
    let fallback: String
    let texts: Texts
    let server: URL
    let score: Int
    var extra: String? = nil
    var acting = false
    var inStatusBar = false
    /// Whether the chip is as wide as the score column it is in (`main .score-row`), its content at the start.
    var fillsWidth = false
    @ViewBuilder let before: Before

    var body: some View {
        HStack(spacing: 11) {
            before.font(.system(size: 29, weight: .heavy))
            SeatLabel(seat: state.seat(seat), fallback: fallback, texts: texts, server: server, size: 34)
            Text(String(score)).font(.system(size: 34, weight: .bold).monospacedDigit())
            if let extra {
                Text(extra).font(.system(size: 26)).foregroundStyle(Theme.muted)
            }
        }
        .font(.system(size: 29))
        .lineLimit(1)
        .foregroundStyle(Theme.ink)
        .frame(maxWidth: fillsWidth ? .infinity : nil, alignment: .leading)
        .padding(.horizontal, 19)
        .padding(.vertical, 3)
        .background(inStatusBar ? Theme.scoreChip : Theme.surfaceSoft, in: Capsule())
        .overlay(Capsule().strokeBorder(acting ? Theme.primary : .clear, lineWidth: 4))
    }
}

/// A board or the dice centred in the room beside a column at the screen's end with the players' score chips (as
/// `placeScores` in common.js on a landscape screen) and `facts` under them.
struct BesideScores<Main: View, Chips: View, Facts: View>: View {
    @ViewBuilder let main: Main
    @ViewBuilder let chips: Chips
    @ViewBuilder let facts: Facts

    var body: some View {
        HStack(alignment: .top, spacing: 16) {
            main.frame(maxWidth: .infinity)
            VStack(spacing: 8) {
                chips
                facts
                    .font(.system(size: 32, weight: .semibold))
                    .foregroundStyle(Theme.muted)
                    .multilineTextAlignment(.center)
                    .padding(.top, 8)
            }
            .fixedSize(horizontal: true, vertical: false)
        }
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
