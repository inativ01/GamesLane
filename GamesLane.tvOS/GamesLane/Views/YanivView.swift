import SwiftUI

/// Yaniv as observers see it on the page on a TV (yaniv.js): on the felt, the round at the top, at the screen's start, the
/// closed pile and the open pile's top card with the players beside them (the player to play outlined), the last turn
/// and the Yaniv call, and after a round every player's hand with its score and points.
struct YanivView: View {
    /// The card sizes to try, the largest first: the first whose felt fits the screen's height is shown.
    static let sizes: [CGFloat] = Array(stride(from: 112, through: 40, by: -4))

    let game: YanivState
    let state: SessionState
    let texts: Texts
    let server: URL

    var body: some View {
        let yaniv = YanivTexts(game: game, state: state, texts: texts)
        GameScreen(state: state, texts: texts, server: server, status: Text(StatusText.clean(yaniv.status)), contentFillsAvailableHeight: true) {
            ViewThatFits {
                ForEach(Self.sizes, id: \.self) { size in
                    table(yaniv, cardSize: size)
                }
            }
            .animation(.easeInOut(duration: 0.3), value: game)
        }
    }

    private func table(_ yaniv: YanivTexts, cardSize: CGFloat) -> some View {
        let rtl = texts.isRightToLeft
        let sides = TVSides.split(game.players)
        return VStack(spacing: 18) {
            PlayersBesidePiles(rtl: rtl) {
                piles(cardSize: cardSize)
            } start: {
                ForEach(sides.start, id: \.seat) { pill(yaniv, $0) }
            } end: {
                ForEach(sides.end, id: \.seat) { pill(yaniv, $0) }
            }
            .frame(maxHeight: .infinity)
            if !yaniv.message.isEmpty {
                Text(yaniv.message).font(.system(size: 30, weight: .semibold)).foregroundStyle(Color.feltInk)
                    .multilineTextAlignment(.center)
            }
            if game.phase != "Playing", let result = game.lastResult {
                results(yaniv, result)
            }
        }
        .frame(maxWidth: .infinity)
        .overlay(alignment: .topLeading) {
            Text(yaniv.round).font(.system(size: 34, weight: .bold)).foregroundStyle(Color.feltInk)
        }
        .felt()
        .frame(maxHeight: .infinity)
    }

    // A player beside the piles: icon and name, Yaniv once called, Out, the cards in hand and the points.
    private func pill(_ yaniv: YanivTexts, _ player: YanivState.Player) -> some View {
        TVPlayerPill(state: state, seat: player.seat, fallback: yaniv.name(player.seat), texts: texts, server: server,
                     cards: texts.cards("{n} cards", player.cardCount, ["n": player.cardCount]), points: texts.t("{n} points", ["n": player.score]),
                     turn: game.phase == "Playing" && game.turn == player.seat, faded: player.isOut) {
            if game.caller == player.seat && game.phase == "Playing" {
                Tag(text: texts.t("Yaniv!"), kind: .yaniv)
            }
            if player.isOut {
                Tag(text: texts.t("Out"), kind: .poor)
            }
        }
    }

    private func piles(cardSize: CGFloat) -> some View {
        HStack(spacing: 40) {
            VStack(spacing: 10) {
                CardView(text: nil, size: cardSize)
                Text(String(game.closedPile))
            }
            VStack(spacing: 10) {
                if let top = game.openTop {
                    CardView(text: top, size: cardSize)
                        .id(top)
                        .transition(.asymmetric(insertion: .move(edge: .bottom).combined(with: .opacity), removal: .identity))
                } else {
                    RoundedRectangle(cornerRadius: 0.3 * cardSize)
                        .strokeBorder(Color.white.opacity(0.35), lineWidth: 2)
                        .frame(width: 2.6 * cardSize, height: 3.9 * cardSize)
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
                            Tag(text: texts.t("Bonus −{n}", ["n": player.bonusPoints]), kind: .finished)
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
