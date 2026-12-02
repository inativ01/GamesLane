import SwiftUI

/// Tic-tac-toe as observers see it on the page (tictactoe.js) on a landscape screen: the board, and beside it the
/// players' scores (the mark to play outlined) and the round and the draws. A new mark pops in.
struct TicTacToeView: View {
    let game: TicTacToeState
    let state: SessionState
    let texts: Texts
    let server: URL

    var body: some View {
        let ticTacToe = TicTacToeTexts(game: game, state: state, texts: texts)
        GameScreen(state: state, texts: texts, server: server, status: Text(ticTacToe.status)) {
            EmptyView()
        } content: {
            HStack(alignment: .top, spacing: 60) {
                board
                VStack(alignment: .leading, spacing: 18) {
                    ForEach(0..<2, id: \.self) { seat in
                        ScoreChip(state: state, seat: seat, fallback: TicTacToeState.marks[seat], texts: texts, server: server,
                                  score: seat < game.scores.count ? game.scores[seat] : 0, acting: ticTacToe.acting == seat) {
                            Text(TicTacToeState.marks[seat]).font(.system(size: 34, weight: .heavy))
                        }
                    }
                    Text(ticTacToe.facts).font(.system(size: 28)).foregroundStyle(Theme.muted)
                }
                Spacer(minLength: 0)
            }
        }
    }

    private var board: some View {
        Grid(horizontalSpacing: 16, verticalSpacing: 16) {
            ForEach(0..<3, id: \.self) { row in
                GridRow {
                    ForEach(0..<3, id: \.self) { column in
                        cell(game.board.indices.contains(3 * row + column) ? game.board[3 * row + column] : "None")
                    }
                }
            }
        }
        .frame(width: 720, height: 720)
        .environment(\.layoutDirection, .leftToRight)
        .animation(.easeOut(duration: 0.3), value: game.board)
    }

    private func cell(_ mark: String) -> some View {
        ZStack {
            RoundedRectangle(cornerRadius: 18).fill(Theme.surface)
            if mark != "None" {
                Text(mark)
                    .font(.system(size: 160, weight: .heavy))
                    .foregroundStyle(mark == "X" ? Color(hex: 0xD0631C) : Theme.ink)
                    .transition(.scale(scale: 1.5).combined(with: .opacity))
            }
        }
        .shadow(color: .black.opacity(0.08), radius: 6, y: 3)
    }
}
