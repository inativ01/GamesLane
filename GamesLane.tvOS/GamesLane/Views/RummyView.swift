import SwiftUI

/// Rummy as observers see it on the page on a TV (rummy.js): on the felt, the deck, the first play and the turn timer,
/// in Classic the deck and the discard pile's top card, the sets on the table with the draft of the player to play
/// (each a row of overlapping cards showing their corners; cards played this turn outlined in gold, unfinished sets in
/// red), the last turn, and after a round every player's cards left with the points; the players' table is a column at the
/// screen's start, a quarter of it wide. The cards are as large as fit the felt (as `fitRummy`), up to the page's size on a TV.
struct RummyView: View {
    let game: RummyState
    let state: SessionState
    let texts: Texts
    let server: URL
    @State private var fixedHeight: CGFloat = 0

    var body: some View {
        let rummy = RummyTexts(game: game, state: state, texts: texts)
        let showsPiles = game.isClassic && game.phase == "Playing"
        ZStack {
            Theme.background.ignoresSafeArea()
            VStack(spacing: 20) {
                ScreenTop(state: state, texts: texts, server: server, status: Text(StatusText.clean(rummy.status)))
                HStack(alignment: .top, spacing: GameScreen<EmptyView, EmptyView, EmptyView>.columnSpacing) {
                    players(rummy).frame(width: GameScreen<EmptyView, EmptyView, EmptyView>.sideWidth)
                    GeometryReader { geometry in
                        let width = geometry.size.width - 2 * 19
                        let room = CGSize(width: width, height: max(geometry.size.height - fixedHeight, 0))
                        let size = RummyTexts.tableCardSize(game.table.map(\.cards.count), piles: showsPiles, in: room)
                        VStack(spacing: 13) {
                            info(rummy)
                            if showsPiles {
                                HStack(spacing: 38) {
                                    pile(CardView(text: nil, size: size), label: texts.t("Deck: {n}", ["n": game.deck]))
                                    pile(CardView(text: game.discard.map(RummyState.face), size: size).opacity(game.discard == nil ? 0.3 : 1),
                                         label: texts.t("Discard pile"))
                                }
                                .environment(\.layoutDirection, .leftToRight)
                            }
                            if game.phase == "Playing" || game.lastResult == nil {
                                table(rummy, size: size)
                            }
                            if let message = rummy.message {
                                Text(message).font(.system(size: 32)).foregroundStyle(Color.feltInk).multilineTextAlignment(.center)
                            }
                            if game.phase != "Playing", let result = game.lastResult {
                                results(rummy, result)
                            }
                        }
                        .frame(maxWidth: .infinity)
                        .onGeometryChange(for: CGFloat.self) { $0.size.height } action: { height in
                            fixedHeight = height + 26 - RummyTexts.tableHeight(game.table.map(\.cards.count), piles: showsPiles, size: size, width: width)
                        }
                        .frame(maxHeight: .infinity)
                        .felt(horizontal: 19, vertical: 13)
                    }
                }
                .padding(.horizontal, 30)
            }
            .foregroundStyle(Theme.ink)
            .ignoresSafeArea()
            .animation(.easeInOut(duration: 0.25), value: game)
        }
    }

    // The deck, the first play and the turn timer, in red in the turn's last 10 seconds.
    private func info(_ rummy: RummyTexts) -> some View {
        TimelineView(.periodic(from: .now, by: 1)) { context in
            let left = rummy.secondsLeft(at: context.date)
            Text(([rummy.info] + (left.map { [RummyTexts.clock($0, paused: rummy.isPaused)] } ?? [])).joined(separator: " · "))
                .font(.system(size: 32, weight: .bold).monospacedDigit())
                .foregroundStyle(left.map { $0 <= 10 && !rummy.isPaused } == true ? Color(hex: 0xFF6B6B) : .white)
                .multilineTextAlignment(.center)
        }
    }

    private func pile(_ card: some View, label: String) -> some View {
        VStack(spacing: 8) {
            card
            Text(label).font(.system(size: 27))
        }
        .foregroundStyle(.white)
    }

    // A player in the column: the player, with "Not opened" at the line's end, then their cards at its start and their
    // points at its end.
    private func players(_ rummy: RummyTexts) -> some View {
        PlayersTable(head: rummy.round, count: game.players.count, columns: 1) {
            ForEach(game.players, id: \.seat) { player in
                let turn = game.phase == "Playing" && game.turn == player.seat
                VStack(spacing: 4) {
                    HStack(spacing: 12) {
                        SeatLabel(seat: state.seat(player.seat), fallback: rummy.seatName(player.seat), texts: texts, server: server, size: 36)
                        Spacer(minLength: 0)
                        if !player.opened && game.opening > 0 {
                            Tag(text: texts.t("Not opened"))
                        }
                    }
                    HStack {
                        Text(texts.t("{n} cards", ["n": player.cardCount])).foregroundStyle(Theme.muted)
                        Spacer(minLength: 0)
                        Text(texts.t("{n} points", ["n": player.score])).bold()
                    }
                }
                .font(.system(size: 29))
                .lineLimit(1)
                .padding(.horizontal, 14)
                .padding(.vertical, 8)
                .background(Color.white.opacity(0.92), in: RoundedRectangle(cornerRadius: 20))
                .overlay(RoundedRectangle(cornerRadius: 20).strokeBorder(turn ? Theme.gold : .clear, lineWidth: 6))
                .foregroundStyle(Theme.ink)
            }
        }
    }

    @ViewBuilder
    private func table(_ rummy: RummyTexts, size: CGFloat) -> some View {
        if game.table.isEmpty {
            Text(texts.t("No sets on the table yet")).font(.system(size: 32)).foregroundStyle(.white.opacity(0.8))
                .padding(.vertical, 19)
        } else {
            let marked = rummy.marked
            FlowLayout(spacing: RummyTexts.setSpacing, centered: true) {
                ForEach(Array(game.table.enumerated()), id: \.offset) { _, set in
                    RummyCardRow(cards: set.cards, size: size, marked: marked)
                        .padding(RummyTexts.setPadding)
                        .background(Color.white.opacity(0.92), in: RoundedRectangle(cornerRadius: 20))
                        .overlay(RoundedRectangle(cornerRadius: 20).strokeBorder(set.valid ? Color.clear : Color(hex: 0xE53935), lineWidth: 4))
                }
            }
        }
    }

    // After a round, a line per player (`trickResult` in tricks.js): the player, their cards left and their penalty,
    // the round's winner, and the points.
    private func results(_ rummy: RummyTexts, _ result: RummyState.Result) -> some View {
        VStack(spacing: 10) {
            ForEach(result.players, id: \.seat) { player in
                TrickResultRow(points: rummy.points(player)) {
                    SeatLabel(seat: state.seat(player.seat), fallback: rummy.seatName(player.seat), texts: texts, server: server, size: 34)
                    CardRow(cards: player.cards.map(RummyState.face), size: 18, spacing: 4)
                    Tag(text: texts.t("Left: {n}", ["n": player.penalty]))
                } tags: {
                    if result.winnerSeat == player.seat {
                        Tag(text: texts.t("Rummy!"), kind: .finished)
                    }
                    if result.blocked && player.points > 0 {
                        Tag(text: texts.t("Lowest cards"), kind: .finished)
                    }
                    if game.winners.contains(player.seat) {
                        Tag(text: "🏆 \(texts.t("Winner"))", kind: .finished)
                    }
                }
            }
        }
    }
}

/// Cards overlapping in a row from left to right in every language (as `.rummy-cards` in styles.css): each card but the
/// last shows only its corner, 0.9 of `size` wide (a card is 2.6 × 3.9 of `size`); `marked` cards are outlined in gold.
struct RummyCardRow: View {
    let cards: [String]
    let size: CGFloat
    let marked: Set<String>

    var body: some View {
        HStack(spacing: size * (0.9 - 2.6)) {
            ForEach(cards, id: \.self) { card in
                CardView(text: RummyState.face(card), size: size)
                    .overlay(RoundedRectangle(cornerRadius: 0.3 * size).stroke(marked.contains(card) ? Theme.gold : .clear, lineWidth: 4))
                    .shadow(color: .black.opacity(0.25), radius: 2, x: 1)
            }
        }
        .environment(\.layoutDirection, .leftToRight)
    }
}

/// Lays its views out in rows from the start (or centred), moving to the next row when a view does not fit the width
/// offered.
struct FlowLayout: Layout {
    var spacing: CGFloat = 12
    /// Whether each row is centred in the width, as `justify-content: center`.
    var centered = false

    func sizeThatFits(proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) -> CGSize {
        let rows = rows(subviews, width: proposal.width ?? .infinity)
        let width = rows.map(\.width).max() ?? 0
        let height = rows.map(\.height).reduce(0, +) + spacing * CGFloat(max(rows.count - 1, 0))
        return CGSize(width: proposal.width ?? width, height: height)
    }

    func placeSubviews(in bounds: CGRect, proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) {
        var y = bounds.minY
        for row in rows(subviews, width: bounds.width) {
            var x = centered ? bounds.minX + (bounds.width - row.width) / 2 : bounds.minX
            for index in row.indices {
                let size = subviews[index].sizeThatFits(.unspecified)
                subviews[index].place(at: CGPoint(x: x, y: y), proposal: ProposedViewSize(size))
                x += size.width + spacing
            }
            y += row.height + spacing
        }
    }

    private struct Row {
        var indices: [Int] = []
        var width: CGFloat = 0
        var height: CGFloat = 0
    }

    private func rows(_ subviews: Subviews, width: CGFloat) -> [Row] {
        var rows: [Row] = []
        var row = Row()
        for index in subviews.indices {
            let size = subviews[index].sizeThatFits(.unspecified)
            if !row.indices.isEmpty && row.width + spacing + size.width > width {
                rows.append(row)
                row = Row()
            }
            row.width = row.indices.isEmpty ? size.width : row.width + spacing + size.width
            row.height = max(row.height, size.height)
            row.indices.append(index)
        }
        if !row.indices.isEmpty {
            rows.append(row)
        }
        return rows
    }
}
