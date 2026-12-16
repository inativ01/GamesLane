import SwiftUI

/// Canasta as observers see it on the page (canasta.js): on the felt, the stock and the discard pile with their counts
/// (Frozen under a frozen discard pile), and between rounds the round's result (a line per team with its players, tags
/// and points); then the players' table: its head (the round and the target) and a box per team with its players (each
/// with their cards, the player to play outlined), its score, its red 3's and its melds with their number of cards
/// (complete canastas highlighted, as one card on a pile; the others as overlapping cards), its cards as large as let
/// the table fit the screen, but no larger than the piles'.
struct CanastaView: View {
    let game: CanastaState
    let state: SessionState
    let texts: Texts
    let server: URL
    @State private var fixedHeight: CGFloat = 0

    var body: some View {
        let labels = CanastaTexts(game: game, state: state, texts: texts)
        ZStack {
            Theme.background.ignoresSafeArea()
            VStack(spacing: 20) {
                ScreenTop(state: state, texts: texts, server: server, status: Text(StatusText.clean(labels.status)))
                GeometryReader { geometry in
                    let teamWidth = (geometry.size.width - 2 * 19 - CanastaTexts.teamSpacing) / 2
                    let items = game.teams.map(labels.items)
                    let size = CanastaTexts.meldCardSize(items, in: CGSize(width: teamWidth, height: max(geometry.size.height - fixedHeight, 0)))
                    let teamsHeight = items.compactMap { CanastaTexts.teamHeight($0, size: size, width: teamWidth) }.max() ?? 0
                    VStack(spacing: 13) {
                        top(labels)
                        VStack(alignment: .leading, spacing: 16) {
                            Text("\(texts.t("Round {n}", ["n": game.roundNumber])) · \(texts.t("To {n} points", ["n": game.target]))")
                                .font(.system(size: 29, weight: .bold))
                            HStack(alignment: .top, spacing: CanastaTexts.teamSpacing) {
                                ForEach(game.teams, id: \.team) { team in
                                    teamView(team, labels, size: size)
                                        .frame(width: teamWidth, height: teamsHeight, alignment: .top)
                                }
                            }
                        }
                        .felt(horizontal: 19, vertical: 16)
                    }
                    .onGeometryChange(for: CGFloat.self) { $0.size.height } action: { fixedHeight = $0 - teamsHeight }
                }
                .padding(.horizontal, 30)
            }
            .foregroundStyle(Theme.ink)
            .ignoresSafeArea()
        }
    }

    // The stock and the discard pile, each with its count; while a player takes the discard pile it is faded.
    private func top(_ labels: CanastaTexts) -> some View {
        VStack(spacing: 13) {
            HStack(alignment: .top, spacing: 38) {
                pile(CardView(text: nil, size: CanastaTexts.pileCardSize), label: texts.cards("{n} cards", game.deck, ["n": game.deck]))
                VStack(spacing: 8) {
                    CardView(text: game.discard.map(RummyState.face), size: CanastaTexts.pileCardSize)
                        .opacity(game.takingDiscardSeat != nil ? (game.discardCount > 0 ? 0.45 : 0.3) : game.discard == nil ? 0.3 : 1)
                    Text(texts.cards("{n} cards", game.discardCount, ["n": game.discardCount])).font(.system(size: 27, weight: .semibold))
                    if game.discardFrozen {
                        Text(texts.t("Frozen")).font(.system(size: 27, weight: .bold)).foregroundStyle(Theme.gold)
                    }
                }
                .foregroundStyle(Color.feltInk)
            }
            .environment(\.layoutDirection, .leftToRight)
            if labels.shownResult != nil {
                VStack(spacing: 10) {
                    ForEach(game.teams, id: \.team) { team in
                        TrickResultRow(points: labels.resultPoints(team)) {
                            ForEach(team.seats, id: \.self) { seat in
                                SeatLabel(seat: state.seat(seat), fallback: labels.name(seat), texts: texts, server: server)
                            }
                        } tags: {
                            ForEach(labels.resultTags(team), id: \.self) { tag in
                                Tag(text: tag, kind: .finished)
                            }
                        }
                    }
                }
            }
        }
        .frame(maxWidth: .infinity)
        .felt(horizontal: 19, vertical: 13)
    }

    private func pile(_ card: some View, label: String) -> some View {
        VStack(spacing: 8) {
            card
            Text(label).font(.system(size: 27, weight: .semibold))
        }
        .foregroundStyle(Color.feltInk)
    }

    private func teamView(_ team: CanastaState.Team, _ labels: CanastaTexts, size: CGFloat) -> some View {
        let items = labels.items(team)
        return VStack(spacing: CanastaTexts.teamHeadSpacing) {
            HStack(spacing: 14) {
                if game.players > 2 {
                    Tag(text: texts.t("Team {n}", ["n": team.team + 1]))
                }
                ForEach(team.seats, id: \.self) { seat in
                    HStack(spacing: 11) {
                        SeatLabel(seat: state.seat(seat), fallback: labels.name(seat), texts: texts, server: server, size: 34)
                        Text("🂠 \(labels.cardCount(seat))").foregroundStyle(Theme.muted)
                    }
                    .font(.system(size: 30, weight: .semibold))
                    .fixedSize()
                    .padding(.horizontal, 16)
                    .padding(.vertical, 6)
                    .background(Color.white.opacity(0.92), in: RoundedRectangle(cornerRadius: 20))
                    .overlay(RoundedRectangle(cornerRadius: 20)
                        .strokeBorder(game.phase == "Playing" && game.turn == seat ? Theme.gold : .clear, lineWidth: 6))
                    .foregroundStyle(Theme.ink)
                }
                Text(texts.t("{points} points", ["points": team.score])).font(.system(size: 30, weight: .bold)).fixedSize()
            }
            .lineLimit(1)
            .frame(height: CanastaTexts.teamHeadHeight)
            if items.isEmpty {
                Text(texts.t("No melds yet")).font(.system(size: 32))
            } else {
                FlowLayout(spacing: CanastaTexts.meldSpacing, centered: true) {
                    ForEach(Array(items.enumerated()), id: \.offset) { _, item in
                        meldView(item, size: size)
                    }
                }
            }
        }
        .padding(CanastaTexts.teamPadding)
        .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .top)
        .background(Color.white.opacity(0.08), in: RoundedRectangle(cornerRadius: 24))
    }

    private func meldView(_ item: CanastaTexts.MeldItem, size: CGFloat) -> some View {
        HStack(spacing: CanastaTexts.meldTextSpacing) {
            if let label = item.label {
                Text(label).bold()
            }
            if item.stacked, let top = item.cards.first {
                CardView(text: RummyState.face(top), size: size)
                    .background(alignment: .topLeading) {
                        ZStack(alignment: .topLeading) {
                            RoundedRectangle(cornerRadius: 0.3 * size).fill(Color(hex: 0xB9B2A6))
                                .offset(x: 0.24 * size, y: 0.24 * size)
                            RoundedRectangle(cornerRadius: 0.3 * size).fill(Color(hex: 0xD8D2C8))
                                .offset(x: 0.12 * size, y: 0.12 * size)
                        }
                    }
                    .padding(.trailing, 0.24 * size)
                    .padding(.bottom, 0.24 * size)
            } else {
                RummyCardRow(cards: item.cards, size: size, marked: [])
            }
            if let note = item.note {
                Text(note)
            }
        }
        .font(.system(size: CanastaTexts.meldFontSize, weight: .bold))
        .foregroundStyle(.white)
        .padding(CanastaTexts.meldPadding)
        .background(item.stacked ? Theme.gold.opacity(0.16) : .clear, in: RoundedRectangle(cornerRadius: 16))
        .overlay(RoundedRectangle(cornerRadius: 16).strokeBorder(item.stacked ? Theme.gold : .white.opacity(0.35), lineWidth: item.stacked ? 4 : 2))
    }
}
