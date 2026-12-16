import SwiftUI

/// Final Card as observers see it on the page on a TV (final-card.js): in the status line, the color to play and the
/// direction of play; on the felt, the hand's number at the top, at the screen's start, the draw pile and the open pile
/// with the players (the player to play outlined) at the start of the screen, in Hebrew at its end, and what the last
/// action did. The players are there with their cards and points, so there is no table of them.
struct FinalCardView: View {
    static let colors: [String: (Color, Color)] = [
        "Red": (Color(hex: 0xD62828), .white), "Yellow": (Color(hex: 0xE5A400), Theme.ink),
        "Green": (Color(hex: 0x23913A), .white), "Blue": (Color(hex: 0x1D5BD6), .white),
    ]
    /// The card sizes to try, the largest first: the first whose felt fits the screen's height is shown.
    static let sizes: [CGFloat] = Array(stride(from: 112, through: 40, by: -4))

    let game: FinalCardState
    let state: SessionState
    let texts: Texts
    let server: URL

    var body: some View {
        let finalCard = FinalCardTexts(game: game, state: state, texts: texts)
        GameScreen(state: state, texts: texts, server: server, status: Self.richText(StatusText.clean(finalCard.status)),
                   contentFillsAvailableHeight: true) {
            ViewThatFits {
                ForEach(Self.sizes, id: \.self) { size in
                    table(finalCard, cardSize: size)
                }
            }
            .animation(.easeInOut(duration: 0.3), value: game)
        } extra: {
            play(finalCard)
        }
    }

    private func table(_ finalCard: FinalCardTexts, cardSize: CGFloat) -> some View {
        let rtl = texts.isRightToLeft
        let sides = finalCard.sides
        return VStack(spacing: 18) {
            PlayersBesidePiles(rtl: rtl) {
                piles(finalCard, cardSize: cardSize)
            } start: {
                ForEach(sides.start, id: \.seat) { pill(finalCard, $0) }
            } end: {
                ForEach(sides.end, id: \.seat) { pill(finalCard, $0) }
            }
            .frame(maxHeight: .infinity)
            if !finalCard.message.isEmpty {
                Self.richText(finalCard.message).font(.system(size: 30, weight: .semibold)).foregroundStyle(Color.feltInk)
                    .multilineTextAlignment(.center)
            }
        }
        .frame(maxWidth: .infinity)
        .overlay(alignment: .topLeading) {
            Text(texts.t("Hand {n}", ["n": game.handNumber]))
                .font(.system(size: 34, weight: .bold)).foregroundStyle(Color.feltInk)
        }
        .felt()
        .frame(maxHeight: .infinity)
    }

    /// A text with its marked colors and cards (see `FinalCardTexts.parts`) as labels in their color.
    static func richText(_ text: String) -> Text {
        var string = AttributedString()
        for part in FinalCardTexts.parts(text) {
            var piece = AttributedString(part.color == nil ? part.text : "\u{2009}\(part.text)\u{2009}")
            if let color = part.color, let colors = colors[color] {
                piece.backgroundColor = colors.0
                piece.foregroundColor = colors.1
            }
            string += piece
        }
        return Text(string)
    }

    // The color to play with its suit (any card after a Crown) and the direction of play.
    private func play(_ finalCard: FinalCardTexts) -> some View {
        let (background, ink) = game.anyCard ? (Color.white, Theme.ink) : Self.colors[game.color] ?? (.white, Theme.ink)
        return HStack(spacing: 18) {
            Text(game.anyCard ? texts.t("Any card") : finalCard.colorText(game.color))
                .padding(.horizontal, 18)
                .padding(.vertical, 4)
                .background(background, in: Capsule())
                .foregroundStyle(ink)
            Text(game.direction == 1 ? "↻" : "↺").font(.system(size: 44, weight: .bold))
        }
        .font(.system(size: 30, weight: .bold))
    }

    private func piles(_ finalCard: FinalCardTexts, cardSize: CGFloat) -> some View {
        let wild = game.topCard.first == "W" && game.topCard != "WC"
        return HStack(spacing: 40) {
            VStack(spacing: 10) {
                CardView(text: nil, size: cardSize)
                Text(String(game.drawPile))
            }
            VStack(spacing: 10) {
                CardView(text: FinalCardState.face(game.topCard), size: cardSize)
                    .accessibilityLabel(finalCard.cardName(game.topCard))
                    .overlay {
                        if wild, let ring = Self.colors[game.color]?.0 {
                            RoundedRectangle(cornerRadius: 0.3 * cardSize + 12).strokeBorder(ring, lineWidth: 12).padding(-12)
                        }
                    }
                    .id(game.topCard)
                    .transition(.asymmetric(insertion: .move(edge: .bottom).combined(with: .opacity), removal: .identity))
                Text(texts.t("Open pile"))
            }
        }
        .font(.system(size: 26, weight: .semibold))
        .foregroundStyle(Color.feltInk)
        .environment(\.layoutDirection, .leftToRight)
    }

    // A player beside the piles: icon and name, 🛡 while protected, the cards they hold (their place once finished in a
    // pyramid) and, when playing for points, their points.
    private func pill(_ finalCard: FinalCardTexts, _ player: FinalCardState.Player) -> some View {
        TVPlayerPill(state: state, seat: player.seat, fallback: finalCard.name(player.seat), texts: texts, server: server,
                     cards: player.finished.map { "🏁 \($0)" } ?? texts.cards("{n} cards", player.cardCount, ["n": player.cardCount]),
                     points: game.end == "Score" ? texts.t("{n} points", ["n": player.score]) : nil,
                     turn: game.phase == "Playing" && game.turn == player.seat) {
            if player.protected {
                Text("🛡")
            }
        }
    }
}
