import SwiftUI

/// Canasta as observers see it on the page (canasta.js): the stock and the discard pile, the last round's result, then
/// a box per team with its players (each with their cards, the player to play outlined), its score, its red 3's and its
/// melds with their number of cards (complete canastas highlighted, as one card on a pile; the others as overlapping
/// cards), its cards as large as fit, but no larger than the piles'.
struct CanastaView: View {
    let game: CanastaState
    let state: SessionState
    let texts: Texts
    let server: URL

    var body: some View {
        let labels = CanastaTexts(game: game, state: state, texts: texts)
        GameScreen(state: state, texts: texts, server: server, status: Text(labels.status)) {
            Text(texts.t("Round {n}", ["n": game.roundNumber]))
        } content: {
            VStack(alignment: .leading, spacing: 20) {
                Text(labels.info).font(.system(size: 30, weight: .bold))
                HStack(alignment: .top, spacing: 24) {
                    VStack(spacing: 12) {
                        CardView(text: nil, size: CanastaTexts.pileCardSize)
                        Text(texts.t("{n} cards", ["n": game.deck]))
                    }
                    VStack(spacing: 12) {
                        CardView(text: game.discard.map(RummyState.face), size: CanastaTexts.pileCardSize)
                            .opacity(game.takingDiscardSeat != nil ? (game.discardCount > 0 ? 0.45 : 0.3) : game.discard == nil ? 0.3 : 1)
                        Text(texts.t("{n} cards", ["n": game.discardCount]))
                        if game.discardFrozen {
                            Text(texts.t("Frozen")).bold().foregroundStyle(Theme.gold)
                        }
                    }
                    if let result = game.lastResult {
                        VStack(alignment: .leading, spacing: 8) {
                            Text(texts.t("Round {n} result", ["n": result.round])).bold()
                            ForEach(result.scores.indices, id: \.self) { team in
                                if result.points.indices.contains(team) {
                                    Text(texts.t("Team {n}: {score} points ({change})",
                                                 ["n": team + 1, "score": result.scores[team], "change": result.points[team]]))
                                }
                            }
                            if result.concealed {
                                Text(texts.t("Concealed out: 200 bonus points."))
                            }
                            if let special = result.specialHand {
                                Text(texts.t("Special hand: {hand}", ["hand": texts.t(CanastaTexts.specialHands[special] ?? special)]))
                            }
                        }
                        .font(.system(size: 26))
                    }
                }
                GeometryReader { geometry in
                    let room = CGSize(width: (geometry.size.width - CanastaTexts.teamSpacing) / 2, height: geometry.size.height)
                    let size = CanastaTexts.meldCardSize(game.teams.map(labels.items), in: room)
                    HStack(alignment: .top, spacing: CanastaTexts.teamSpacing) {
                        ForEach(game.teams, id: \.team) { team in
                            teamView(team, labels, size: size)
                                .frame(width: room.width, alignment: .topLeading)
                        }
                    }
                }
            }
        }
    }

    private func teamView(_ team: CanastaState.Team, _ labels: CanastaTexts, size: CGFloat) -> some View {
        let items = labels.items(team)
        return VStack(alignment: .leading, spacing: 12) {
            HStack(spacing: 14) {
                if game.players > 2 {
                    Text(texts.t("Team {n}", ["n": team.team + 1])).bold()
                }
                ForEach(team.seats, id: \.self) { seat in
                    HStack(spacing: 8) {
                        SeatLabel(seat: state.seat(seat), fallback: labels.name(seat), texts: texts, server: server)
                        Text("🂠 \(labels.cardCount(seat))")
                    }
                    .padding(.horizontal, 10)
                    .padding(.vertical, 4)
                    .background(Theme.surface, in: RoundedRectangle(cornerRadius: 12))
                    .overlay(RoundedRectangle(cornerRadius: 12)
                        .stroke(game.phase == "Playing" && game.turn == seat ? Theme.gold : Theme.line, lineWidth: 3))
                }
                Text(texts.t("{points} points", ["points": team.score])).bold()
            }
            .font(.system(size: 26, weight: .semibold))
            .frame(height: CanastaTexts.teamHeadHeight)
            if items.isEmpty {
                Text(texts.t("No melds yet.")).font(.system(size: 24))
            } else {
                FlowLayout(spacing: CanastaTexts.meldSpacing) {
                    ForEach(Array(items.enumerated()), id: \.offset) { _, item in
                        meldView(item, size: size)
                    }
                }
            }
        }
        .padding(CanastaTexts.teamPadding)
        .frame(maxWidth: .infinity, alignment: .topLeading)
        .background(Theme.surfaceSoft, in: RoundedRectangle(cornerRadius: 18))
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
        .font(.system(size: CanastaTexts.meldFontSize))
        .padding(CanastaTexts.meldPadding)
        .background(Theme.surface, in: RoundedRectangle(cornerRadius: 12))
        .overlay(RoundedRectangle(cornerRadius: 12).stroke(item.stacked ? Theme.gold : .clear, lineWidth: 4))
    }
}
