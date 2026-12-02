import SwiftUI

/// Spit / Speed as observers see it on the page (spit.js): on the felt, the second player at the top, the centre piles
/// (with Speed's side piles at both ends) and how the last deal ended in the middle, and the first player at the bottom.
/// Each player's side has their name, cards and call, and in Spit their stock piles (the cards under each top card
/// peeking out above it) and spit cards, in Speed the backs of their hand and their draw pile. A card just played lands
/// on its pile.
struct SpitView: View {
    static let cardSize: CGFloat = 50

    let game: SpitState
    let state: SessionState
    let texts: Texts
    let server: URL

    var body: some View {
        let spit = SpitTexts(game: game, state: state, texts: texts)
        GameScreen(state: state, texts: texts, server: server, status: Text(spit.status)) {
            EmptyView()
        } content: {
            VStack(spacing: 22) {
                if let far = game.far {
                    side(spit, far, near: false)
                }
                centre(spit)
                if !spit.message.isEmpty {
                    Text(spit.message).font(.system(size: 28, weight: .semibold)).foregroundStyle(Color.feltInk)
                        .multilineTextAlignment(.center)
                }
                if let near = game.near {
                    side(spit, near, near: true)
                }
            }
            .frame(maxWidth: .infinity)
            .felt()
            .environment(\.layoutDirection, .leftToRight)
            .animation(.easeOut(duration: 0.3), value: game)
        }
    }

    private func side(_ spit: SpitTexts, _ player: SpitState.Player, near: Bool) -> some View {
        let head = HStack(spacing: 16) {
            SeatLabel(seat: state.seat(player.seat), fallback: spit.name(player.seat), texts: texts, server: server, size: 36).bold()
            Text(texts.t("{n} cards", ["n": player.cards])).opacity(0.85)
            if spit.showsCall(player) {
                Tag(text: spit.callWord, kind: .finished)
            }
        }
        .font(.system(size: 28, weight: .semibold))
        .environment(\.layoutDirection, texts.isRightToLeft ? .rightToLeft : .leftToRight)
        let row = HStack(alignment: .bottom, spacing: 36) {
            if game.isSpeed {
                HStack(spacing: 10) {
                    ForEach(0..<player.hand, id: \.self) { _ in
                        CardView(text: nil, size: Self.cardSize)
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
        return VStack(spacing: 12) {
            if near {
                row
                head
            } else {
                head
                row
            }
        }
    }

    // A stock pile: its top card (face up, or the back of one not turned up yet), with the cards under it peeking out
    // above it, each a little higher.
    private func stock(_ pile: SpitState.StockPile) -> some View {
        let total = pile.faceDown + pile.faceUp.count
        let under: [String?] = Array((Array(repeating: nil, count: pile.faceDown) + pile.faceUp.map { Optional($0) }).prefix(max(0, total - 1)))
        let step = 0.28 * Self.cardSize
        return ZStack(alignment: .top) {
            ForEach(Array(under.enumerated()), id: \.offset) { i, card in
                CardView(text: card, size: Self.cardSize).offset(y: CGFloat(i) * step)
            }
            Group {
                if total == 0 {
                    emptySlot()
                } else {
                    CardView(text: pile.faceUp.last, size: Self.cardSize).id(pile.faceUp.last ?? "back-\(total)")
                }
            }
            .offset(y: CGFloat(under.count) * step)
        }
        .frame(height: 3.9 * Self.cardSize + CGFloat(under.count) * step, alignment: .top)
    }

    // A face-down pile (spit cards, a draw pile or a side pile) with its count.
    private func reserve(_ count: Int) -> some View {
        VStack(spacing: 6) {
            if count > 0 {
                CardView(text: nil, size: Self.cardSize)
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
                            emptySlot(1.2 * Self.cardSize)
                            if let top = pile.top {
                                CardView(text: top, size: 1.2 * Self.cardSize)
                                    .id(top)
                                    .transition(.asymmetric(insertion: .scale(scale: 1.3).combined(with: .opacity), removal: .identity))
                            }
                        }
                        .frame(width: 2.6 * 1.2 * Self.cardSize, height: 3.9 * 1.2 * Self.cardSize)
                        Text(texts.t("{n} cards", ["n": pile.count])).font(.system(size: 24, weight: .bold)).foregroundStyle(Color.feltInk)
                    }
                }
            }
            if game.isSpeed, game.sidePiles.count == 2 {
                reserve(game.sidePiles[1])
            }
        }
    }

    private func emptySlot(_ size: CGFloat = cardSize) -> some View {
        RoundedRectangle(cornerRadius: 0.3 * size)
            .strokeBorder(Color.white.opacity(0.35), lineWidth: 2)
            .background(Color.white.opacity(0.1), in: RoundedRectangle(cornerRadius: 0.3 * size))
            .frame(width: 2.6 * size, height: 3.9 * size)
    }
}
