import SwiftUI

/// FiveDice as observers see it on the page on a TV (fiveDice.js): the five dice (kept ones lifted and outlined in gold) with
/// the players' totals after them, the last turn, the scorecard of every player (the upper section beside the lower one;
/// the player to play highlighted, their open boxes showing what the dice would score), then the players' table. Dice
/// just rolled tumble, and a box just scored flashes.
struct FiveDiceView: View {
    let game: FiveDiceState
    let state: SessionState
    let texts: Texts
    let server: URL
    @State private var rolled = Date.distantPast
    @State private var rolling = false
    @State private var scored: String?

    var body: some View {
        let fiveDice = FiveDiceTexts(game: game, state: state, texts: texts)
        GameScreen(state: state, texts: texts, server: server, status: Text(fiveDice.status)) {
            EmptyView()
        } content: {
            VStack(alignment: .leading, spacing: 20) {
                HStack(spacing: 28) {
                    FiveDiceDice(game: game, texts: texts, rolled: rolled)
                    FlowLayout(spacing: 14) {
                        ForEach(game.players, id: \.seat) { player in
                            ScoreChip(state: state, seat: player.seat, fallback: fiveDice.name(player.seat), texts: texts, server: server,
                                      score: player.total, acting: !game.isOver && player.seat == game.turn) {
                                EmptyView()
                            }
                        }
                    }
                }
                if !fiveDice.message.isEmpty {
                    Text(fiveDice.message).font(.system(size: 30, weight: .semibold))
                }
                HStack(alignment: .top, spacing: 16) {
                    FiveDiceCard(fiveDice: fiveDice, server: server, boxes: 0..<FiveDiceTexts.upper, scored: scored, preview: !rolling)
                    FiveDiceCard(fiveDice: fiveDice, server: server, boxes: FiveDiceTexts.upper..<FiveDiceTexts.boxes.count, scored: scored, preview: !rolling)
                }
                PlayersTable(head: fiveDice.round, count: game.players.count) {
                    ForEach(game.players, id: \.seat) { player in
                        PlayerRow(turn: !game.isOver && player.seat == game.turn, background: Color(hex: 0xFFE9BF)) {
                            SeatLabel(seat: state.seat(player.seat), fallback: fiveDice.name(player.seat), texts: texts, server: server, size: 36)
                        } middle: {
                            EmptyView()
                        } end: {
                            Text(texts.t("{n} points", ["n": player.total])).bold()
                        }
                    }
                }
            }
        }
        .onChange(of: game) { old, new in
            if new.rolls > old.rolls {
                rolled = Date()
                rolling = true
                Task {
                    try? await Task.sleep(for: .seconds(0.8))
                    rolling = Date().timeIntervalSince(rolled) < 0.8
                }
            }
            if let last = new.lastTurn, last != old.lastTurn || new.round != old.round {
                let key = "\(last.seat):\(last.category)"
                scored = key
                Task {
                    try? await Task.sleep(for: .seconds(0.9))
                    if scored == key {
                        withAnimation(.easeOut(duration: 0.4)) { scored = nil }
                    }
                }
            }
        }
    }
}

/// The five dice as observers see them (always white): kept ones lifted and outlined in gold with "Kept" under them,
/// blank ones before the first roll; the ones not kept tumble for 0.8 seconds after a roll.
struct FiveDiceDice: View {
    let game: FiveDiceState
    let texts: Texts
    let rolled: Date

    var body: some View {
        TimelineView(.animation(paused: Date().timeIntervalSince(rolled) > 0.9)) { timeline in
            let elapsed = timeline.date.timeIntervalSince(rolled)
            HStack(spacing: 22) {
                ForEach(Array(game.dice.enumerated()), id: \.offset) { i, value in
                    let held = i < game.held.count && game.held[i]
                    let tumbling = elapsed < 0.8 && !held && value > 0
                    let swing = sin(elapsed * .pi / 0.2 + Double(i))
                    VStack(spacing: 6) {
                        DieFace(value: tumbling ? 1 + (Int(elapsed / 0.09) * 7 + i * 3) % 6 : value, size: 110,
                                fill: value == 0 ? Theme.surfaceSoft : held ? Color(hex: 0xFFF8E6) : .white,
                                stroke: value == 0 ? Theme.line : held ? Theme.gold : Color(hex: 0x2B2420),
                                lineWidth: held ? 6 : 3, dashed: value == 0)
                            .rotationEffect(.degrees(tumbling ? 35 * swing : 0))
                            .offset(y: tumbling ? -3 - 7 * swing : held ? -12 : 0)
                        Text(texts.t("Kept"))
                            .font(.system(size: 22, weight: .bold))
                            .foregroundStyle(Theme.primaryDark)
                            .opacity(held ? 1 : 0)
                    }
                }
            }
        }
    }
}

/// Half of the scorecard (`renderCard` in fiveDice.js): a column per player (the player to play highlighted, 🏆 by the
/// winners), a row per box in `boxes`, then the upper section's total and bonus, or the FiveDice bonus and the total. The
/// player to play's open boxes show, faintly, what the dice would score there once they have stopped. With more than two
/// players, the columns show only the players' icons.
struct FiveDiceCard: View {
    let fiveDice: FiveDiceTexts
    let server: URL
    let boxes: Range<Int>
    let scored: String?
    let preview: Bool

    private static let firstColumn: CGFloat = 330
    private static let width: CGFloat = 922

    var body: some View {
        let game = fiveDice.game
        let column = (Self.width - Self.firstColumn) / CGFloat(max(game.players.count, 1))
        let upper = boxes.lowerBound == 0
        Grid(horizontalSpacing: 0, verticalSpacing: 0) {
            GridRow {
                Color.clear.frame(width: Self.firstColumn, height: 1)
                ForEach(game.players, id: \.seat) { player in
                    HStack(spacing: 4) {
                        SeatLabel(seat: fiveDice.state.seat(player.seat), fallback: fiveDice.name(player.seat), texts: fiveDice.texts, server: server,
                                  size: 34, iconOnly: game.players.count > 2)
                        if game.winners.contains(player.seat) {
                            Text("🏆")
                        }
                    }
                    .font(.system(size: 24, weight: .bold))
                    .frame(width: column)
                    .padding(.vertical, 8)
                    .background(turn(player) ? Theme.gold.opacity(0.16) : .clear)
                }
            }
            ForEach(boxes, id: \.self) { i in
                let box = FiveDiceTexts.boxes[i]
                GridRow {
                    head(fiveDice.texts.t(box.label), box.note.map { fiveDice.texts.t($0) })
                    ForEach(game.players, id: \.seat) { player in
                        cell(player, i, box)
                    }
                }
                Divider().gridCellUnsizedAxes(.horizontal)
            }
            sum(upper ? fiveDice.texts.t("Upper total") : fiveDice.texts.t("5 Dice bonus"), upper ? nil : fiveDice.texts.t("100 for each extra five of a kind")) {
                upper ? String($0.upperTotal) : FiveDiceTexts.plus($0.fiveDiceBonus)
            }
            sum(upper ? fiveDice.texts.t("Bonus") : fiveDice.texts.t("Total"), upper ? fiveDice.texts.t("35 for 63 or more") : nil, total: !upper) {
                upper ? FiveDiceTexts.plus($0.upperBonus) : String($0.total)
            }
        }
        .frame(width: Self.width)
        .background(Theme.surface, in: RoundedRectangle(cornerRadius: 14))
        .clipShape(RoundedRectangle(cornerRadius: 14))
        .font(.system(size: 26))
        .lineLimit(1)
    }

    private func turn(_ player: FiveDiceState.Player) -> Bool {
        !fiveDice.game.isOver && player.seat == fiveDice.game.turn
    }

    private func head(_ name: String, _ note: String?, sum: Bool = false) -> some View {
        HStack(spacing: 10) {
            Text(name).fontWeight(sum ? .bold : .semibold)
            if let note {
                Text(note).font(.system(size: 20)).foregroundStyle(Theme.muted)
            }
        }
        .padding(.horizontal, 14)
        .frame(width: Self.firstColumn, height: 46, alignment: .leading)
        .background(sum ? Theme.surfaceSoft : .clear)
    }

    private func cell(_ player: FiveDiceState.Player, _ i: Int, _ box: FiveDiceTexts.Box) -> some View {
        let score = i < player.scores.count ? player.scores[i] : nil
        let option = turn(player) && preview && i < fiveDice.game.possibleScores.count ? fiveDice.game.possibleScores[i] : nil
        let flash = scored == "\(player.seat):\(box.key)"
        return ZStack {
            if let score {
                Text(String(score)).fontWeight(.semibold).scaleEffect(flash ? 1.4 : 1)
            } else if let option {
                Text(String(option)).foregroundStyle(option == 0 ? Theme.muted.opacity(0.6) : Theme.primaryDark.opacity(0.7))
            }
        }
        .frame(maxWidth: .infinity, minHeight: 46)
        .background(flash ? Color(hex: 0xFFE2A1) : turn(player) ? Theme.gold.opacity(0.16) : .clear)
        .overlay(alignment: .leading) { Rectangle().fill(Color(hex: 0xC9AE86)).frame(width: 2) }
    }

    private func sum(_ name: String, _ note: String?, total: Bool = false, _ value: @escaping (FiveDiceState.Player) -> String) -> some View {
        GridRow {
            head(name, note, sum: true)
            ForEach(fiveDice.game.players, id: \.seat) { player in
                Text(value(player))
                    .font(.system(size: total ? 30 : 26, weight: .bold))
                    .frame(maxWidth: .infinity, minHeight: 46)
                    .background(turn(player) ? Color(hex: 0xF1DCB4) : Theme.surfaceSoft)
                    .overlay(alignment: .leading) { Rectangle().fill(Color(hex: 0xC9AE86)).frame(width: 2) }
            }
        }
    }
}

