import SwiftUI

/// Canasta as observers see it on the page on a TV (canasta.js): under the top line, three columns the whole height,
/// each on the felt. The first, a fifth of the width, has the round and the target, then the stock above the discard
/// pile, each with its count (Frozen under a frozen discard pile), their cards as large as fill the column. Each team
/// has one of the other two: a line per player (with their cards, the player to play outlined), the first one ending
/// with the team's name when it has two players and the last one with the team's score, between rounds the team's
/// result (its tags and points), then its red 3's and its melds with their number of cards (complete canastas
/// highlighted, as one card on a pile; the others as overlapping cards), its cards as large as let both teams' melds
/// fit their columns, but no larger than the piles'.
struct CanastaView: View {
    let game: CanastaState
    let state: SessionState
    let texts: Texts
    let server: URL
    @State private var headHeights: [Int: CGFloat] = [:]

    var body: some View {
        let labels = CanastaTexts(game: game, state: state, texts: texts)
        ZStack {
            Theme.background.ignoresSafeArea()
            VStack(spacing: 20) {
                ScreenTop(state: state, texts: texts, server: server, status: Text(StatusText.clean(labels.status)))
                GeometryReader { geometry in
                    let widths = CanastaTexts.columnWidths(geometry.size.width)
                    let head = headHeights.values.max() ?? 0
                    let room = CGSize(width: widths.team - 2 * CanastaTexts.feltPadding,
                                      height: max(geometry.size.height - 2 * CanastaTexts.feltPadding - head - CanastaTexts.headSpacing, 0))
                    let pileSize = CanastaTexts.pileCardSize(in: CGSize(width: widths.piles - 2 * CanastaTexts.feltPadding,
                                                                        height: geometry.size.height - 2 * CanastaTexts.feltPadding),
                                                            frozen: game.discardFrozen)
                    let size = CanastaTexts.meldCardSize(game.teams.map(labels.items), in: room, largest: pileSize)
                    HStack(alignment: .top, spacing: CanastaTexts.columnSpacing) {
                        piles(labels, size: pileSize)
                            .frame(width: widths.piles, height: geometry.size.height)
                        ForEach(game.teams, id: \.team) { team in
                            teamView(team, labels, size: size)
                                .frame(width: widths.team, height: geometry.size.height, alignment: .top)
                        }
                    }
                }
                .padding(.horizontal, 30)
            }
            .foregroundStyle(Theme.ink)
            .ignoresSafeArea()
        }
    }

    // The round and the target, then the stock above the discard pile, each with its count, their cards as large as
    // fill the column; while a player takes the discard pile it is faded.
    private func piles(_ labels: CanastaTexts, size: CGFloat) -> some View {
        VStack(spacing: 0) {
            VStack(spacing: 4) {
                Text(texts.t("Round {n}", ["n": game.roundNumber]))
                Text(texts.t("To {n} points", ["n": game.target]))
            }
            .font(.system(size: 31, weight: .bold))
            .multilineTextAlignment(.center)
            .minimumScaleFactor(0.6)
            .frame(height: CanastaTexts.pilesHeadHeight)
            Spacer(minLength: CanastaTexts.pileSpacing)
            VStack(spacing: CanastaTexts.pileLabelSpacing) {
                CardView(text: nil, size: size)
                pileLabel(Text(texts.cards("{n} cards", game.deck, ["n": game.deck])))
            }
            VStack(spacing: CanastaTexts.pileLabelSpacing) {
                CardView(text: game.discard.map(RummyState.face), size: size)
                    .opacity(game.takingDiscardSeat != nil ? (game.discardCount > 0 ? 0.45 : 0.3) : game.discard == nil ? 0.3 : 1)
                pileLabel(Text(texts.cards("{n} cards", game.discardCount, ["n": game.discardCount])))
                if game.discardFrozen {
                    pileLabel(Text(texts.t("Frozen")).bold().foregroundStyle(Theme.gold))
                }
            }
            .padding(.top, CanastaTexts.pileSpacing)
            Spacer(minLength: CanastaTexts.pileSpacing)
        }
        .foregroundStyle(Color.feltInk)
        .frame(maxWidth: .infinity, maxHeight: .infinity)
        .felt(horizontal: CanastaTexts.feltPadding, vertical: CanastaTexts.feltPadding)
    }

    private func pileLabel(_ text: Text) -> some View {
        text.font(.system(size: 27, weight: .semibold))
            .lineLimit(1)
            .minimumScaleFactor(0.6)
            .frame(height: CanastaTexts.pileLabelHeight)
    }

    private func teamView(_ team: CanastaState.Team, _ labels: CanastaTexts, size: CGFloat) -> some View {
        let items = labels.items(team)
        return VStack(spacing: CanastaTexts.headSpacing) {
            VStack(spacing: CanastaTexts.headSpacing) {
                ForEach(labels.headLines(team), id: \.seat) { line in
                    HStack(spacing: 14) {
                        player(line.seat, labels)
                        Spacer(minLength: 0)
                        switch line.end {
                        case .team(let name): Tag(text: name).fixedSize()
                        case .score(let score): Text(score).font(.system(size: 30, weight: .bold)).fixedSize()
                        }
                    }
                    .environment(\.layoutDirection, texts.isRightToLeft ? .rightToLeft : .leftToRight)
                }
                if labels.shownResult != nil {
                    result(team, labels)
                }
            }
            .onGeometryChange(for: CGFloat.self) { $0.size.height } action: { headHeights[team.team] = $0 }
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
        .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .top)
        .clipped()
        .felt(horizontal: CanastaTexts.feltPadding, vertical: CanastaTexts.feltPadding)
    }

    // A player of the team, with their cards, outlined while it is their turn.
    private func player(_ seat: Int, _ labels: CanastaTexts) -> some View {
        HStack(spacing: 11) {
            SeatLabel(seat: state.seat(seat), fallback: labels.name(seat), texts: texts, server: server, size: 34)
            Text("🂠 \(labels.cardCount(seat))").foregroundStyle(Theme.muted)
        }
        .font(.system(size: 30, weight: .semibold))
        .lineLimit(1)
        .padding(.horizontal, 16)
        .padding(.vertical, 6)
        .background(Color.white.opacity(0.92), in: RoundedRectangle(cornerRadius: 20))
        .overlay(RoundedRectangle(cornerRadius: 20)
            .strokeBorder(game.phase == "Playing" && game.turn == seat ? Theme.gold : .clear, lineWidth: 6))
        .foregroundStyle(Theme.ink)
    }

    // The team's line in the round's result (as `trickResult` in tricks.js, without its players, shown above it): its
    // tags, wrapping as needed, and its points at the end.
    private func result(_ team: CanastaState.Team, _ labels: CanastaTexts) -> some View {
        HStack(spacing: 12) {
            FlowLayout(spacing: 8) {
                ForEach(labels.resultTags(team), id: \.self) { tag in
                    Tag(text: tag, kind: .finished)
                }
            }
            Spacer(minLength: 12)
            Text(labels.resultPoints(team)).bold().fixedSize()
        }
        .font(.system(size: 26, weight: .semibold))
        .lineLimit(1)
        .padding(.horizontal, 16)
        .padding(.vertical, 10)
        .background(Color.white.opacity(0.92), in: RoundedRectangle(cornerRadius: 12))
        .foregroundStyle(Theme.ink)
    }

    // A meld, read from left to right in every language (its label, its cards, then its number of cards), as
    // `.canasta-meld` on the page.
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
        .environment(\.layoutDirection, .leftToRight)
    }
}
