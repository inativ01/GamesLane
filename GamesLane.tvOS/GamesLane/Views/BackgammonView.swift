import SwiftUI

/// Backgammon as observers see it on the page (backgammon.js) on a landscape screen: the board from white's side, and
/// in a column at the screen's end the players' scores and pip counts (the seat to act outlined); under the board the
/// message, then the match facts.
struct BackgammonView: View {
    let game: BackgammonState
    let state: SessionState
    let texts: Texts
    let server: URL

    var body: some View {
        let backgammon = BackgammonTexts(game: game, state: state, texts: texts)
        GameScreen(state: state, texts: texts, server: server, status: Text(StatusText.clean(backgammon.status))) {
            VStack(spacing: 16) {
                BesideScores {
                    BackgammonBoard(game: game)
                        .frame(width: 1100, height: 1100 * BackgammonBoard.height / BackgammonBoard.width)
                } chips: {
                    ForEach(0..<2, id: \.self) { seat in
                        ScoreChip(state: state, seat: seat, fallback: backgammon.colorName(seat), texts: texts, server: server,
                                  score: game.scores[seat], extra: texts.t("{n} pips", ["n": game.pips[seat]]),
                                  acting: !game.isOver && game.actingSeat == seat, fillsWidth: true) {
                            Circle()
                                .fill(seat == 0 ? Color(hex: 0xF4EFE6) : Color(hex: 0x2B2420))
                                .overlay(Circle().strokeBorder(seat == 0 ? Color(hex: 0x8A7F70) : .clear, lineWidth: 2))
                                .frame(width: 30, height: 30)
                        }
                    }
                } facts: {
                    EmptyView()
                }
                if !backgammon.message.isEmpty {
                    Text(backgammon.message).font(.system(size: 32)).foregroundStyle(Theme.muted).multilineTextAlignment(.center)
                }
                Text(backgammon.facts).font(.system(size: 32, weight: .semibold)).foregroundStyle(Theme.muted)
            }
        }
    }
}

/// The board (`drawGame` in backgammon.js), laid out from black's side and turned around, as observers see it from
/// white's: the points, the checkers (up to 5 a point, the count on the top one), the bar, the borne-off checkers, the
/// dice and the cube. The checker just moved slides from where it was, and dice just rolled tumble for a second.
struct BackgammonBoard: View {
    static let width: CGFloat = 824
    static let height: CGFloat = 602
    private static let pw: CGFloat = 56, border: CGFloat = 16, half: CGFloat = 336, barWidth: CGFloat = 56, trayWidth: CGFloat = 64
    private static let pointHeight: CGFloat = 250, radius: CGFloat = 25
    private static let left = border, right = border + half + barWidth, boardWidth = right + half + border
    private static let barX = left + half + barWidth / 2, midY = height / 2

    let game: BackgammonState
    @State private var rolled = Date.distantPast
    @State private var rollingSeats: Set<Int> = []
    @State private var arrived = Date.distantPast
    @State private var departure = CGPoint.zero
    @State private var tick = 0

    var body: some View {
        let animating = Date().timeIntervalSince(max(rolled, arrived)) < 1.05
        TimelineView(.animation(paused: !animating)) { timeline in
            Canvas { context, size in
                context.scaleBy(x: size.width / Self.width, y: size.height / Self.height)
                draw(&context, at: timeline.date)
            }
        }
        .id(tick)
        .onChange(of: game) { old, new in
            if new.rolls != old.rolls {
                let opening = new.phase == "Opening" || new.openingRoll != nil
                let wasTie = old.isOpeningTie
                rollingSeats = opening
                    ? Set([0, 1].filter { new.openingDice[$0] != nil && (wasTie || old.openingDice[$0] == nil) })
                    : Set([new.dice.isEmpty ? new.lastTurn?.seat : new.turn].compactMap { $0 })
                rolled = Date()
                settle()
            }
            if let last = new.lastMove, Self.arrivalKey(new) != Self.arrivalKey(old) {
                let from = BackgammonState.toBlack(last.move.from, last.seat)
                departure = from == BackgammonState.bar ? CGPoint(x: Self.barX, y: Self.midY)
                    : CGPoint(x: Self.pointX(from), y: Self.checkerY(from, min(new.checkers(from)?.count ?? 0, 4)))
                arrived = Date()
                settle()
            }
        }
    }

    /// What makes the last move new: the game, the moves this turn, the last turn and the move.
    static func arrivalKey(_ game: BackgammonState) -> String {
        guard let last = game.lastMove else {
            return ""
        }
        return "\(game.gameNumber):\(game.played.count):\(String(describing: game.lastTurn)):\(last.seat):\(last.move.from)-\(last.move.to)"
    }

    // Redraws once the animations are over, so the timeline pauses.
    private func settle() {
        Task {
            try? await Task.sleep(for: .seconds(1.1))
            tick += 1
        }
    }

    // The x of the middle of black's point p (1 to 24), before the board is turned around.
    private static func pointX(_ p: Int) -> CGFloat {
        let p = CGFloat(p)
        if p <= 6 { return right + half - (p - 0.5) * pw }
        if p <= 12 { return left + half - (p - 6.5) * pw }
        if p <= 18 { return left + (p - 12.5) * pw }
        return right + (p - 18.5) * pw
    }

    private static func isBottom(_ p: Int) -> Bool { p <= 12 }

    private static func checkerY(_ p: Int, _ k: Int) -> CGFloat {
        isBottom(p) ? height - border - radius - CGFloat(k) * 2 * radius : border + radius + CGFloat(k) * 2 * radius
    }

    // A point of the board as observers see it: turned around, for white's side.
    private static func turned(_ x: CGFloat, _ y: CGFloat) -> CGPoint {
        CGPoint(x: width - x, y: height - y)
    }

    private static func turned(_ rect: CGRect) -> CGRect {
        CGRect(x: width - rect.maxX, y: height - rect.maxY, width: rect.width, height: rect.height)
    }

    // A number from 0 to 1 that stays the same for the same seed (the faces of tumbling dice).
    private static func random(_ seed: Int) -> Double {
        var x = UInt64(truncatingIfNeeded: seed) &* 0x9E37_79B9_7F4A_7C15
        x ^= x >> 31
        x = x &* 0xBF58_476D_1CE4_E5B9
        x ^= x >> 29
        return Double(x % 10_000) / 10_000
    }

    private func draw(_ context: inout GraphicsContext, at now: Date) {
        let (w, h, b) = (Self.width, Self.height, Self.border)
        let field = Gradient(colors: [Color(hex: 0xE2BF8A), Color(hex: 0xCFA66D)])
        context.fill(Path(roundedRect: CGRect(x: 0, y: 0, width: w, height: h), cornerRadius: 14),
                     with: .linearGradient(Gradient(colors: [Color(hex: 0x6E3D1C), Color(hex: 0x4A2610)]),
                                           startPoint: CGPoint(x: 0, y: h), endPoint: .zero))
        for x in [Self.left, Self.right] {
            context.fill(Path(Self.turned(CGRect(x: x, y: b, width: Self.half, height: h - 2 * b))),
                         with: .linearGradient(field, startPoint: CGPoint(x: 0, y: h), endPoint: .zero))
        }
        context.fill(Path(roundedRect: Self.turned(CGRect(x: Self.boardWidth, y: b, width: Self.trayWidth - b, height: h - 2 * b)), cornerRadius: 6),
                     with: .color(Color(hex: 0x3B1F0D)))
        for p in 1...24 {
            var point = Path()
            point.addLines(trianglePoints(p))
            point.closeSubpath()
            context.fill(point, with: .color(p % 2 == 1 ? Color(hex: 0x5A2D12) : Color(hex: 0xF3E6C8)))
            context.stroke(point, with: .color(Color(hex: 0x2A1508).opacity(0.35)), lineWidth: 1)
        }
        for x in [Self.left, Self.right] {
            context.stroke(Path(Self.turned(CGRect(x: x - 1.5, y: b - 1.5, width: Self.half + 3, height: h - 2 * b + 3))),
                           with: .color(Color(hex: 0x2A1508).opacity(0.8)), lineWidth: 3)
        }
        drawCheckers(&context, at: now)
        for seat in [0, 1] {
            for k in 0..<game.off[seat] {
                let y = seat == 1 ? h - b - 16 - CGFloat(k) * 13 : b + 6 + CGFloat(k) * 13
                let slice = Path(roundedRect: Self.turned(CGRect(x: Self.boardWidth + 6, y: y, width: Self.trayWidth - b - 12, height: 10)), cornerRadius: 3)
                context.fill(slice, with: .color(seat == 0 ? Color(hex: 0xF4EFE6) : Color(hex: 0x2B2420)))
                if seat == 1 {
                    context.stroke(slice, with: .color(Color(hex: 0xF4EFE6)), lineWidth: 1)
                }
            }
        }
        drawDice(&context, at: now)
        if game.cubeEnabled {
            let y = game.cubeOwner == nil ? Self.midY : game.cubeOwner == 1 ? h - b - 26 : b + 26
            let cube = Path(roundedRect: Self.turned(CGRect(x: Self.barX - 22, y: y - 22, width: 44, height: 44)), cornerRadius: 7)
            context.fill(cube, with: .color(Color(hex: 0xF8F4EA)))
            context.stroke(cube, with: .color(Color(hex: 0x2B2420)), lineWidth: 2)
            context.draw(Text(String(game.cubeValue == 1 ? 64 : game.cubeValue)).font(.system(size: 20, weight: .heavy))
                .foregroundColor(Color(hex: 0x2B2420)), at: Self.turned(Self.barX, y))
        }
    }

    private func trianglePoints(_ p: Int) -> [CGPoint] {
        let x = Self.pointX(p)
        let base = Self.isBottom(p) ? Self.height - Self.border : Self.border
        let tip = Self.isBottom(p) ? base - Self.pointHeight : base + Self.pointHeight
        return [Self.turned(x - Self.pw / 2 + 2, base), Self.turned(x + Self.pw / 2 - 2, base), Self.turned(x, tip)]
    }

    private func checker(_ context: inout GraphicsContext, _ seat: Int, _ center: CGPoint, _ label: String = "") {
        let r = Self.radius
        let white = seat == 0
        let disc = Path(ellipseIn: CGRect(x: center.x - r + 1.5, y: center.y - r + 1.5, width: 2 * r - 3, height: 2 * r - 3))
        context.fill(disc, with: .color(white ? Color(hex: 0xF4EFE6) : Color(hex: 0x2B2420)))
        context.stroke(disc, with: .color(white ? Color(hex: 0x8A7F70) : Color(hex: 0xF4EFE6)), lineWidth: 2)
        context.stroke(Path(ellipseIn: CGRect(x: center.x - 0.62 * r, y: center.y - 0.62 * r, width: 1.24 * r, height: 1.24 * r)),
                       with: .color(white ? Color(hex: 0xD6CBB8) : Color(hex: 0x4A403A)), lineWidth: 2)
        if !label.isEmpty {
            context.draw(Text(label).font(.system(size: 20, weight: .bold)).foregroundColor(white ? Color(hex: 0x2B2420) : Color(hex: 0xF4EFE6)),
                         at: center)
        }
    }

    // The checkers on the points (the one just moved sliding in, lifted), and on the bar: black's below the middle.
    private func drawCheckers(_ context: inout GraphicsContext, at now: Date) {
        let progress = now.timeIntervalSince(arrived) / 0.5
        let arrival = progress < 1 ? game.lastMove.map { BackgammonState.toBlack($0.move.to, $0.seat) } : nil
        for p in 1...24 {
            guard let stack = game.checkers(p) else {
                continue
            }
            let shown = min(stack.count, 5)
            for k in 0..<shown {
                let top = k == shown - 1
                var center = CGPoint(x: Self.pointX(p), y: Self.checkerY(p, k))
                var lifted = context
                if top && p == arrival {
                    let t = progress < 0.5 ? 2 * progress * progress : 1 - pow(-2 * progress + 2, 2) / 2
                    center = CGPoint(x: departure.x + (center.x - departure.x) * t, y: departure.y + (center.y - departure.y) * t)
                    let point = Self.turned(center.x, center.y)
                    let scale = 1 + 0.15 * sin(.pi * progress)
                    lifted.translateBy(x: point.x, y: point.y)
                    lifted.scaleBy(x: scale, y: scale)
                    lifted.translateBy(x: -point.x, y: -point.y)
                }
                checker(&lifted, stack.seat, Self.turned(center.x, center.y), top && stack.count > 5 ? String(stack.count) : "")
            }
        }
        for seat in [0, 1] {
            let count = game.bar[seat]
            let direction: CGFloat = seat == 1 ? 1 : -1
            for k in 0..<min(count, 3) {
                let label = k == min(count, 3) - 1 && count > 3 ? String(count) : ""
                checker(&context, seat, Self.turned(Self.barX, Self.midY + direction * (58 + CGFloat(k) * 2 * Self.radius)), label)
            }
        }
    }

    // Each seat's dice on its own half: during the opening roll each player's one die; then the mover's dice, used ones
    // faded; between turns the last roll, faded. Dice just rolled show random faces and tumble.
    private func drawDice(_ context: inout GraphicsContext, at now: Date) {
        let elapsed = now.timeIntervalSince(rolled)
        let slice = Int(elapsed / 0.09)
        func row(_ values: [Int], _ seat: Int, _ used: [Bool]) {
            let tumbling = elapsed < 1 && rollingSeats.contains(seat)
            let size: CGFloat = values.count == 4 ? 36 : 46
            let sideX = seat == 1 ? Self.right + Self.half / 2 : Self.left + Self.half / 2
            for (i, value) in values.enumerated() {
                let seed = slice * 16 + seat * 8 + i
                let face = tumbling ? 1 + Int(Self.random(seed) * 6) : value
                let center = Self.turned(sideX + (CGFloat(i) - CGFloat(values.count - 1) / 2) * (size + 10), Self.midY)
                var die = context
                die.opacity = !tumbling && used[i] ? 0.3 : 1
                die.translateBy(x: center.x, y: center.y)
                if tumbling {
                    die.rotate(by: .degrees(Self.random(seed + 7) * 50 - 25))
                }
                let square = Path(roundedRect: CGRect(x: -size / 2, y: -size / 2, width: size, height: size), cornerRadius: size * 0.18)
                die.fill(square, with: .color(seat == 0 ? .white : Color(hex: 0x2B2420)))
                die.stroke(square, with: .color(seat == 0 ? Color(hex: 0x2B2420) : .black), lineWidth: 2)
                for (col, line) in DieFace.pips[face] ?? [] {
                    let x = CGFloat(col - 1) * size * 0.28, y = CGFloat(line - 1) * size * 0.28, r = size * 0.09
                    die.fill(Path(ellipseIn: CGRect(x: x - r, y: y - r, width: 2 * r, height: 2 * r)),
                             with: .color(seat == 0 ? Color(hex: 0x2B2420) : Color(hex: 0xF4EFE6)))
                }
            }
        }
        if game.phase == "Opening" || game.openingRoll != nil {
            for seat in [0, 1] {
                if let value = game.openingDice[seat] {
                    row([value], seat, [false])
                }
            }
        } else if game.dice.count == 2 {
            let all = game.dice[0] == game.dice[1] ? game.dice + game.dice : game.dice
            var left = game.diceLeft
            let used = all.map { value in
                guard let at = left.firstIndex(of: value) else {
                    return true
                }
                left.remove(at: at)
                return false
            }
            row(all, game.turn, used)
        } else if let last = game.lastTurn {
            row(last.dice, last.seat, last.dice.map { _ in true })
        }
    }
}
