import SwiftUI

/// A game's screen on the TV, as its page shows it on a TV (`?display=tv`): the shared top bar, the status bar with
/// `extra` after the status, and
/// `content` (`width` wide) scaled down to fit the room left.
struct GameScreen<Extra: View, Content: View>: View {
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
    @ViewBuilder let content: Content
    var contentFillsAvailableHeight = false

    var body: some View {
        ZStack {
            Theme.background.ignoresSafeArea()
            VStack(spacing: 20) {
                ScreenTop(state: state, texts: texts, server: server, status: status, extra: { extra })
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

extension GameScreen where Extra == EmptyView {
    init(state: SessionState, texts: Texts, server: URL, status: Text, contentFillsAvailableHeight: Bool = false,
         @ViewBuilder content: () -> Content) {
        self.init(state: state, texts: texts, server: server, status: status, extra: { EmptyView() }, content: content,
                  contentFillsAvailableHeight: contentFillsAvailableHeight)
    }
}

extension GameScreen {
    init(state: SessionState, texts: Texts, server: URL, status: Text, contentFillsAvailableHeight: Bool = false,
         @ViewBuilder content: () -> Content, @ViewBuilder extra: () -> Extra) {
        self.init(state: state, texts: texts, server: server, status: status, extra: extra, content: content,
                  contentFillsAvailableHeight: contentFillsAvailableHeight)
    }
}

/// The top of every game screen, as the page's sticky top on a TV (`.masthead`): the top bar and the status bar, with
/// a shadow under them.
struct ScreenTop<Extra: View>: View {
    let state: SessionState
    let texts: Texts
    let server: URL
    let status: Text
    @ViewBuilder let extra: Extra

    var body: some View {
        VStack(spacing: 0) {
            GameHeader(state: state, texts: texts, server: server)
            StatusBar(status: status, extra: { extra })
        }
        .compositingGroup()
        .shadow(color: .black.opacity(0.25), radius: 8, y: 4)
    }
}

extension ScreenTop where Extra == EmptyView {
    init(state: SessionState, texts: Texts, server: URL, status: Text) {
        self.init(state: state, texts: texts, server: server, status: status, extra: { EmptyView() })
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

/// A TV's game screen under the status bar: the players in a panel of green felt at its start, and the game in another
/// beside it, both down to the bottom of the screen.
struct TVPanels<Players: View, Board: View>: View {
    var head: String? = nil
    @ViewBuilder let players: Players
    @ViewBuilder let board: Board

    var body: some View {
        HStack(spacing: GameScreen<EmptyView, EmptyView>.columnSpacing) {
            PlayersPanel(head: head) { players }
            board.frame(maxWidth: .infinity, maxHeight: .infinity).felt()
        }
        .padding(.bottom, 24)
    }
}

/// The players' panel (`.tv-players` in styles.css): `head` (e.g. the round) over a bubble per player, the bubbles as
/// large, up to a limit, as all of them fit the panel with no name cut short.
struct PlayersPanel<Rows: View>: View {
    var head: String? = nil
    @ViewBuilder let rows: Rows

    var body: some View {
        VStack(alignment: .leading, spacing: 16) {
            if let head {
                Text(head).font(.system(size: 34, weight: .bold))
            }
            ScaledToFit(largest: 1.3) {
                VStack(spacing: 12) { rows }
            }
            .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .top)
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .felt(horizontal: 19, vertical: 16)
        .frame(width: GameScreen<EmptyView, EmptyView>.sideWidth)
    }
}

/// Its content at the largest scale, up to `largest`, at which it fits the room offered.
struct ScaledToFit<Content: View>: View {
    var largest: CGFloat = 1
    @ViewBuilder let content: Content

    var body: some View {
        ViewThatFits {
            ForEach(Array(stride(from: largest, through: 0.4, by: -0.05)), id: \.self) { scale in
                ScaledLayout(scale: scale) {
                    content.scaleEffect(scale, anchor: .topLeading)
                }
            }
        }
    }
}

/// Lays its view out in 1 / `scale` of the room, to be drawn at `scale` (`ScaledToFit`).
private struct ScaledLayout: Layout {
    let scale: CGFloat

    private func unscaled(_ proposal: ProposedViewSize) -> ProposedViewSize {
        ProposedViewSize(width: proposal.width.map { $0 / scale }, height: proposal.height.map { $0 / scale })
    }

    func sizeThatFits(proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) -> CGSize {
        let size = subviews[0].sizeThatFits(unscaled(proposal))
        return CGSize(width: size.width * scale, height: size.height * scale)
    }

    func placeSubviews(in bounds: CGRect, proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) {
        subviews[0].place(at: bounds.origin, anchor: .topLeading,
                          proposal: unscaled(ProposedViewSize(width: bounds.width, height: bounds.height)))
    }
}

/// A player's bubble in a game that keeps a score (`showScores` in common.js, `.score-chip` in styles.css): what comes
/// before the name (e.g. a mark, in bold), the icon and name, and on a second line the score and an extra (e.g. a pip
/// count); the seat to act is outlined.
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
        PlayerRow(turn: acting, stacked: true) {
            before.font(.system(size: 29, weight: .heavy))
            SeatLabel(seat: state.seat(seat), fallback: fallback, texts: texts, server: server, size: 34)
        } middle: {
            Text(String(score)).font(.system(size: 34, weight: .bold).monospacedDigit())
        } end: {
            if let extra {
                Text(extra).font(.system(size: 26)).foregroundStyle(Theme.muted)
            }
        }
    }
}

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
