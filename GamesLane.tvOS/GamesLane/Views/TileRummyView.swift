import SwiftUI

/// Tile Rummy as observers see it on the page (tile-rummy.js): the round, the turn timer, the status, the players, the
/// pool and the first play, the sets on the table with the draft of the player to play (tiles played this turn outlined
/// in gold, unfinished sets in red), the last turn, and after a round the tiles left and the points, scaled to fit.
struct TileRummyView: View {
    let game: TileRummyState
    let state: SessionState
    let texts: Texts
    let server: URL

    var body: some View {
        let rummy = TileRummyTexts(game: game, state: state, texts: texts)
        ZStack {
            Theme.background.ignoresSafeArea()
            FitToScreen {
                VStack(alignment: .leading, spacing: 24) {
                    header(rummy)
                    Text(rummy.status)
                        .font(.system(size: 34, weight: .semibold))
                        .padding(.horizontal, 28)
                        .padding(.vertical, 14)
                        .frame(maxWidth: .infinity, alignment: .leading)
                        .background(Theme.surfaceSoft, in: RoundedRectangle(cornerRadius: 18))
                    players(rummy)
                    Text(rummy.info).font(.system(size: 30, weight: .bold))
                    if game.phase == "Playing" || rummy.game.lastResult == nil {
                        table(rummy)
                    } else if let result = game.lastResult {
                        results(rummy, result)
                    }
                    if let message = rummy.message {
                        Text(message).font(.system(size: 30)).foregroundStyle(Theme.muted)
                    }
                }
                .frame(width: 1760, alignment: .leading)
                .foregroundStyle(Theme.ink)
                .padding(.horizontal, 20)
            }
            .animation(.easeInOut(duration: 0.25), value: game)
        }
    }

    private func header(_ rummy: TileRummyTexts) -> some View {
        HStack(spacing: 24) {
            Image("Games/tile-rummy").resizable().scaledToFit().frame(width: 72, height: 72)
            Text(texts.t("Tile Rummy")).font(.system(size: 52, weight: .heavy))
            Spacer()
            Text("\(texts.t("Round {n}", ["n": game.roundNumber])) · \(texts.t("To {n} points", ["n": game.target]))")
                .font(.system(size: 34, weight: .bold))
            TimelineView(.periodic(from: .now, by: 1)) { context in
                if let left = rummy.secondsLeft(at: context.date) {
                    Text(TileRummyTexts.clock(left))
                        .font(.system(size: 40, weight: .heavy).monospacedDigit())
                        .foregroundStyle(left <= 10 ? Theme.red : Theme.ink)
                }
            }
        }
    }

    private func players(_ rummy: TileRummyTexts) -> some View {
        HStack(spacing: 18) {
            ForEach(game.players, id: \.seat) { player in
                let turn = game.phase == "Playing" && game.turn == player.seat
                HStack(spacing: 14) {
                    SeatLabel(seat: state.seat(player.seat), fallback: rummy.seatName(player.seat), texts: texts, server: server, size: 40)
                    Text("🀫 \(player.tileCount)")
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

    private func table(_ rummy: TileRummyTexts) -> some View {
        let marked = rummy.marked
        return Group {
            if game.table.isEmpty {
                Text(texts.t("No sets on the table yet.")).font(.system(size: 30)).foregroundStyle(Theme.muted)
            } else {
                FlowLayout(spacing: 18) {
                    ForEach(Array(game.table.enumerated()), id: \.offset) { _, set in
                        HStack(spacing: 6) {
                            ForEach(set.tiles, id: \.self) { tile in
                                RummyTileView(text: tile, size: 46, marked: marked.contains(tile))
                            }
                        }
                        .padding(10)
                        .background(Theme.surface, in: RoundedRectangle(cornerRadius: 14))
                        .overlay(RoundedRectangle(cornerRadius: 14).stroke(set.valid ? Color.clear : Color(hex: 0xE53935), lineWidth: 4))
                        .environment(\.layoutDirection, .leftToRight)
                    }
                }
                .frame(width: 1720, alignment: .leading)
            }
        }
    }

    private func results(_ rummy: TileRummyTexts, _ result: TileRummyState.Result) -> some View {
        VStack(alignment: .leading, spacing: 12) {
            ForEach(result.players, id: \.seat) { player in
                HStack(spacing: 16) {
                    SeatLabel(seat: state.seat(player.seat), fallback: rummy.seatName(player.seat), texts: texts, server: server, size: 34)
                        .frame(width: 280, alignment: .leading)
                    HStack(spacing: 4) {
                        ForEach(player.tiles, id: \.self) { RummyTileView(text: $0, size: 26, marked: false) }
                    }
                    .environment(\.layoutDirection, .leftToRight)
                    Text(texts.t("Left: {n}", ["n": player.penalty])).foregroundStyle(Theme.muted)
                    if result.winnerSeat == player.seat {
                        Text(texts.t("Rummy!")).bold().foregroundStyle(Theme.green)
                    } else if result.blocked && player.points > 0 {
                        Text(texts.t("Lowest tiles")).bold().foregroundStyle(Theme.green)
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

/// A tile: its number in its color on ivory, or the joker's face (as `.rummy-tile` in styles.css); `marked` outlines it
/// in gold (played this turn). `size` is the tile's width.
struct RummyTileView: View {
    let text: String
    let size: CGFloat
    let marked: Bool

    static let colors: [Character: Color] = [
        "K": Color(hex: 0x1D1A17), "B": Color(hex: 0x1565C0), "R": Color(hex: 0xC62828), "O": Color(hex: 0xE67E22),
    ]

    var body: some View {
        let face = RummyTileFace(text)
        Text(face.isJoker ? "☺" : String(face.number))
            .font(.system(size: size * (face.isJoker ? 0.75 : 0.62), weight: .heavy))
            .foregroundStyle(face.color.flatMap { Self.colors[$0] } ?? Color(hex: 0x8E24AA))
            .frame(width: size, height: size * 1.37)
            .background(Color(hex: 0xFFFDF5), in: RoundedRectangle(cornerRadius: size * 0.17))
            .overlay(RoundedRectangle(cornerRadius: size * 0.17).stroke(Color(hex: 0x3B3127), lineWidth: 1.5))
            .overlay(RoundedRectangle(cornerRadius: size * 0.17).stroke(marked ? Theme.gold : .clear, lineWidth: 4).padding(-3))
            .shadow(color: .black.opacity(0.25), radius: 2, y: 2)
            .accessibilityLabel(text)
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
