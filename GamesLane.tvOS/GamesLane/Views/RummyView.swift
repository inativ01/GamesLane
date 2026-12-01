import SwiftUI

/// Rummy as observers see it on the page (rummy.js): the round, the turn timer, the status, the deck and the first
/// play, in Classic the deck and the discard pile's top card beside the sets on the table with the draft of the player to
/// play (each a row of overlapping cards showing their corners; cards played this turn outlined in gold, unfinished sets
/// in red), the last turn, after a round the cards left and the points, and at the bottom the players. The top lines,
/// the last turn and the players keep their size; the table fills the room between them, its cards as large as fit.
struct RummyView: View {
    let game: RummyState
    let state: SessionState
    let texts: Texts
    let server: URL

    var body: some View {
        let rummy = RummyTexts(game: game, state: state, texts: texts)
        ZStack {
            Theme.background.ignoresSafeArea()
            VStack(alignment: .leading, spacing: 24) {
                header(rummy)
                Text(rummy.status)
                    .font(.system(size: 34, weight: .semibold))
                    .padding(.horizontal, 28)
                    .padding(.vertical, 14)
                    .frame(maxWidth: .infinity, alignment: .leading)
                    .background(Theme.surfaceSoft, in: RoundedRectangle(cornerRadius: 18))
                Text(rummy.info).font(.system(size: 30, weight: .bold))
                if game.phase == "Playing" || rummy.game.lastResult == nil {
                    HStack(alignment: .top, spacing: 36) {
                        if game.isClassic && game.phase == "Playing" {
                            CardView(text: nil, size: RummyTexts.largestCardSize)
                            CardView(text: game.discard.map(RummyState.face), size: RummyTexts.largestCardSize)
                                .opacity(game.discard == nil ? 0.3 : 1)
                        }
                        table(rummy)
                    }
                } else if let result = game.lastResult {
                    FitToScreen {
                        results(rummy, result).frame(width: 1700, alignment: .leading)
                    }
                }
                if let message = rummy.message {
                    Text(message).font(.system(size: 30)).foregroundStyle(Theme.muted)
                }
                players(rummy)
            }
            .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .topLeading)
            .foregroundStyle(Theme.ink)
            .padding(.horizontal, 20)
            .animation(.easeInOut(duration: 0.25), value: game)
        }
    }

    private func header(_ rummy: RummyTexts) -> some View {
        GameHeader(state: state, texts: texts, server: server) {
            Text(texts.t(game.isClassic ? "Classic" : "Tile style")).font(.system(size: 30, weight: .semibold)).foregroundStyle(Theme.muted)
            Spacer()
            Text(rummy.round)
                .font(.system(size: 34, weight: .bold))
            TimelineView(.periodic(from: .now, by: 1)) { context in
                if let left = rummy.secondsLeft(at: context.date) {
                    Text(RummyTexts.clock(left, paused: rummy.isPaused))
                        .font(.system(size: 40, weight: .heavy).monospacedDigit())
                        .foregroundStyle(left <= 10 && !rummy.isPaused ? Theme.red : Theme.ink)
                }
            }
        }
    }

    private func players(_ rummy: RummyTexts) -> some View {
        FlowLayout(spacing: 18) {
            ForEach(game.players, id: \.seat) { player in
                let turn = game.phase == "Playing" && game.turn == player.seat
                HStack(spacing: 14) {
                    SeatLabel(seat: state.seat(player.seat), fallback: rummy.seatName(player.seat), texts: texts, server: server, size: 40)
                    Text("🂠 \(player.cardCount)")
                    if !player.opened && game.opening > 0 {
                        Text(texts.t("Not opened")).foregroundStyle(Theme.muted)
                    }
                    Text(texts.t("{n} points", ["n": player.score])).bold()
                }
                .font(.system(size: 28, weight: .semibold))
                .padding(.horizontal, 18)
                .padding(.vertical, 10)
                .background(Theme.surface, in: RoundedRectangle(cornerRadius: 14))
                .overlay(RoundedRectangle(cornerRadius: 14).stroke(turn ? Theme.gold : Theme.line, lineWidth: turn ? 4 : 2))
            }
        }
    }

    private func table(_ rummy: RummyTexts) -> some View {
        let marked = rummy.marked
        return GeometryReader { geometry in
            if game.table.isEmpty {
                Text(texts.t("No sets on the table yet.")).font(.system(size: 30)).foregroundStyle(Theme.muted)
            } else {
                let size = RummyTexts.tableCardSize(game.table.map(\.cards.count), in: geometry.size)
                FlowLayout(spacing: RummyTexts.setSpacing) {
                    ForEach(Array(game.table.enumerated()), id: \.offset) { _, set in
                        RummyCardRow(cards: set.cards, size: size, marked: marked)
                            .padding(RummyTexts.setPadding)
                            .background(Theme.surface, in: RoundedRectangle(cornerRadius: 14))
                            .overlay(RoundedRectangle(cornerRadius: 14).stroke(set.valid ? Color.clear : Color(hex: 0xE53935), lineWidth: 4))
                    }
                }
                .frame(width: geometry.size.width, alignment: .leading)
            }
        }
    }

    private func results(_ rummy: RummyTexts, _ result: RummyState.Result) -> some View {
        VStack(alignment: .leading, spacing: 12) {
            ForEach(result.players, id: \.seat) { player in
                HStack(spacing: 16) {
                    SeatLabel(seat: state.seat(player.seat), fallback: rummy.seatName(player.seat), texts: texts, server: server, size: 34)
                        .frame(width: 280, alignment: .leading)
                    RummyCardRow(cards: player.cards, size: 18, marked: [])
                    Text(texts.t("Left: {n}", ["n": player.penalty])).foregroundStyle(Theme.muted)
                    if result.winnerSeat == player.seat {
                        Text(texts.t("Rummy!")).bold().foregroundStyle(Theme.green)
                    } else if result.blocked && player.points > 0 {
                        Text(texts.t("Lowest cards")).bold().foregroundStyle(Theme.green)
                    }
                    if game.winners.contains(player.seat) {
                        Text("🏆 \(texts.t("Winner"))").bold()
                    }
                    Spacer()
                    Text(rummy.points(player)).bold()
                }
                .font(.system(size: 26, weight: .semibold))
                .padding(12)
                .background(Theme.surface, in: RoundedRectangle(cornerRadius: 14))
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

/// Lays its views out in rows from the start, moving to the next row when a view does not fit the width offered.
struct FlowLayout: Layout {
    var spacing: CGFloat = 12

    func sizeThatFits(proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) -> CGSize {
        let rows = rows(subviews, width: proposal.width ?? .infinity)
        let width = rows.map(\.width).max() ?? 0
        let height = rows.map(\.height).reduce(0, +) + spacing * CGFloat(max(rows.count - 1, 0))
        return CGSize(width: proposal.width ?? width, height: height)
    }

    func placeSubviews(in bounds: CGRect, proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) {
        var y = bounds.minY
        for row in rows(subviews, width: bounds.width) {
            var x = bounds.minX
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
