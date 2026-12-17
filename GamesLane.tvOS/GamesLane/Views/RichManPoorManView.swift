import SwiftUI

/// Rich Man, Poor Man as observers see it on the page (rich-man-poor-man.js): on the felt, the throw to beat (or the
/// last round's, faded, with who won it), the exchange's note, or after a game the next game's places; then the players'
/// table: each player's place, name, Rich man and Poor man, their last call in the middle, and their cards left or
/// finishing place. A player who has just emptied their hand glows for a moment.
struct RichManPoorManView: View {
    let game: RichManPoorManState
    let state: SessionState
    let texts: Texts
    let server: URL
    @State private var glowing: Set<Int> = []

    var body: some View {
        let rich = RichManPoorManTexts(game: game, state: state, texts: texts)
        GameScreen(state: state, texts: texts, server: server, status: Text(StatusText.clean(rich.status))) {
            HStack(alignment: .top, spacing: GameScreen<EmptyView, EmptyView>.columnSpacing) {
                PlayersTable(head: texts.t("Game {n}", ["n": game.gameNumber]), count: game.players.count, columns: 1) {
                    ForEach(game.players, id: \.seat) { player in
                        row(rich, player)
                    }
                }
                .frame(width: GameScreen<EmptyView, EmptyView>.sideWidth)
                pile(rich)
            }
            .animation(.easeInOut(duration: 0.3), value: game)
        }
        .onChange(of: game) { old, new in
            let now = new.emptied.filter { !old.emptied.contains($0) }
            guard old.gameNumber == new.gameNumber, !now.isEmpty else {
                return
            }
            withAnimation(.easeIn(duration: 0.2)) { glowing.formUnion(now) }
            Task {
                try? await Task.sleep(for: .seconds(2.5))
                withAnimation(.easeOut(duration: 0.8)) { glowing.subtract(now) }
            }
        }
    }

    private func pile(_ rich: RichManPoorManTexts) -> some View {
        VStack(spacing: 16) {
            HStack(spacing: 24) {
                if !rich.pileText.isEmpty {
                    Text(rich.pileText).font(.system(size: 32, weight: .semibold)).foregroundStyle(Color.feltInk)
                }
                if let pile = rich.pileCards {
                    CardRow(cards: pile.cards, size: 60).opacity(pile.faded ? 0.45 : 1)
                        .transition(.move(edge: .top).combined(with: .opacity))
                        .id(pile.cards)
                }
            }
            if game.phase == "GameOver", !rich.ranked.isEmpty {
                VStack(alignment: .leading, spacing: 8) {
                    ForEach(Array(rich.ranked.enumerated()), id: \.element) { index, seat in
                        HStack(spacing: 12) {
                            Text("\(index + 1).").bold()
                            SeatLabel(seat: state.seat(seat), fallback: rich.name(seat), texts: texts, server: server, size: 36)
                        }
                    }
                }
                .font(.system(size: 28, weight: .semibold))
                .padding(.horizontal, 28)
                .padding(.vertical, 12)
                .background(Color.white.opacity(0.92), in: RoundedRectangle(cornerRadius: 14))
                .foregroundStyle(Theme.ink)
            }
            if let note = rich.fewPlayersNote {
                Text(note).font(.system(size: 28)).foregroundStyle(Color.feltInk)
            }
        }
        .frame(maxWidth: .infinity, minHeight: 280)
        .felt()
    }

    private func row(_ rich: RichManPoorManTexts, _ player: RichManPoorManState.Player) -> some View {
        let glow = glowing.contains(player.seat)
        return PlayerRow(turn: (game.phase == "Playing" && game.turn == player.seat) || glow, faded: !player.isActive,
                         background: glow ? Color(hex: 0xFFE2A1) : Color.white.opacity(0.92), stacked: true) {
            Text("#\(player.place)").font(.system(size: 28, weight: .heavy)).frame(minWidth: 56, alignment: .leading)
            SeatLabel(seat: state.seat(player.seat), fallback: rich.name(player.seat), texts: texts, server: server, size: 36)
            if player.place == 1 {
                Tag(text: texts.t("Rich man"), kind: .rich)
            }
            if player.place == game.players.count {
                Tag(text: texts.t("Poor man"), kind: .poor)
            }
        } middle: {
            if let call = rich.call(player) {
                Tag(text: call.text, kind: call.passed ? .pass : .call).environment(\.layoutDirection, .leftToRight)
            }
        } end: {
            if let finished = player.finished {
                Tag(text: "🏁 \(finished)", kind: .finished)
            } else {
                Text("🂠 \(player.cardCount)").foregroundStyle(Theme.muted)
            }
            if let exchange = rich.exchange(player) {
                Tag(text: exchange, kind: player.hasGiven ? .given : .giving)
            }
        }
    }
}

/// Cards side by side from left to right in every language (`.card-row` in styles.css).
struct CardRow: View {
    let cards: [String?]
    var size: CGFloat = 40
    var spacing: CGFloat = 8

    var body: some View {
        HStack(spacing: spacing) {
            ForEach(Array(cards.enumerated()), id: \.offset) { _, card in
                CardView(text: card, size: size)
            }
        }
        .environment(\.layoutDirection, .leftToRight)
    }
}
