import SwiftUI

/// Spit as observers see it on the page (spit.js): the players' panel, with each player's name, cards and call, beside the
/// felt with the second player's cards at the top, the centre piles and how the last deal ended in the middle, and the
/// first player's cards at the bottom: their stock piles (the cards under each top card peeking out above it) and their
/// spit cards. A card just played lands on its pile. In a slap the piles show their thickness instead of their count, a
/// pile a player has tapped has their large icon on top, and when the deal ends the piles slide to the players who took them.
struct SpitView: View {
    /// The card sizes to try, the largest first: the first whose table fits the screen's height is shown.
    static let sizes: [CGFloat] = Array(stride(from: 80, through: 24, by: -2))

    let game: SpitState
    let state: SessionState
    let texts: Texts
    let server: URL
    @State private var leaving: SpitLeaving?
    @State private var flown = false

    var body: some View {
        let spit = SpitTexts(game: game, state: state, texts: texts)
        GameScreen(state: state, texts: texts, server: server, status: Text(StatusText.clean(spit.status)), contentFillsAvailableHeight: true) {
            TVPanels {
                // The top player's bubble first, as their piles are.
                ForEach([game.far, game.near].compactMap { $0 }, id: \.seat) { bubble(spit, $0) }
            } board: {
                ViewThatFits {
                    ForEach(Self.sizes, id: \.self) { size in
                        SpitBoard(game: game, texts: texts, spit: spit, server: server, cardSize: size, leaving: leaving, flown: flown)
                    }
                }
            }
            .animation(.easeOut(duration: 0.3), value: game)
            .onChange(of: game) { old, new in
                guard let taken = SpitLeaving(from: old, to: new) else {
                    return
                }
                leaving = taken
                flown = false
                withAnimation(.easeIn(duration: 0.8)) { flown = true }
                Task {
                    try? await Task.sleep(for: .seconds(0.9))
                    if leaving == taken {
                        leaving = nil
                    }
                }
            }
        }
    }

    private func bubble(_ spit: SpitTexts, _ player: SpitState.Player) -> some View {
        PlayerRow(stacked: true) {
            SeatLabel(seat: state.seat(player.seat), fallback: spit.name(player.seat), texts: texts, server: server, size: 36)
            if spit.showsCall(player) {
                Tag(text: spit.callWord, kind: .finished)
            }
        } middle: {
            Text(texts.cards("{n} cards", player.cards, ["n": player.cards])).foregroundStyle(Theme.muted)
        } end: {
            EmptyView()
        }
    }
}

/// The table at the card size `cardSize`: every part is sized from it.
private struct SpitBoard: View {
    let game: SpitState
    let texts: Texts
    let spit: SpitTexts
    let server: URL
    let cardSize: CGFloat
    let leaving: SpitLeaving?
    let flown: Bool

    var body: some View {
        VStack(spacing: 22) {
            if let far = game.far {
                side(far)
            }
            centre(spit)
            if !spit.message.isEmpty {
                Text(spit.message).font(.system(size: 28, weight: .semibold)).foregroundStyle(Color.feltInk)
                    .multilineTextAlignment(.center)
            }
            if let near = game.near {
                side(near)
            }
        }
        .environment(\.layoutDirection, .leftToRight)
    }

    // A player's cards: their stock piles and spit cards.
    private func side(_ player: SpitState.Player) -> some View {
        HStack(alignment: .bottom, spacing: 36) {
            HStack(alignment: .bottom, spacing: 14) {
                ForEach(Array(player.stock.enumerated()), id: \.offset) { _, pile in
                    stock(pile)
                }
            }
            reserve(player.spitCards)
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

    // The face-down spit cards, with their count.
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
                            claim(game.claims[safe: i] ?? nil)
                            if let leaving, leaving.piles.indices.contains(i), let top = leaving.piles[i].top {
                                slidingPile(leaving, i, top)
                            }
                        }
                        .frame(width: 2.6 * 1.2 * cardSize, height: 3.9 * 1.2 * cardSize)
                        .background(alignment: .top) { thickness(pile.count, show: game.slap) }
                        .padding(.bottom, game.slap ? thicknessHeight(pile.count) : 0)
                        if spit.showsCounts {
                            Text(texts.cards("{n} cards", pile.count, ["n": pile.count])).font(.system(size: 24, weight: .bold)).foregroundStyle(Color.feltInk)
                        }
                    }
                }
            }
        }
    }

    // The large icon of the player who tapped a pile in a slap, on top of it.
    @ViewBuilder
    private func claim(_ seat: Int?) -> some View {
        if let seat {
            IconView(icon: spit.state.seat(seat)?.icon, server: server, size: 1.5 * cardSize)
                .shadow(color: .black.opacity(0.5), radius: 8, y: 4)
                .transition(.scale(scale: 2).combined(with: .opacity))
        }
    }

    // A pile of the deal that has just ended, sliding to the player who took it: up to the top player, or down to the
    // bottom one.
    private func slidingPile(_ leaving: SpitLeaving, _ i: Int, _ top: String) -> some View {
        let owner = leaving.owners[i]
        let direction: CGFloat = owner == game.far?.seat ? -1 : owner == game.near?.seat ? 1 : 0
        return ZStack {
            CardView(text: top, size: 1.2 * cardSize)
            if let taker = leaving.claims[safe: i] ?? nil {
                IconView(icon: spit.state.seat(taker)?.icon, server: server, size: 1.5 * cardSize)
            }
        }
        .offset(y: flown ? direction * 5 * cardSize : 0)
        .scaleEffect(flown ? 0.45 : 1)
        .opacity(flown ? 0.25 : 1)
        .allowsHitTesting(false)
    }

    // The thickness of a pile in a slap: one step for each card, as the page shows it.
    private func thicknessHeight(_ count: Int) -> CGFloat {
        CGFloat(min(count, 52)) * 2.6 * 1.2 * cardSize / 60
    }

    @ViewBuilder
    private func thickness(_ count: Int, show: Bool) -> some View {
        if show {
            let height = thicknessHeight(count)
            RoundedRectangle(cornerRadius: 6)
                .fill(Color(white: 0.9))
                .frame(width: 2.6 * 1.2 * cardSize - 8, height: 3.9 * 1.2 * cardSize + height)
                .shadow(color: .black.opacity(0.4), radius: 6, y: 4)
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

private extension Array {
    /// The element at `index`, or nil when there is none.
    subscript(safe index: Int) -> Element? { indices.contains(index) ? self[index] : nil }
}
