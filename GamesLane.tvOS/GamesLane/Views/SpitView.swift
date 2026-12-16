import SwiftUI

/// Spit / Speed as observers see it on the page (spit.js): on the felt, the second player at the top, the centre piles
/// (with Speed's side piles at both ends) and how the last deal ended in the middle, and the first player at the bottom.
/// Each player's side has their name, cards and call, and in Spit their stock piles (the cards under each top card
/// peeking out above it) and spit cards, in Speed the backs of their hand and their draw pile. A card just played lands
/// on its pile.
struct SpitView: View {
    /// The card sizes to try, the largest first: the first whose table fits the screen's height is shown.
    static let sizes: [CGFloat] = Array(stride(from: 80, through: 24, by: -2))

    let game: SpitState
    let state: SessionState
    let texts: Texts
    let server: URL

    var body: some View {
        let spit = SpitTexts(game: game, state: state, texts: texts)
        GameScreen(state: state, texts: texts, server: server, status: Text(StatusText.clean(spit.status)), contentFillsAvailableHeight: true) {
            ViewThatFits {
                ForEach(Self.sizes, id: \.self) { size in
                    SpitBoard(game: game, state: state, texts: texts, server: server, spit: spit, cardSize: size)
                }
            }
            .animation(.easeOut(duration: 0.3), value: game)
        }
    }
}

/// The table at the card size `cardSize`: every part is sized from it.
private struct SpitBoard: View {
    let game: SpitState
    let state: SessionState
    let texts: Texts
    let server: URL
    let spit: SpitTexts
    let cardSize: CGFloat

    var body: some View {
        VStack(spacing: 22) {
            if let far = game.far {
                side(spit, far)
            }
            centre(spit)
            if !spit.message.isEmpty {
                Text(spit.message).font(.system(size: 28, weight: .semibold)).foregroundStyle(Color.feltInk)
                    .multilineTextAlignment(.center)
            }
            if let near = game.near {
                side(spit, near)
            }
        }
        .frame(maxWidth: .infinity)
        .felt()
        .environment(\.layoutDirection, .leftToRight)
    }

    // A player's side: their name and cards (and call) beside their piles, as the page does on a landscape screen.
    private func side(_ spit: SpitTexts, _ player: SpitState.Player) -> some View {
        let head = VStack(alignment: texts.isRightToLeft ? .trailing : .leading, spacing: 8) {
            SeatLabel(seat: state.seat(player.seat), fallback: spit.name(player.seat), texts: texts, server: server, size: 36).bold()
            HStack(spacing: 12) {
                Text(texts.cards("{n} cards", player.cards, ["n": player.cards])).opacity(0.85)
                if spit.showsCall(player) {
                    Tag(text: spit.callWord, kind: .finished)
                }
            }
        }
        .font(.system(size: 28, weight: .semibold))
        .environment(\.layoutDirection, texts.isRightToLeft ? .rightToLeft : .leftToRight)
        .frame(width: 400, alignment: texts.isRightToLeft ? .trailing : .leading)
        let row = HStack(alignment: .bottom, spacing: 36) {
            if game.isSpeed {
                HStack(spacing: 10) {
                    ForEach(0..<player.hand, id: \.self) { _ in
                        CardView(text: nil, size: cardSize)
                    }
                }
                reserve(player.draw)
            } else {
                HStack(alignment: .bottom, spacing: 14) {
                    ForEach(Array(player.stock.enumerated()), id: \.offset) { _, pile in
                        stock(pile)
                    }
                }
                reserve(player.spitCards)
            }
        }
        return HStack(alignment: .center, spacing: 24) {
            if texts.isRightToLeft {
                Color.clear.frame(width: 400, height: 1)
                row.frame(maxWidth: .infinity)
                head
            } else {
                head
                row.frame(maxWidth: .infinity)
                Color.clear.frame(width: 400, height: 1)
            }
        }
    }

    // A stock pile: its top card (face up, or the back of one not turned up yet), with the cards under it peeking out
    // above it, each a little higher.
    private func stock(_ pile: SpitState.StockPile) -> some View {
        let total = pile.faceDown + pile.faceUp.count
        let under: [String?] = Array((Array(repeating: nil, count: pile.faceDown) + pile.faceUp.map { Optional($0) }).prefix(max(0, total - 1)))
        let step = 0.28 * cardSize
        return ZStack(alignment: .top) {
            ForEach(Array(under.enumerated()), id: \.offset) { i, card in
                CardView(text: card, size: cardSize).offset(y: CGFloat(i) * step)
            }
            Group {
                if total == 0 {
                    emptySlot()
                } else {
                    CardView(text: pile.faceUp.last, size: cardSize).id(pile.faceUp.last ?? "back-\(total)")
                }
            }
            .offset(y: CGFloat(under.count) * step)
        }
        .frame(height: 3.9 * cardSize + CGFloat(under.count) * step, alignment: .top)
    }

    // A face-down pile (spit cards, a draw pile or a side pile) with its count.
    private func reserve(_ count: Int) -> some View {
        VStack(spacing: 6) {
            if count > 0 {
                CardView(text: nil, size: cardSize)
            } else {
                emptySlot()
            }
            Text(String(count)).font(.system(size: 24, weight: .bold)).foregroundStyle(Color.feltInk)
        }
    }

    private func centre(_ spit: SpitTexts) -> some View {
        HStack(spacing: 40) {
            if game.isSpeed, game.sidePiles.count == 2 {
                reserve(game.sidePiles[0])
            }
            ForEach(Array(game.piles.enumerated()), id: \.offset) { i, pile in
                if spit.showsPile(i) {
                    VStack(spacing: 8) {
                        ZStack {
                            emptySlot(1.2 * cardSize)
                            if let top = pile.top {
                                CardView(text: top, size: 1.2 * cardSize)
                                    .id(top)
                                    .transition(.asymmetric(insertion: .scale(scale: 1.3).combined(with: .opacity), removal: .identity))
                            }
                        }
                        .frame(width: 2.6 * 1.2 * cardSize, height: 3.9 * 1.2 * cardSize)
                        Text(texts.cards("{n} cards", pile.count, ["n": pile.count])).font(.system(size: 24, weight: .bold)).foregroundStyle(Color.feltInk)
                    }
                }
            }
            if game.isSpeed, game.sidePiles.count == 2 {
                reserve(game.sidePiles[1])
            }
        }
    }

    private func emptySlot(_ size: CGFloat? = nil) -> some View {
        let size = size ?? cardSize
        return RoundedRectangle(cornerRadius: 0.3 * size)
            .strokeBorder(Color.white.opacity(0.35), lineWidth: 2)
            .background(Color.white.opacity(0.1), in: RoundedRectangle(cornerRadius: 0.3 * size))
            .frame(width: 2.6 * size, height: 3.9 * size)
    }
}
