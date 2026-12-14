import SwiftUI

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
                        CardView(text: nil, size: 30)
                        Text(texts.t("{n} cards", ["n": game.deck]))
                    }
                    VStack(spacing: 12) {
                        CardView(text: game.discard.map(RummyState.face), size: 30)
                            .opacity(game.takingDiscardSeat != nil ? (game.discardCount > 0 ? 0.45 : 0.3) : game.discard == nil ? 0.3 : 1)
                        Text(texts.t("{n} cards", ["n": game.discardCount]))
                        if game.discardFrozen {
                            Text(texts.t("Frozen")).bold().foregroundStyle(Theme.gold)
                        }
                    }
                    ForEach(game.teams, id: \.team) { team in
                        teamView(team, labels)
                            .frame(maxWidth: .infinity, alignment: .topLeading)
                    }
                }
                FlowLayout(spacing: 16) {
                    ForEach(game.playersState, id: \.seat) { player in
                        HStack(spacing: 12) {
                            SeatLabel(seat: state.seat(player.seat), fallback: labels.name(player.seat), texts: texts, server: server)
                            Text("🂠 \(player.cardCount)")
                        }
                        .font(.system(size: 28, weight: .semibold))
                        .padding(12)
                        .background(Theme.surface, in: RoundedRectangle(cornerRadius: 14))
                        .overlay(RoundedRectangle(cornerRadius: 14)
                            .stroke(game.phase == "Playing" && game.turn == player.seat ? Theme.gold : Theme.line, lineWidth: 3))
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
        }
    }

    private func teamView(_ team: CanastaState.Team, _ labels: CanastaTexts) -> some View {
        VStack(alignment: .leading, spacing: 12) {
            Text(texts.t("Team {n}", ["n": team.team + 1])).font(.system(size: 30, weight: .bold))
            Text(texts.t("{points} points", ["points": team.score]) + " · " + team.seats.map(labels.name).joined(separator: ", "))
                .font(.system(size: 24))
            if !team.redThrees.isEmpty {
                VStack(alignment: .leading, spacing: 6) {
                    Text(texts.t(game.variant == "ModernAmerican" ? "Threes" : "Red threes")).bold()
                    RummyCardRow(cards: team.redThrees, size: 18, marked: [])
                }
                .font(.system(size: 20))
                .padding(10)
                .background(Theme.surface, in: RoundedRectangle(cornerRadius: 12))
            }
            if team.melds.isEmpty {
                Text(texts.t("No melds yet.")).font(.system(size: 24))
            } else {
                FlowLayout(spacing: 12) {
                    ForEach(Array(team.melds.enumerated()), id: \.offset) { _, meld in
                        VStack(alignment: .leading, spacing: 6) {
                            Text(labels.rank(meld.rank)).bold()
                            if meld.isCanasta {
                                Text(texts.t(meld.isNatural ? "Natural canasta" : "Mixed canasta"))
                            }
                            RummyCardRow(cards: meld.cards, size: 18, marked: [])
                        }
                        .font(.system(size: 20))
                        .padding(10)
                        .background(Theme.surface, in: RoundedRectangle(cornerRadius: 12))
                    }
                }
            }
        }
        .padding(18)
        .background(Theme.surfaceSoft, in: RoundedRectangle(cornerRadius: 18))
    }
}
