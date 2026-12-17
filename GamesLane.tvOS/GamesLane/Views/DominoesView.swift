import SwiftUI

/// Dominoes as observers see it on the page (dominoes.js): on the felt, the connected board, what the last action did,
/// and after a round each side's tiles left and points; the players' table is in a column at the screen's start.
struct DominoesView: View {
    let game: DominoesState
    let state: SessionState
    let texts: Texts
    let server: URL

    var body: some View {
        let dominoes = DominoesTexts(game: game, state: state, texts: texts)
        GameScreen(state: state, texts: texts, server: server, status: Text(StatusText.clean(dominoes.status)), contentFillsAvailableHeight: true) {
            HStack(alignment: .top, spacing: GameScreen<EmptyView, EmptyView>.columnSpacing) {
                PlayersTable(head: dominoes.head, count: game.sideScores.count, columns: 1) {
                    ForEach(game.sideScores, id: \.side) { side in
                        PlayerRow(turn: game.phase == "Playing" && side.seats.contains(game.turn), stacked: true) {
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
                .frame(width: GameScreen<EmptyView, EmptyView>.sideWidth)
                VStack(spacing: 18) {
                    if game.style == "AllFives" {
                        Text(texts.t("Open ends: {n}", ["n": game.openEndSum]))
                            .font(.system(size: 30, weight: .semibold)).foregroundStyle(Color.feltInk)
                    }
                    board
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
                .frame(maxHeight: .infinity)
            }
            .frame(maxHeight: .infinity, alignment: .top)
            .animation(.easeInOut(duration: 0.3), value: game)
        }
    }

    private var board: some View {
        GeometryReader { geometry in
            let fit = boardFit(in: geometry.size)
            ZStack(alignment: .topLeading) {
                ForEach(Array(fit.board.tiles.enumerated()), id: \.offset) { _, tile in
                    let vertical = tile.rotation % 180 != 0
                    DominoTile(tile: tile.tile, size: fit.tileSize)
                        .rotationEffect(.degrees(Double(tile.rotation)))
                        .position(x: (CGFloat(tile.x) + (vertical ? 1 : 2)) * fit.tileSize,
                                  y: (CGFloat(tile.y) + (vertical ? 2 : 1)) * fit.tileSize)
                }
            }
            .frame(width: CGFloat(fit.board.width) * fit.tileSize,
                   height: CGFloat(fit.board.height) * fit.tileSize)
            .frame(maxWidth: .infinity, maxHeight: .infinity)
            .environment(\.layoutDirection, .leftToRight)
        }
        .frame(minHeight: 80)
    }

    private func boardFit(in size: CGSize) -> (board: DominoesState.Board, tileSize: CGFloat) {
        do {
            return try DominoesLayout.fit(game: game, width: size.width, height: size.height)
        } catch {
            NSLog("Dominoes layout failed: %@", String(describing: error))
            let board = game.board
            let width = max(1, size.width)
            let height = max(1, size.height)
            let tileSize = min(DominoesLayout.maximumTileSize, min(width / CGFloat(board.width), height / CGFloat(board.height)))
            return (board, tileSize)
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
/// sized from `size` (the tile's font size).
struct DominoTile: View {
    private static let spots: [Int: Set<Int>] = [0: [], 1: [4], 2: [0, 8], 3: [0, 4, 8], 4: [0, 2, 6, 8], 5: [0, 2, 4, 6, 8],
        6: [0, 2, 3, 5, 6, 8], 7: [0, 2, 3, 4, 5, 6, 8], 8: [0, 1, 2, 3, 5, 6, 7, 8], 9: [0, 1, 2, 3, 4, 5, 6, 7, 8]]

    let tile: String
    var size: CGFloat = 28

    var body: some View {
        let ends = DominoesState.ends(tile)
        HStack(spacing: 0) {
            ForEach(Array(ends.enumerated()), id: \.offset) { index, value in
                half(value)
                    .overlay(alignment: .leading) {
                        if index > 0 {
                            Rectangle().fill(Color(hex: 0x3B3127)).frame(width: max(1, 0.07 * size))
                        }
                    }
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
