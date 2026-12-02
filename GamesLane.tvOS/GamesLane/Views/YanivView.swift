import SwiftUI

/// Yaniv as observers see it on the page (yaniv.js): on the felt, the closed pile and the open pile's top card, the last
/// turn and the Yaniv call, and after a round every player's hand with its score and points; then the players' table.
struct YanivView: View {
    let game: YanivState
    let state: SessionState
    let texts: Texts
    let server: URL

    var body: some View {
        let yaniv = YanivTexts(game: game, state: state, texts: texts)
        GameScreen(state: state, texts: texts, server: server, status: Text(yaniv.status)) {
            EmptyView()
        } content: {
            VStack(spacing: 22) {
                VStack(spacing: 18) {
                    piles
                    if !yaniv.message.isEmpty {
                        Text(yaniv.message).font(.system(size: 30, weight: .semibold)).foregroundStyle(Color.feltInk)
                            .multilineTextAlignment(.center)
                    }
                    if game.phase != "Playing", let result = game.lastResult {
                        results(yaniv, result)
                    }
                }
                .frame(maxWidth: .infinity)
                .felt()
                PlayersTable(head: yaniv.round, count: game.players.count) {
                    ForEach(game.players, id: \.seat) { player in
                        PlayerRow(turn: game.phase == "Playing" && game.turn == player.seat, faded: player.isOut) {
                            SeatLabel(seat: state.seat(player.seat), fallback: yaniv.name(player.seat), texts: texts, server: server, size: 36)
                            if game.caller == player.seat && game.phase == "Playing" {
                                Tag(text: texts.t("Yaniv!"), kind: .yaniv)
                            }
                            if player.isOut {
                                Tag(text: texts.t("Out"), kind: .poor)
                            }
                        } end: {
                            Text("🂠 \(player.cardCount)").foregroundStyle(Theme.muted)
                            Text(texts.t("{n} points", ["n": player.score])).bold()
                        }
                    }
                }
            }
            .animation(.easeInOut(duration: 0.3), value: game)
        }
    }

    private var piles: some View {
        HStack(spacing: 40) {
            VStack(spacing: 10) {
                CardView(text: nil, size: 64)
                Text(String(game.closedPile))
            }
            VStack(spacing: 10) {
                if let top = game.openTop {
                    CardView(text: top, size: 64)
                        .id(top)
                        .transition(.asymmetric(insertion: .move(edge: .bottom).combined(with: .opacity), removal: .identity))
                } else {
                    RoundedRectangle(cornerRadius: 0.3 * 64)
                        .strokeBorder(Color.white.opacity(0.35), lineWidth: 2)
                        .frame(width: 2.6 * 64, height: 3.9 * 64)
                }
                Text(texts.t("Open pile"))
            }
        }
        .font(.system(size: 26, weight: .semibold))
        .foregroundStyle(Color.feltInk)
        .environment(\.layoutDirection, .leftToRight)
    }

    // Each player's hand after a round: who called Yaniv (or was Assaf), the winner, the bonus, the players out, the
    // hand's score and the points.
    private func results(_ yaniv: YanivTexts, _ result: YanivState.Result) -> some View {
        LazyVGrid(columns: Array(repeating: GridItem(.flexible(), spacing: 14), count: result.players.count > 3 ? 2 : 1), spacing: 12) {
            ForEach(result.players, id: \.seat) { player in
                VStack(alignment: .leading, spacing: 10) {
                    HStack(spacing: 12) {
                        SeatLabel(seat: state.seat(player.seat), fallback: yaniv.name(player.seat), texts: texts, server: server, size: 34)
                        if player.seat == result.callerSeat {
                            Tag(text: texts.t(result.assaf ? "Assaf!" : "Yaniv!"), kind: result.assaf ? .assaf : .yaniv)
                        }
                        if player.seat == result.winnerSeat {
                            Tag(text: "🏆 \(texts.t("Winner"))", kind: .finished)
                        }
                        if player.bonus {
                            Tag(text: texts.t("Bonus −50"), kind: .finished)
                        }
                        if player.isOut {
                            Tag(text: texts.t("Out"), kind: .poor)
                        }
                        Spacer(minLength: 8)
                        Text("\(texts.t("Hand: {n}", ["n": player.handScore])) · +\(player.points)").bold()
                    }
                    CardRow(cards: player.cards, size: 26, spacing: 6)
                }
                .font(.system(size: 26, weight: .semibold))
                .lineLimit(1)
                .padding(14)
                .background(Color.white.opacity(0.92), in: RoundedRectangle(cornerRadius: 14))
                .foregroundStyle(Theme.ink)
            }
        }
    }
}
