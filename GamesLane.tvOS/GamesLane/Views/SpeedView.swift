import SwiftUI

/// Speed as observers see it on the page on a TV (speed.js): on the felt, the two centre piles, each with its side pile
/// beside it, and under them the match's facts and the two players side by side (in seat order, from the right in
/// Hebrew), each with their call, their wins in a match, and the cards in their hand and in their draw pile. The hands are hidden, so no cards of theirs show. A card just
/// played lands on its pile.
struct SpeedView: View {
    /// The card sizes to try, the largest first: the first whose felt fits the screen's height is shown.
    static let sizes: [CGFloat] = Array(stride(from: 112, through: 40, by: -4))

    let game: SpeedState
    let state: SessionState
    let texts: Texts
    let server: URL

    var body: some View {
        let speed = SpeedTexts(game: game, state: state, texts: texts)
        GameScreen(state: state, texts: texts, server: server, status: Text(StatusText.clean(speed.status)), contentFillsAvailableHeight: true) {
            ViewThatFits {
                ForEach(Self.sizes, id: \.self) { size in
                    table(speed, cardSize: size)
                }
            }
            .animation(.easeOut(duration: 0.3), value: game)
        }
    }

    private func table(_ speed: SpeedTexts, cardSize: CGFloat) -> some View {
        VStack(spacing: 44) {
            piles(cardSize: cardSize)
            VStack(spacing: 16) {
                if let facts = speed.facts {
                    Text(facts).font(.system(size: 30, weight: .bold)).foregroundStyle(Color.feltInk)
                }
                HStack(spacing: 40) {
                    ForEach(game.players, id: \.seat) { pill(speed, $0) }
                }
                .environment(\.layoutDirection, texts.isRightToLeft ? .rightToLeft : .leftToRight)
            }
        }
        .frame(maxWidth: .infinity, maxHeight: .infinity)
        .felt()
        .frame(maxHeight: .infinity)
    }

    // The side piles at both ends (face down, with their counts) and the centre piles between them.
    private func piles(cardSize: CGFloat) -> some View {
        HStack(spacing: 40) {
            if game.sidePiles.count == 2 {
                side(game.sidePiles[0], cardSize: cardSize)
            }
            ForEach(Array(game.piles.enumerated()), id: \.offset) { _, pile in
                VStack(spacing: 10) {
                    ZStack {
                        emptySlot(cardSize)
                        if let top = pile.top {
                            CardView(text: top, size: cardSize)
                                .id(top)
                                .transition(.asymmetric(insertion: .scale(scale: 1.3).combined(with: .opacity), removal: .identity))
                        }
                    }
                    .frame(width: 2.6 * cardSize, height: 3.9 * cardSize)
                    Text(texts.cards("{n} cards", pile.count, ["n": pile.count]))
                }
            }
            if game.sidePiles.count == 2 {
                side(game.sidePiles[1], cardSize: cardSize)
            }
        }
        .font(.system(size: 26, weight: .semibold))
        .foregroundStyle(Color.feltInk)
        .environment(\.layoutDirection, .leftToRight)
    }

    private func side(_ count: Int, cardSize: CGFloat) -> some View {
        VStack(spacing: 10) {
            if count > 0 {
                CardView(text: nil, size: cardSize)
            } else {
                emptySlot(cardSize)
            }
            Text(String(count))
        }
    }

    // A player beside the piles: icon and name, Flip! once called, the cards in their hand and in their draw pile; the
    // winner outlined.
    private func pill(_ speed: SpeedTexts, _ player: SpeedState.Player) -> some View {
        TVPlayerPill(state: state, seat: player.seat, fallback: speed.name(player.seat), texts: texts, server: server,
                     cards: speed.handText(player), points: speed.drawText(player),
                     turn: game.phase == "Over" && game.winner == player.seat, width: 520) {
            if speed.showsCall(player) {
                Tag(text: speed.callWord, kind: .finished)
            }
            if let wins = speed.winsText(player) {
                Tag(text: wins)
            }
        }
    }

    private func emptySlot(_ size: CGFloat) -> some View {
        RoundedRectangle(cornerRadius: 0.3 * size)
            .strokeBorder(Color.white.opacity(0.35), lineWidth: 2)
            .background(Color.white.opacity(0.1), in: RoundedRectangle(cornerRadius: 0.3 * size))
            .frame(width: 2.6 * size, height: 3.9 * size)
    }
}
