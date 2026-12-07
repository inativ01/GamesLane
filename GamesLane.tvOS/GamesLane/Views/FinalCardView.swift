import SwiftUI

/// Final Card as observers see it on the page (final-card.js): in the status line, the color to play and the direction
/// of play; on the felt, the draw pile and the open pile with the players beside them (the player to play outlined) and
/// what the last action did; then the players' table.
struct FinalCardView: View {
    static let colors: [String: (Color, Color)] = [
        "Red": (Color(hex: 0xD62828), .white), "Yellow": (Color(hex: 0xE5A400), Theme.ink),
        "Green": (Color(hex: 0x23913A), .white), "Blue": (Color(hex: 0x1D5BD6), .white),
    ]

    let game: FinalCardState
    let state: SessionState
    let texts: Texts
    let server: URL

    var body: some View {
        let finalCard = FinalCardTexts(game: game, state: state, texts: texts)
        GameScreen(state: state, texts: texts, server: server, status: Self.richText(finalCard.status)) {
            EmptyView()
        } extra: {
            play(finalCard)
        } content: {
            VStack(spacing: 22) {
                VStack(spacing: 18) {
                    HStack(spacing: 30) {
                        side(finalCard, finalCard.sides.left).frame(maxWidth: .infinity, alignment: .leading)
                        piles(finalCard)
                        side(finalCard, finalCard.sides.right).frame(maxWidth: .infinity, alignment: .trailing)
                    }
                    if !finalCard.message.isEmpty {
                        Self.richText(finalCard.message).font(.system(size: 30, weight: .semibold)).foregroundStyle(Color.feltInk)
                            .multilineTextAlignment(.center)
                    }
                }
                .frame(maxWidth: .infinity)
                .felt()
                PlayersTable(head: texts.t("Hand {n}", ["n": game.handNumber]), count: game.players.count) {
                    ForEach(game.players, id: \.seat) { player in
                        row(finalCard, player)
                    }
                }
            }
            .animation(.easeInOut(duration: 0.3), value: game)
        }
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

    private func piles(_ finalCard: FinalCardTexts) -> some View {
        let wild = game.topCard.first == "W" && game.topCard != "WC"
        return HStack(spacing: 40) {
            VStack(spacing: 10) {
                CardView(text: nil, size: 64)
                Text(String(game.drawPile))
            }
            VStack(spacing: 10) {
                CardView(text: FinalCardState.face(game.topCard), size: 64)
                    .accessibilityLabel(finalCard.cardName(game.topCard))
                    .overlay {
                        if wild, let ring = Self.colors[game.color]?.0 {
                            RoundedRectangle(cornerRadius: 0.3 * 64 + 12).strokeBorder(ring, lineWidth: 12).padding(-12)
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

    // The players beside the piles: icon and name, 🛡 while protected, and the cards they hold (their place once
    // finished in a pyramid).
    private func side(_ finalCard: FinalCardTexts, _ players: [FinalCardState.Player]) -> some View {
        VStack(alignment: .leading, spacing: 10) {
            ForEach(players, id: \.seat) { player in
                let turn = game.phase == "Playing" && game.turn == player.seat
                HStack(spacing: 10) {
                    SeatLabel(seat: state.seat(player.seat), fallback: finalCard.name(player.seat), texts: texts, server: server, size: 34)
                    if player.protected {
                        Text("🛡")
                    }
                    Text(player.finished.map { "🏁 \($0)" } ?? "🂠 \(player.cardCount)").bold()
                }
                .font(.system(size: 26, weight: .semibold))
                .lineLimit(1)
                .padding(.horizontal, 14)
                .padding(.vertical, 4)
                .background(turn ? Theme.gold.opacity(0.35) : Color.black.opacity(0.25), in: Capsule())
                .overlay(Capsule().strokeBorder(turn ? Theme.gold : .clear, lineWidth: 3))
                .foregroundStyle(Color.feltInk)
            }
        }
    }

    private func row(_ finalCard: FinalCardTexts, _ player: FinalCardState.Player) -> some View {
        PlayerRow(turn: game.phase == "Playing" && game.turn == player.seat, faded: player.finished != nil) {
            SeatLabel(seat: state.seat(player.seat), fallback: finalCard.name(player.seat), texts: texts, server: server, size: 36)
            if player.protected {
                Tag(text: "🛡", kind: .protected)
            }
            if let finished = player.finished {
                Tag(text: "🏁 \(finished)", kind: .finished)
            } else if game.end == "Pyramid" {
                Tag(text: "▲ \(player.handSize)")
            }
        } end: {
            Text("🂠 \(player.cardCount)").foregroundStyle(Theme.muted)
            if game.end == "Score" {
                Text(texts.t("{n} points", ["n": player.score])).bold()
            }
        }
    }
}
