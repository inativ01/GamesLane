import SwiftUI

struct WolfAndSheepView: View {
    let game: WolfAndSheepState
    let state: SessionState
    let texts: Texts
    let server: URL

    var body: some View {
        let roles = ["Wolf", "Sheep"]
        let labels = BoardGameTexts(state: state, texts: texts, roles: roles)
        GameScreen(state: state, texts: texts, server: server,
                   status: Text(labels.status(turn: game.turnSeat, winner: game.winnerSeat))) {
            EmptyView()
        } content: {
            HStack(alignment: .top, spacing: 60) {
                Grid(horizontalSpacing: 0, verticalSpacing: 0) {
                    ForEach(0..<8, id: \.self) { row in
                        GridRow {
                            ForEach(0..<8, id: \.self) { column in
                                let index = row * 8 + column
                                let piece = game.board.indices.contains(index) ? game.board[index] : "None"
                                ZStack {
                                    Rectangle().fill((row + column).isMultiple(of: 2) ? Color(hex: 0xE9D1AB) : Color(hex: 0x8B5C3C))
                                    Text(piece == "Wolf" ? "🐺" : piece == "Sheep" ? "🐑" : "")
                                        .font(.system(size: 60))
                                }
                                .frame(width: 85, height: 85)
                            }
                        }
                    }
                }
                .environment(\.layoutDirection, .leftToRight)
                VStack(alignment: .leading, spacing: 18) {
                    ForEach(0..<2, id: \.self) { seat in
                        ScoreChip(state: state, seat: seat, fallback: labels.name(seat), texts: texts, server: server,
                                  score: game.board.filter { $0 == roles[seat] }.count,
                                  acting: game.winner == nil && game.turnSeat == seat) {
                            Text(texts.t(roles[seat]))
                        }
                    }
                }
                Spacer(minLength: 0)
            }
        }
    }
}

struct MancalaView: View {
    let game: MancalaState
    let state: SessionState
    let texts: Texts
    let server: URL

    private func count(_ index: Int) -> Int {
        game.bowls.indices.contains(index) ? game.bowls[index] : 0
    }

    var body: some View {
        let labels = BoardGameTexts(state: state, texts: texts, roles: ["East", "West"])
        GameScreen(state: state, texts: texts, server: server,
                   status: Text(labels.status(turn: game.currentTurn, winner: game.winner, draw: game.isDraw))) {
            EmptyView()
        } content: {
            VStack(alignment: .leading, spacing: 30) {
                HStack(spacing: 20) {
                    ForEach(0..<2, id: \.self) { seat in
                        ScoreChip(state: state, seat: seat, fallback: labels.name(seat), texts: texts, server: server,
                                  score: count(seat == 0 ? 6 : 13),
                                  acting: game.winner == nil && !game.isDraw && game.currentTurn == seat) {
                            Text(texts.t(seat == 0 ? "East" : "West"))
                        }
                    }
                }
                HStack(spacing: 16) {
                    bowl(13, store: true)
                    VStack(spacing: 16) {
                        HStack(spacing: 16) {
                            ForEach(Array((7...12).reversed()), id: \.self) { bowl($0) }
                        }
                        HStack(spacing: 16) {
                            ForEach(0..<6, id: \.self) { bowl($0) }
                        }
                    }
                    bowl(6, store: true)
                }
                .padding(30)
                .background(Color(hex: 0xA96838), in: RoundedRectangle(cornerRadius: 60))
                .environment(\.layoutDirection, .leftToRight)
            }
        }
    }

    private func bowl(_ index: Int, store: Bool = false) -> some View {
        Text(String(count(index)))
            .font(.system(size: 50, weight: .bold).monospacedDigit())
            .foregroundStyle(.white)
            .frame(width: store ? 140 : 160, height: store ? 360 : 170)
            .background(Color(hex: 0x6B3D22), in: RoundedRectangle(cornerRadius: store ? 70 : 85))
    }
}

struct NineMensMorrisView: View {
    let game: NineMensMorrisState
    let state: SessionState
    let texts: Texts
    let server: URL

    private let points: [(CGFloat, CGFloat)] = [
        (0, 0), (3, 0), (6, 0), (6, 3), (6, 6), (3, 6), (0, 6), (0, 3),
        (1, 1), (3, 1), (5, 1), (5, 3), (5, 5), (3, 5), (1, 5), (1, 3),
        (2, 2), (3, 2), (4, 2), (4, 3), (4, 4), (3, 4), (2, 4), (2, 3),
    ]

    var body: some View {
        let labels = BoardGameTexts(state: state, texts: texts, roles: ["White", "Black"])
        GameScreen(state: state, texts: texts, server: server,
                   status: Text(labels.status(turn: game.currentTurn, winner: game.winner, draw: game.isDraw))) {
            EmptyView()
        } content: {
            HStack(alignment: .top, spacing: 60) {
                board
                VStack(alignment: .leading, spacing: 18) {
                    ForEach(0..<2, id: \.self) { seat in
                        ScoreChip(state: state, seat: seat, fallback: labels.name(seat), texts: texts, server: server,
                                  score: game.board.filter { $0 == (seat == 0 ? "PlayerOne" : "PlayerTwo") }.count,
                                  extra: game.phase == "Placing" && game.piecesToPlace.indices.contains(seat)
                                    ? texts.t("{n} to place", ["n": game.piecesToPlace[seat]]) : nil,
                                  acting: game.winner == nil && !game.isDraw && game.currentTurn == seat) {
                            Text(texts.t(seat == 0 ? "White" : "Black"))
                        }
                    }
                }
                Spacer(minLength: 0)
            }
        }
    }

    private var board: some View {
        ZStack {
            RoundedRectangle(cornerRadius: 18).fill(Color(hex: 0xC8965D))
            Path { path in
                for inset in 0...2 {
                    let start = CGFloat(inset) * 90 + 70
                    let side = CGFloat(6 - 2 * inset) * 90
                    path.addRect(CGRect(x: start, y: start, width: side, height: side))
                }
                for (a, b) in [(1, 17), (3, 19), (5, 21), (7, 23)] {
                    path.move(to: position(a))
                    path.addLine(to: position(b))
                }
            }
            .stroke(Color(hex: 0x55391F), lineWidth: 5)
            ForEach(points.indices, id: \.self) { index in
                let piece = game.board.indices.contains(index) ? game.board[index] : "None"
                Circle()
                    .fill(piece == "PlayerOne" ? Color.white : piece == "PlayerTwo" ? Color.black : Color(hex: 0x55391F))
                    .frame(width: piece == "None" ? 16 : 54, height: piece == "None" ? 16 : 54)
                    .position(position(index))
            }
        }
        .frame(width: 680, height: 680)
        .environment(\.layoutDirection, .leftToRight)
    }

    private func position(_ index: Int) -> CGPoint {
        CGPoint(x: points[index].0 * 90 + 70, y: points[index].1 * 90 + 70)
    }
}
