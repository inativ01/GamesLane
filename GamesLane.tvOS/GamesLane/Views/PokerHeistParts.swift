import SwiftUI

/// A chip of a stage (white, yellow, orange, red) with its number (or "?" for one removed by Blackout); a chip that no
/// longer counts is faded and crossed out in red.
struct ChipView: View {
    static let colors: [(Color, Color)] = [
        (Color(hex: 0xFBFAF7), Theme.ink),
        (Color(hex: 0xF2CF4A), Theme.ink),
        (Color(hex: 0xEC8A2C), Theme.ink),
        (Color(hex: 0xB3261E), .white),
    ]

    let stage: Int
    let label: String
    var size: CGFloat = 26
    var void = false

    var body: some View {
        let (background, ink) = Self.colors[min(max(stage, 0), 3)]
        Text(label)
            .font(.system(size: size, weight: .heavy))
            .foregroundStyle(ink)
            .frame(width: 2.1 * size, height: 2.1 * size)
            .background(background, in: Circle())
            .overlay(Circle().strokeBorder(.black.opacity(0.28), style: StrokeStyle(lineWidth: 3, dash: [6, 4])))
            .overlay {
                if void {
                    Capsule().fill(Color(hex: 0xD32F2F)).frame(width: 2.4 * size, height: 0.18 * size).rotationEffect(.degrees(-45))
                }
            }
            .opacity(void ? 0.6 : 1)
            .environment(\.layoutDirection, .leftToRight)
    }
}

/// Every playing seat's chips from all stages on the felt (`.chip-table` in styles.css), at the table's font size `f`:
/// each player's number in gold, icon and name, and what the heist's cards did to them; 👍 for the players ready in the
/// current stage; skipped stages struck out, and the group decisions under way under the table.
struct ChipTableView: View {
    let heist: PokerHeistTexts
    let server: URL
    let f: CGFloat
    /// The table's width: each stage's column takes 0.17 of it, and the players the rest.
    let width: CGFloat

    var body: some View {
        let game = heist.game
        let texts = heist.texts
        VStack(alignment: .leading, spacing: 0) {
            HStack(spacing: 0) {
                Text(texts.t("Player").uppercased()).frame(maxWidth: .infinity, alignment: .leading)
                ForEach(0..<4, id: \.self) { stage in
                    Text(texts.t(PokerHeistTexts.stages[stage]).uppercased())
                        .strikethrough(game.skippedStages.contains(stage))
                        .opacity(game.skippedStages.contains(stage) ? 0.45 : 1)
                        .frame(width: column)
                }
            }
            .font(.system(size: 0.75 * f, weight: .semibold))
            .kerning(0.03 * f)
            .foregroundStyle(Color(hex: 0xCFE3D4))
            .padding(0.3 * f)
            ForEach(game.playingSeats, id: \.self) { seat in
                HStack(spacing: 0) {
                    player(seat).frame(maxWidth: .infinity, alignment: .leading)
                    ForEach(0..<4, id: \.self) { stage in
                        cell(stage, seat).frame(width: column)
                    }
                }
                .padding(0.25 * f)
                .overlay(alignment: .top) { Rectangle().fill(.white.opacity(0.12)).frame(height: 2) }
            }
            ForEach(heist.notes, id: \.self) { note in
                Text(note)
                    .font(.system(size: 0.9 * f))
                    .foregroundStyle(Color(hex: 0xFFD7D2))
                    .padding(.top, 0.4 * f)
            }
        }
        .font(.system(size: f))
        .frame(width: width)
    }

    private var column: CGFloat { 0.17 * width }

    private func player(_ seat: Int) -> some View {
        VStack(alignment: .leading, spacing: 0.1 * f) {
            HStack(spacing: 0) {
                Text(String(heist.playerNumber(seat)))
                    .font(.system(size: f, weight: .heavy))
                    .foregroundStyle(Theme.gold)
                    .frame(minWidth: 1.4 * f, alignment: .leading)
                    .padding(.trailing, 0.35 * f)
                SeatLabel(seat: heist.state.seat(seat), fallback: heist.seatName(seat), texts: heist.texts, server: server, size: 1.2 * f)
                let joker = heist.jokerMark(seat)
                if !joker.isEmpty {
                    Text(joker).padding(.leading, 0.3 * f)
                }
            }
            ForEach(Array(heist.facts(seat).enumerated()), id: \.offset) { _, fact in
                HStack(spacing: 0.3 * f) {
                    Text(fact.text)
                    if let passed = fact.passed {
                        Text(heist.texts.t(passed ? "PASS" : "FAIL"))
                            .font(.system(size: 0.85 * f, weight: .black))
                            .kerning(0.07 * f)
                            .padding(.horizontal, 0.34 * f)
                            .background(passed ? Theme.green : Color(hex: 0xB3261E), in: RoundedRectangle(cornerRadius: 0.2 * f))
                            .foregroundStyle(.white)
                    }
                }
                .font(.system(size: 0.85 * f, weight: .bold))
                .foregroundStyle(Theme.gold)
                .padding(.leading, 1.75 * 0.85 * f)
            }
        }
    }

    @ViewBuilder
    private func cell(_ stage: Int, _ seat: Int) -> some View {
        let game = heist.game
        let ready = stage == game.stage && game.phase == "Betting" && game.readySeats.contains(seat)
        HStack(spacing: 0.25 * f) {
            switch heist.cell(stage, seat) {
            case .chip(let number, let void):
                ChipView(stage: stage, label: String(number), size: 0.9 * f, void: void)
                    .transition(.scale.combined(with: .opacity))
            case .removed:
                ChipView(stage: stage, label: "?", size: 0.9 * f)
            case .dash:
                Text("–")
            case .empty:
                Color.clear.frame(width: 1.9 * f, height: 1.9 * f)
            }
            if ready {
                Text("👍")
            }
        }
    }
}
