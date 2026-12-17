import SwiftUI

/// Hearts as observers see it on the page (hearts.js): on the felt, the four players around the trick (Passed while
/// passing), who won the last trick, and after a hand each player's points with who shot the moon and the winners; then
/// the players' table with the hearts and the Q♠ each took in this hand, and their scores.
struct HeartsView: View {
    let game: HeartsState
    let state: SessionState
    let texts: Texts
    let server: URL

    var body: some View {
        let hearts = HeartsTexts(game: game, state: state, texts: texts)
        GameScreen(state: state, texts: texts, server: server, status: Text(StatusText.clean(hearts.status)), contentFillsAvailableHeight: true) {
            HStack(alignment: .top, spacing: GameScreen<EmptyView, EmptyView, EmptyView>.columnSpacing) {
                PlayersTable(head: hearts.head, count: game.players.count) {
                    ForEach(game.players, id: \.seat) { player in
                        PlayerRow(turn: game.acting == player.seat) {
                            SeatLabel(seat: state.seat(player.seat), fallback: hearts.name(player.seat), texts: texts, server: server, size: 36)
                            if game.phase == "Passing" && player.hasPassed {
                                Tag(text: texts.t("Passed"), kind: .given)
                            }
                        } end: {
                            Text("♥ \(player.heartsTaken)").foregroundStyle(Theme.muted)
                            if player.tookQueen {
                                Tag(text: "Q♠", kind: .queen)
                            }
                            Text(texts.t("{n} points", ["n": player.score])).bold()
                        }
                    }
                }
                .frame(width: GameScreen<EmptyView, EmptyView, EmptyView>.sideWidth)
                VStack(spacing: 16) {
                    TrickTableView(trick: game.shownTrick, turn: game.acting, state: state, texts: texts,
                                   server: server, name: hearts.name) { seat in
                        if game.phase == "Passing" && game.player(seat)?.hasPassed == true {
                            Tag(text: texts.t("Passed"), kind: .given)
                        }
                    }
                    if !hearts.message.isEmpty {
                        Text(hearts.message).font(.system(size: 30, weight: .semibold)).foregroundStyle(Color.feltInk)
                    }
                    if game.showsResult, let result = game.lastResult {
                        ForEach(result.players, id: \.seat) { player in
                            TrickResultRow(points: hearts.points(player)) {
                                SeatLabel(seat: state.seat(player.seat), fallback: hearts.name(player.seat), texts: texts, server: server, size: 34)
                            } tags: {
                                if result.moonSeat == player.seat {
                                    Tag(text: "🌙 \(texts.t("Shot the moon!"))", kind: .finished)
                                }
                                if game.winners.contains(player.seat) {
                                    Tag(text: "🏆 \(texts.t("Winner"))", kind: .finished)
                                }
                            }
                        }
                    }
                }
                .felt()
                .frame(maxWidth: .infinity, maxHeight: .infinity)
            }
        }
    }
}

/// Spades as observers see it on the page (spades.js): on the felt, the four players around the trick (partners across)
/// with the dealer, their bids and the tricks they took, who won the last trick, and after a hand each team's result;
/// then the teams' table with their bids, tricks, bags and scores.
struct SpadesView: View {
    let game: SpadesState
    let state: SessionState
    let texts: Texts
    let server: URL

    var body: some View {
        let spades = SpadesTexts(game: game, state: state, texts: texts)
        GameScreen(state: state, texts: texts, server: server, status: Text(StatusText.clean(spades.status)), contentFillsAvailableHeight: true) {
            HStack(alignment: .top, spacing: GameScreen<EmptyView, EmptyView, EmptyView>.columnSpacing) {
                PlayersTable(head: spades.head, count: game.teams.count) {
                    ForEach(game.teams, id: \.team) { team in
                        VStack(alignment: .leading, spacing: 8) {
                            ForEach(spades.tvSeats(team), id: \.self) { seat in
                                HStack(spacing: 14) {
                                    Text(spades.compass(seat)).font(.system(size: 30, weight: .heavy))
                                    SeatLabel(seat: state.seat(seat), fallback: spades.name(seat), texts: texts, server: server, size: 34)
                                }
                            }
                            HStack(spacing: 14) {
                                Tag(text: texts.t("Bid: {bid}", ["bid": spades.teamBid(team)]), kind: .call)
                                Spacer(minLength: 0)
                                Text(texts.t("Points: {n}", ["n": team.score])).bold()
                            }
                            HStack(spacing: 14) {
                                if game.phase != "Bidding" {
                                    Text(texts.t("Tricks: {n}", ["n": spades.teamTricks(team)])).foregroundStyle(Theme.muted)
                                }
                                Spacer(minLength: 0)
                                Text(texts.t("Bags: {n}", ["n": team.bags])).foregroundStyle(Theme.muted)
                            }
                        }
                        .font(.system(size: 29))
                        .lineLimit(1)
                        .padding(.horizontal, 14)
                        .padding(.vertical, 8)
                        .background(Color.white.opacity(0.92), in: RoundedRectangle(cornerRadius: 20))
                        .overlay(RoundedRectangle(cornerRadius: 20)
                            .strokeBorder(team.seats.contains(where: game.actingSeats.contains) ? Theme.gold : .clear, lineWidth: 6))
                        .foregroundStyle(Theme.ink)
                        .environment(\.layoutDirection, texts.isRightToLeft ? .rightToLeft : .leftToRight)
                    }
                }
                .frame(width: GameScreen<EmptyView, EmptyView, EmptyView>.sideWidth)
                VStack(spacing: 16) {
                    TrickTableView(trick: game.shownTrick, turn: game.acting, state: state, texts: texts, server: server, name: spades.name) { seat in
                        ForEach(Array(spades.facts(seat).enumerated()), id: \.offset) { _, fact in
                            Tag(text: fact.text, kind: fact.isBid ? .call : .plain)
                        }
                    }
                    if !spades.message.isEmpty {
                        Text(spades.message).font(.system(size: 30, weight: .semibold)).foregroundStyle(Color.feltInk)
                    }
                    if game.phase == "HandOver" || game.phase == "GameOver", let result = game.lastResult {
                        ForEach(result.teams, id: \.team) { team in
                            TrickResultRow(points: spades.resultPoints(team)) {
                                Text(spades.teamNames(team.team))
                            } tags: {
                                ForEach(Array(spades.resultTags(team).enumerated()), id: \.offset) { _, tag in
                                    Tag(text: tag.text, kind: tag.good ? .finished : .poor)
                                }
                            }
                        }
                    }
                }
                .felt()
                .frame(maxWidth: .infinity, maxHeight: .infinity)
            }
        }
    }
}

/// The table of the trick-taking games as observers see it (`trickTable` in tricks.js): on the felt, the first seat at
/// the bottom, then clockwise on the left, at the top and on the right, each with their name, `facts` and the card they
/// played to the trick shown (the winner's outlined in gold); the cards are spaced across the table in the order left,
/// top, bottom, right. The player whose turn it is is outlined, and a card just played slides in from its player's side.
struct TrickTableView<Facts: View>: View {
    /// The cards' size at most (the page's 40 pixels), and at least.
    static var largestCardSize: CGFloat { 80 }
    static var smallestCardSize: CGFloat { 32 }

    /// The cards' size on a table of `size`: as large as its height allows, and at most half as wide as a quarter of its
    /// width (`fitTrickTable` in tricks.js).
    static func cardSize(in size: CGSize) -> CGFloat {
        max(smallestCardSize, min(largestCardSize, size.height / 3.9, size.width / 8 / 2.6))
    }

    let trick: TrickState
    let turn: Int?
    let state: SessionState
    let texts: Texts
    let server: URL
    let name: (Int) -> String
    @ViewBuilder let facts: (Int) -> Facts

    var body: some View {
        GeometryReader { geometry in
            let size = Self.cardSize(in: geometry.size)
            HStack(spacing: 0) {
                place(1, alignment: .center, size: size)
                place(2, alignment: .top, size: size)
                place(0, alignment: .bottom, size: size)
                place(3, alignment: .center, size: size)
            }
            .frame(height: geometry.size.height)
        }
        .frame(minHeight: 3.9 * Self.smallestCardSize)
        .environment(\.layoutDirection, .leftToRight)
        .animation(.spring(duration: 0.45, bounce: 0.2), value: trick)
    }

    // The seat at a place around the table, and where its card slides in from.
    private func place(_ seat: Int, alignment: VerticalAlignment, size: CGFloat) -> some View {
        let played = trick.cards.first { $0.seat == seat }
        let from: CGSize = switch seat {
        case 1: CGSize(width: -80, height: 0)
        case 2: CGSize(width: 0, height: -80)
        case 0: CGSize(width: 0, height: 100)
        default: CGSize(width: 80, height: 0)
        }
        let card = ZStack {
            RoundedRectangle(cornerRadius: 0.3 * size)
                .strokeBorder(Color.white.opacity(0.35), lineWidth: 2)
                .background(Color.white.opacity(0.12), in: RoundedRectangle(cornerRadius: 0.3 * size))
                .frame(width: 2.6 * size, height: 3.9 * size)
            if let played {
                CardView(text: played.card, size: size)
                    .overlay(RoundedRectangle(cornerRadius: 0.3 * size + 3)
                        .strokeBorder(trick.winnerSeat == seat ? Theme.gold : .clear, lineWidth: 3).padding(-3))
                    .transition(.offset(from).combined(with: .scale(scale: 0.8)).combined(with: .opacity))
            }
        }
        return VStack(spacing: 12) {
            switch alignment {
            case .top:
                card.overlay(alignment: .topLeading) {
                    player(seat).alignmentGuide(.leading) { $0[.leading] - (2.6 * size + 14) }
                }
                Spacer(minLength: 0)
            case .bottom:
                Spacer(minLength: 0)
                card.overlay(alignment: .bottomLeading) {
                    player(seat).alignmentGuide(.leading) { $0[.trailing] + 14 }
                }
            default:
                card.overlay(alignment: .top) {
                    player(seat).alignmentGuide(.top) { $0[.bottom] + 12 }
                }
            }
        }
        .frame(maxWidth: .infinity, maxHeight: .infinity)
    }

    private func player(_ seat: Int) -> some View {
        VStack(alignment: .leading, spacing: 6) {
            SeatLabel(seat: state.seat(seat), fallback: name(seat), texts: texts, server: server, size: 34)
            HStack(spacing: 8) { facts(seat) }
        }
        .font(.system(size: 26, weight: .semibold))
        .lineLimit(1)
        .padding(.horizontal, 14)
        .padding(.vertical, 8)
        .background(Color.white.opacity(0.92), in: RoundedRectangle(cornerRadius: 12))
        .overlay(RoundedRectangle(cornerRadius: 12).strokeBorder(turn == seat ? Theme.gold : .clear, lineWidth: 4))
        .foregroundStyle(Theme.ink)
        .fixedSize()
    }
}

/// After a hand: a line per player (or team) with `who`, its tags and its points (`trickResult` in tricks.js).
struct TrickResultRow<Who: View, Tags: View>: View {
    let points: String
    @ViewBuilder let who: Who
    @ViewBuilder let tags: Tags

    var body: some View {
        HStack(spacing: 12) {
            who
            tags
            Spacer(minLength: 12)
            Text(points).bold()
        }
        .font(.system(size: 26, weight: .semibold))
        .lineLimit(1)
        .padding(.horizontal, 16)
        .padding(.vertical, 10)
        .background(Color.white.opacity(0.92), in: RoundedRectangle(cornerRadius: 12))
        .foregroundStyle(Theme.ink)
    }
}
