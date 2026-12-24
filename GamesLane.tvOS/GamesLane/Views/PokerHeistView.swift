import SwiftUI

/// Poker Heist as observers see it on the page (poker-heist.js, `body.observer main.poker-heist` in styles.css): the
/// table on the felt, its head with the heist and the vaults and alarms so far, then the shared cards, the chips in the
/// middle, the chip table and the hands revealed so far, with the heist's cards in a column on the right (or, without
/// them, the revealed hands beside the chip table). Like the page, the table is drawn at the largest size at which it
/// fits the screen.
struct PokerHeistView: View {
    static let sizes: [CGFloat] = Array(stride(from: 80, through: 16, by: -2))

    let game: PokerHeistState
    let state: SessionState
    let texts: Texts
    let server: URL

    var body: some View {
        let heist = PokerHeistTexts(game: game, state: state, texts: texts)
        GameScreen(state: state, texts: texts, server: server, status: Text(StatusText.clean(heist.status)), contentFillsAvailableHeight: true) {
            ViewThatFits(in: .vertical) {
                ForEach(Self.sizes, id: \.self) { size in
                    PokerHeistTable(heist: heist, server: server, f: size)
                }
            }
            .animation(.easeInOut(duration: 0.3), value: game)
        }
    }
}

/// The table at the font size `f` (the page's `.table-view` font size): every part is sized from it.
struct PokerHeistTable: View {
    let heist: PokerHeistTexts
    let server: URL
    let f: CGFloat
    @Environment(\.cardLook) private var look

    var body: some View {
        let game = heist.game
        let inner = GameScreen<EmptyView, EmptyView>.width - 1.8 * f
        let side = (inner - 1.5 * f) / 3
        VStack(spacing: 0) {
            HStack(spacing: 0.9 * f) {
                Text("\(heist.texts.t("Heist")) ") + Text(String(game.heist)).bold().foregroundColor(Theme.gold)
                Text("💰 ") + Text("\(game.vaults)/\(PokerHeistTexts.toFinish)").bold().foregroundColor(Theme.gold)
                Text("🚨 ") + Text("\(game.alarms)/\(PokerHeistTexts.toFinish)").bold().foregroundColor(Theme.gold)
            }
            .font(.system(size: f))
            .padding(.horizontal, 0.75 * f)
            .padding(.vertical, 0.4 * f)
            .frame(maxWidth: .infinity, alignment: .leading)
            .background(.black.opacity(0.25))
            Group {
                if !game.cards.isEmpty {
                    HStack(alignment: .top, spacing: 1.5 * f) {
                        VStack(spacing: 0.5 * f) {
                            top(width: 2 * side)
                            ChipTableView(heist: heist, server: server, f: f, width: 2 * side)
                            if !game.revealed.isEmpty {
                                RevealedHandsView(heist: heist, server: server, f: f)
                            }
                        }
                        .frame(maxWidth: .infinity)
                        HeistCardsView(heist: heist, f: f)
                            .frame(width: side)
                    }
                } else {
                    VStack(spacing: 0.5 * f) {
                        top(width: inner)
                        HStack(alignment: .top, spacing: 1.5 * f) {
                            ChipTableView(heist: heist, server: server, f: f,
                                          width: game.revealed.isEmpty ? inner : (inner - 1.5 * f) / 2)
                            if !game.revealed.isEmpty {
                                RevealedHandsView(heist: heist, server: server, f: f)
                            }
                        }
                    }
                }
            }
            .padding(.horizontal, 0.9 * f)
            .padding(.vertical, 0.6 * f)
        }
        .foregroundStyle(Color(hex: 0xF3EFE6))
        .background(EllipticalGradient(stops: [.init(color: Color(hex: 0x2F6B45), location: 0), .init(color: Color(hex: 0x1C4A2D), location: 0.75)],
                                       center: UnitPoint(x: 0.5, y: 0.3)), in: RoundedRectangle(cornerRadius: 24))
        .clipShape(RoundedRectangle(cornerRadius: 24))
        .shadow(color: Theme.ink.opacity(0.08), radius: 2, y: 2)
    }

    // The shared cards, and while betting, the chips not taken yet in the current stage.
    @ViewBuilder
    private func top(width: CGFloat) -> some View {
        let game = heist.game
        let slots = (0..<5).map { $0 < game.communityCards.count ? game.communityCards[$0] : nil }
        let size = CardSlotView.size(of: slots, tiles: look.tiles, largest: 1.8 * f, width: width, spacing: 11)
        HStack(alignment: .top, spacing: 11) {
            ForEach(0..<5, id: \.self) { i in
                CardSlotView(cards: slots[i], size: size)
            }
        }
        .environment(\.layoutDirection, .leftToRight)
        if game.phase == "Betting" {
            HStack(spacing: 0.35 * f) {
                Text(heist.texts.t("Middle:"))
                if game.middleChips.isEmpty {
                    Text(heist.texts.t("none")).opacity(0.7)
                }
                ForEach(game.middleChips, id: \.self) { number in
                    ChipView(stage: game.stage, label: String(number), size: f)
                }
            }
            .font(.system(size: f))
        }
    }
}

/// The hands revealed so far, from the lowest red chip, two to a row: the red chip, the player and the pocket cards,
/// and under them the hand's ranking and five card values; a hand at least as strong as the one before it is framed in
/// green, a weaker one in red, with the first reason in red.
struct RevealedHandsView: View {
    let heist: PokerHeistTexts
    let server: URL
    let f: CGFloat

    var body: some View {
        let texts = heist.texts
        LazyVGrid(columns: [GridItem(.flexible(), spacing: 0.35 * f), GridItem(.flexible(), spacing: 0.35 * f)], spacing: 0.35 * f) {
            ForEach(heist.game.revealed, id: \.seat) { hand in
                VStack(alignment: .leading, spacing: 0.25 * f) {
                    HStack(spacing: 0.5 * f) {
                        ChipView(stage: 3, label: heist.game.chip(3, hand.seat).map(String.init) ?? "", size: 0.9 * f)
                        SeatLabel(seat: heist.state.seat(hand.seat), fallback: heist.seatName(hand.seat), texts: texts, server: server, size: 1.2 * f)
                            .font(.system(size: f))
                            .frame(maxWidth: .infinity, alignment: .leading)
                        HStack(spacing: 11) {
                            ForEach(Array(hand.cards.enumerated()), id: \.offset) { _, card in
                                CardView(text: card, size: 0.9 * f)
                            }
                        }
                        .environment(\.layoutDirection, .leftToRight)
                    }
                    (handName(hand, texts) + (heist.hasMuscle(hand.seat) ? Text("  💪 \(heist.cardName("muscle"))") : Text("")))
                        .font(.system(size: 0.85 * f, weight: .heavy))
                }
                .padding(.horizontal, 0.5 * f)
                .padding(.vertical, 0.35 * f)
                .background(.white.opacity(0.08), in: RoundedRectangle(cornerRadius: 20))
                .overlay(RoundedRectangle(cornerRadius: 20).strokeBorder(hand.inOrder ? Color(hex: 0x4CD17A) : Color(hex: 0xFF6B5E), lineWidth: 8))
                .transition(.move(edge: .bottom).combined(with: .opacity))
            }
        }
    }

    // "Two pair: 9, 9, 5, 5, K", with the first reason the hand is weaker than the one before it in red.
    private func handName(_ hand: PokerHeistState.RevealedHand, _ texts: Texts) -> Text {
        func part(_ text: String, wrong: Bool = false) -> AttributedString {
            var part = AttributedString(text)
            if wrong {
                part.foregroundColor = Color(hex: 0xFF6B5E)
            }
            return part
        }
        var name = part(texts.server(hand.ranking), wrong: hand.wrongRanking) + part(": ")
        for (index, value) in hand.values.enumerated() {
            name += part(index == 0 ? "" : ", ") + part(value, wrong: hand.wrongValues.contains(index))
        }
        return Text(name)
    }
}

/// Scales its content down, never up, so it fits the space it is given.
struct FitToScreen<Content: View>: View {
    @ViewBuilder let content: Content
    var fillsAvailableHeight = false
    @State private var contentSize = CGSize.zero

    init(fillsAvailableHeight: Bool = false, @ViewBuilder content: () -> Content) {
        self.fillsAvailableHeight = fillsAvailableHeight
        self.content = content()
    }

    var body: some View {
        GeometryReader { geometry in
            let scale = contentSize.width > 0 && contentSize.height > 0
                ? min(1, geometry.size.width / contentSize.width, geometry.size.height / contentSize.height)
                : 1
            content
                .fixedSize(horizontal: true, vertical: !fillsAvailableHeight)
                .onGeometryChange(for: CGSize.self) { $0.size } action: { contentSize = $0 }
                .scaleEffect(scale, anchor: .top)
                .frame(width: geometry.size.width, height: geometry.size.height, alignment: .top)
        }
    }
}
