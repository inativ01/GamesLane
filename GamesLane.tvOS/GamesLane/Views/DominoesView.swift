import SwiftUI

/// Dominoes as observers see it on the page (dominoes.js): on the felt, the players with their tiles in hand (the player
/// to play outlined), the line (or in Mexican Train the engine and every train, the open ones marked), what the last
/// action did, and after a round each side's tiles left and points; then the players' table. A tile just played slides
/// in.
struct DominoesView: View {
    let game: DominoesState
    let state: SessionState
    let texts: Texts
    let server: URL

    var body: some View {
        let dominoes = DominoesTexts(game: game, state: state, texts: texts)
        GameScreen(state: state, texts: texts, server: server, status: Text(dominoes.status)) {
            EmptyView()
        } content: {
            VStack(spacing: 22) {
                VStack(spacing: 18) {
                    FlowLayout(spacing: 14) {
                        ForEach(game.players, id: \.seat) { player in
                            HStack(spacing: 10) {
                                SeatLabel(seat: state.seat(player.seat), fallback: dominoes.name(player.seat), texts: texts, server: server, size: 34)
                                Tag(text: "🁢 \(player.tileCount)")
                            }
                            .font(.system(size: 26, weight: .semibold))
                            .lineLimit(1)
                            .padding(.horizontal, 14)
                            .padding(.vertical, 6)
                            .background(Color.white.opacity(0.92), in: RoundedRectangle(cornerRadius: 12))
                            .overlay(RoundedRectangle(cornerRadius: 12)
                                .strokeBorder(game.phase == "Playing" && game.turn == player.seat ? Theme.gold : .clear, lineWidth: 4))
                            .foregroundStyle(Theme.ink)
                        }
                    }
                    board(dominoes)
                    if !dominoes.message.isEmpty {
                        Text(dominoes.message).font(.system(size: 30, weight: .semibold)).foregroundStyle(Color.feltInk)
                    }
                    if dominoes.result != nil {
                        ForEach(game.sideScores, id: \.side) { side in
                            result(dominoes, side)
                        }
                    }
                }
                .frame(maxWidth: .infinity)
                .felt()
                PlayersTable(head: dominoes.head, count: game.sideScores.count) {
                    ForEach(game.sideScores, id: \.side) { side in
                        PlayerRow(turn: game.phase == "Playing" && side.seats.contains(game.turn)) {
                            if game.teams {
                                Text(dominoes.sideNames(side.side))
                            } else if let seat = side.seats.first {
                                SeatLabel(seat: state.seat(seat), fallback: dominoes.name(seat), texts: texts, server: server, size: 36)
                            }
                        } end: {
                            Text("🁢 \(side.seats.compactMap { game.player($0)?.tileCount }.reduce(0, +))").foregroundStyle(Theme.muted)
                            Text(texts.t("{n} points", ["n": side.score])).bold()
                        }
                    }
                }
            }
            .animation(.easeInOut(duration: 0.3), value: game)
        }
    }

    @ViewBuilder
    private func board(_ dominoes: DominoesTexts) -> some View {
        if game.style != "MexicanTrain" {
            FlowLayout(spacing: 8) {
                ForEach(Array(game.line.enumerated()), id: \.element) { _, tile in
                    DominoTile(tile: tile).transition(.scale(scale: 0.6).combined(with: .opacity))
                }
            }
            .frame(minHeight: 80)
            .environment(\.layoutDirection, .leftToRight)
        } else {
            VStack(alignment: .leading, spacing: 12) {
                HStack(spacing: 14) {
                    Text(texts.t("Engine")).font(.system(size: 28, weight: .bold))
                    if let engine = game.engine {
                        DominoTile(tile: "\(engine)-\(engine)")
                    }
                }
                .frame(maxWidth: .infinity)
                ForEach(Array(game.trains.enumerated()), id: \.offset) { _, train in
                    HStack(spacing: 14) {
                        if let seat = train.seat {
                            SeatLabel(seat: state.seat(seat), fallback: dominoes.name(seat), texts: texts, server: server, size: 34)
                        } else {
                            Text(texts.t("Mexican train")).bold()
                        }
                        if train.marker {
                            Tag(text: "🚂 \(texts.t("Open"))")
                        }
                        HStack(spacing: 6) {
                            ForEach(train.tiles.suffix(8), id: \.self) { tile in
                                DominoTile(tile: tile).transition(.scale(scale: 0.6).combined(with: .opacity))
                            }
                        }
                        .environment(\.layoutDirection, .leftToRight)
                    }
                    .font(.system(size: 26, weight: .semibold))
                    .lineLimit(1)
                    .padding(.horizontal, 14)
                    .padding(.vertical, 8)
                    .frame(maxWidth: .infinity, alignment: .leading)
                    .background(Color.white.opacity(train.marker ? 0.98 : 0.85), in: RoundedRectangle(cornerRadius: 12))
                    .overlay(RoundedRectangle(cornerRadius: 12).strokeBorder(train.marker ? Theme.gold : .clear, lineWidth: 3))
                    .foregroundStyle(Theme.ink)
                }
            }
        }
    }

    private func result(_ dominoes: DominoesTexts, _ side: DominoesState.Side) -> some View {
        let players = dominoes.result?.players.filter { side.seats.contains($0.seat) } ?? []
        return TrickResultRow(points: dominoes.resultPoints(side.side)) {
            ForEach(players, id: \.seat) { player in
                SeatLabel(seat: state.seat(player.seat), fallback: dominoes.name(player.seat), texts: texts, server: server, size: 34)
                HStack(spacing: 4) {
                    ForEach(Array(player.tiles.enumerated()), id: \.offset) { _, tile in
                        DominoTile(tile: tile, size: 16)
                    }
                }
                .environment(\.layoutDirection, .leftToRight)
                Tag(text: texts.t("Pips: {n}", ["n": player.pips]))
            }
        } tags: {
            ForEach(dominoes.resultTags(side.side), id: \.self) { tag in
                Tag(text: tag, kind: .finished)
            }
        }
    }
}

/// A tile such as "3-5" (`dominoTile` in dominoes.js): ivory, its two halves side by side, each a 3 × 3 grid of spots
/// (or its number above 6), sized from `size` (the tile's font size).
struct DominoTile: View {
    private static let spots: [Int: Set<Int>] = [0: [], 1: [4], 2: [0, 8], 3: [0, 4, 8], 4: [0, 2, 6, 8], 5: [0, 2, 4, 6, 8], 6: [0, 2, 3, 5, 6, 8]]

    let tile: String
    var size: CGFloat = 28

    var body: some View {
        let ends = DominoesState.ends(tile)
        HStack(spacing: 0) {
            ForEach(Array(ends.enumerated()), id: \.offset) { index, value in
                if index > 0 {
                    Rectangle().fill(Color(hex: 0x3B3127)).frame(width: 2, height: 2 * size)
                }
                half(value)
            }
        }
        .fixedSize()
        .background(Color(hex: 0xFFFDF5), in: RoundedRectangle(cornerRadius: 0.35 * size))
        .overlay(RoundedRectangle(cornerRadius: 0.35 * size).strokeBorder(Color(hex: 0x3B3127), lineWidth: 1.5))
        .shadow(color: .black.opacity(0.25), radius: 2, y: 2)
        .accessibilityLabel(tile)
    }

    @ViewBuilder
    private func half(_ value: Int) -> some View {
        let side = 1.7 * size
        if let spots = Self.spots[value] {
            Grid(horizontalSpacing: 0, verticalSpacing: 0) {
                ForEach(0..<3, id: \.self) { row in
                    GridRow {
                        ForEach(0..<3, id: \.self) { column in
                            Circle()
                                .fill(spots.contains(3 * row + column) ? Color(hex: 0x1D1A17) : .clear)
                                .padding(0.07 * size)
                                .frame(width: side / 3, height: side / 3)
                        }
                    }
                }
            }
            .padding(0.15 * size)
        } else {
            Text(String(value))
                .font(.system(size: size, weight: .heavy))
                .foregroundStyle(Color(hex: 0x1D1A17))
                .frame(width: side, height: side)
                .padding(0.15 * size)
        }
    }
}
