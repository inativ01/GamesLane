import SwiftUI

/// Wolf and Sheep as observers see it on the page (wolf-and-sheep.js): the players in their panel with their sides and
/// wins (under the game and the match's target), and the board in a dark wooden frame, the wolf outlined in white.
struct WolfAndSheepView: View {
    let game: WolfAndSheepState
    let state: SessionState
    let texts: Texts
    let server: URL

    var body: some View {
        let roles = game.wolfSeat == 0 ? ["Wolf", "Sheep"] : ["Sheep", "Wolf"]
        let labels = BoardGameTexts(state: state, texts: texts, roles: roles)
        let facts = MatchFacts.lines(round: game.round, target: game.target, texts: texts)
        GameScreen(state: state, texts: texts, server: server,
                   status: Text(StatusText.clean(labels.status(turn: game.turnSeat, winner: game.winnerSeat))),
                   contentFillsAvailableHeight: true) {
            TVPanels(head: facts.isEmpty ? nil : facts.joined(separator: " · ")) {
                ForEach(0..<2, id: \.self) { seat in
                    ScoreChip(state: state, seat: seat, fallback: labels.name(seat), texts: texts, server: server,
                              score: game.wins.indices.contains(seat) ? game.wins[seat] : 0,
                              acting: game.winner == nil && game.turnSeat == seat) {
                        Text(texts.t(roles[seat]))
                    }
                }
            } board: {
                ScaledToFit {
                    Grid(horizontalSpacing: 0, verticalSpacing: 0) {
                        ForEach(0..<8, id: \.self) { row in
                            GridRow {
                                ForEach(0..<8, id: \.self) { column in
                                    let index = row * 8 + column
                                    let piece = game.board.indices.contains(index) ? game.board[index] : "None"
                                    Rectangle().fill((row + column).isMultiple(of: 2) ? Color(hex: 0xE8D7B8) : Color(hex: 0x815A36))
                                    .frame(width: 92, height: 92)
                                    .overlay {
                                        if piece == "Wolf" {
                                            Text("🐺").font(.system(size: 88)).whiteOutline()
                                        } else if piece == "Sheep" {
                                            Text("🐑").font(.system(size: 88))
                                        }
                                    }
                                }
                            }
                        }
                    }
                    .border(Color(hex: 0x6F4A27), width: 6)
                    .shadow(color: Theme.ink.opacity(0.08), radius: 2, y: 2)
                    .environment(\.layoutDirection, .leftToRight)
                }
            }
        }
    }
}

/// Mancala as observers see it on the page (mancala.js): the board, and under it each player's name on their
/// store's side. The board has the north player's store on the left and the south player's on the right (the player to
/// play outlined in gold), each with its count below, and between them the two rows of pits with their counts outside;
/// every bowl shows its seeds as coloured beads, laid out as the page lays them out.
struct MancalaView: View {
    let game: MancalaState
    let state: SessionState
    let texts: Texts
    let server: URL

    private func count(_ index: Int) -> Int {
        game.bowls.indices.contains(index) ? game.bowls[index] : 0
    }

    var body: some View {
        let labels = BoardGameTexts(state: state, texts: texts, roles: ["East", "West"])
        GameScreen(state: state, texts: texts, server: server,
                   status: Text(StatusText.clean(labels.status(turn: game.currentTurn, winner: game.winner, draw: game.isDraw))),
                   contentFillsAvailableHeight: true) {
            VStack(spacing: 0) {
                HStack(spacing: 16) {
                    store(13)
                    VStack(spacing: 16) {
                        HStack(alignment: .bottom, spacing: 11) {
                            ForEach(Array((7...12).reversed()), id: \.self) { bowl in
                                VStack(spacing: 6) {
                                    countLabel(bowl)
                                    pit(bowl)
                                }
                            }
                        }
                        HStack(alignment: .top, spacing: 11) {
                            ForEach(0..<6, id: \.self) { bowl in
                                VStack(spacing: 6) {
                                    pit(bowl)
                                    countLabel(bowl)
                                }
                            }
                        }
                    }
                    store(6)
                }
                .padding(.top, 24)
                Spacer(minLength: 24)
                // Each name on its player's store's side.
                HStack(spacing: 40) {
                    name(1, labels)
                    Spacer(minLength: 0)
                    name(0, labels)
                }
                .padding(.bottom, 24)
            }
            .frame(maxHeight: .infinity)
            .foregroundStyle(Theme.ink)
            .environment(\.layoutDirection, .leftToRight)
        }
    }

    /// A bowl's count; a store's is its player's score.
    private func countLabel(_ bowl: Int, store: Bool = false) -> some View {
        Text(String(count(bowl))).font(.system(size: store ? 56 : 32, weight: store ? .heavy : .bold).monospacedDigit())
            .fixedSize().frame(height: 48)
    }

    private func pit(_ bowl: Int) -> some View {
        MancalaBowl(count: count(bowl), bowl: bowl, store: false)
            .frame(width: 228, height: 200)
    }

    private func name(_ seat: Int, _ labels: BoardGameTexts) -> some View {
        SeatLabel(seat: state.seat(seat), fallback: labels.name(seat), texts: texts, server: server, size: 52)
            .font(.system(size: 46, weight: .semibold))
            .environment(\.layoutDirection, texts.isRightToLeft ? .rightToLeft : .leftToRight)
    }

    private func store(_ bowl: Int) -> some View {
        let seat = bowl == 6 ? 0 : 1
        return VStack(spacing: 6) {
            Color.clear.frame(width: 201, height: 48)
            MancalaBowl(count: count(bowl), bowl: bowl, store: true)
                .frame(width: 201)
                .frame(maxHeight: .infinity)
                .overlay {
                    if game.winner == nil && !game.isDraw && game.currentTurn == seat {
                        MancalaBowl.shape(store: true).stroke(Theme.gold, lineWidth: 6).padding(-3)
                    }
                }
            countLabel(bowl, store: true)
        }
        .frame(height: 2 * (48 + 6 + 200) + 16)
    }
}

/// A Mancala bowl (`.mancala-pit` or `.mancala-store` in styles.css) with its seeds as beads (`renderBeads` in
/// mancala.js): each bead at the best of 40 spots from the bowl's own random sequence, the one farthest from the beads
/// already placed, so the beads lie where the page puts them.
struct MancalaBowl: View {
    static let colors: [(UInt32, UInt32, UInt32)] = [
        (0xFFF1C1, 0xED9E18, 0x713B0B), (0xC4FFF3, 0x12A88E, 0x07564E), (0xE0D1FF, 0x7548D5, 0x30195F),
        (0xFFC8E0, 0xDF367A, 0x73183F), (0xC5EAFF, 0x2187D1, 0x124269), (0xFFF3B1, 0xE7C125, 0x725511),
    ]
    static let diameter = 0.36

    struct Bead {
        let x: Double
        let y: Double
        let color: (UInt32, UInt32, UInt32)
        let rotation: Double
    }

    let count: Int
    let bowl: Int
    let store: Bool

    static func shape(store: Bool) -> some Shape {
        GeometryShape(store: store)
    }

    /// The beads' centres as fractions of the bowl's inside, which is `height` of its width high.
    static func beads(count: Int, bowl: Int, height: Double) -> [Bead] {
        var state = (bowl + 1) * 104729
        func random() -> Double {
            state = state * 48271 % 2147483647
            return Double(state) / 2147483647
        }
        let radiusX = 0.5 - diameter * 0.4
        let radiusY = height / 2 - diameter * 0.4
        var placed: [(Double, Double)] = []
        var beads: [Bead] = []
        for _ in 0..<count {
            var best = (0.0, 0.0)
            var bestDistance = -1.0
            for _ in 0..<40 {
                let angle = random() * 2 * Double.pi
                let distance = random().squareRoot()
                let x = cos(angle) * distance * radiusX
                let y = sin(angle) * distance * radiusY
                let nearest = placed.map { hypot($0.0 - x, $0.1 - y) }.min() ?? .infinity
                if nearest > bestDistance {
                    best = (x, y)
                    bestDistance = nearest
                }
            }
            placed.append(best)
            let color = colors[Int(random() * Double(colors.count))]
            let rotation = (random() * 360).rounded()
            beads.append(Bead(x: 0.5 + best.0, y: (height / 2 + best.1) / height, color: color, rotation: rotation))
        }
        return beads
    }

    var body: some View {
        GeometryReader { geometry in
            let inside = CGSize(width: geometry.size.width - 16, height: geometry.size.height - 16)
            let size = Self.diameter * inside.width
            ZStack(alignment: .topLeading) {
                ForEach(Array(Self.beads(count: count, bowl: bowl, height: inside.height / max(inside.width, 1)).enumerated()), id: \.offset) { _, bead in
                    BeadView(color: bead.color)
                        .frame(width: size, height: size)
                        .rotationEffect(.degrees(bead.rotation))
                        .position(x: 8 + bead.x * inside.width, y: 8 + bead.y * inside.height)
                }
            }
        }
        .background(
            RadialGradient(stops: [.init(color: Color(hex: 0x8C572E), location: 0), .init(color: Color(hex: 0xA96D3C), location: 0.68),
                                   .init(color: Color(hex: 0xC99153), location: 1)],
                           center: UnitPoint(x: 0.5, y: 0.35), startRadius: 0, endRadius: store ? 260 : 150)
        )
        .clipShape(Self.shape(store: store))
        .overlay(Self.shape(store: store).stroke(Color(hex: 0x84552D), lineWidth: 4))
        .overlay(Self.shape(store: store).stroke(Color(hex: 0x271408).opacity(0.45), lineWidth: 10).blur(radius: 6).offset(y: 5)
            .clipShape(Self.shape(store: store)))
        .shadow(color: Theme.ink.opacity(0.08), radius: 2, y: 2)
    }

    private struct GeometryShape: Shape {
        let store: Bool

        func path(in rect: CGRect) -> Path {
            Path(roundedRect: rect, cornerSize: CGSize(width: 0.45 * rect.width, height: (store ? 0.18 : 0.45) * rect.height))
        }
    }
}

/// A glossy bead (`.mancala-bead` in styles.css) in its three shades, with a highlight.
struct BeadView: View {
    let color: (UInt32, UInt32, UInt32)

    var body: some View {
        Circle()
            .fill(RadialGradient(stops: [.init(color: Color(hex: color.0), location: 0), .init(color: Color(hex: color.1), location: 0.48),
                                         .init(color: Color(hex: color.2), location: 1)],
                                 center: UnitPoint(x: 0.35, y: 0.3), startRadius: 0, endRadius: 50))
            .overlay(
                Ellipse().fill(RadialGradient(colors: [.white.opacity(0.95), .white.opacity(0.55), .clear], center: .center, startRadius: 0, endRadius: 10))
                    .frame(width: 22, height: 16)
                    .position(x: 25, y: 18)
            )
            .shadow(color: .black.opacity(0.55), radius: 1, y: 1)
            .compositingGroup()
    }
}

/// Nine Men's Morris as observers see it on the page (nine-mens-morris.js): the players in their panel and the board on a grained wooden board, the empty points as dots and the pieces as white and black stones.
struct NineMensMorrisView: View {
    static let side: CGFloat = 670

    let game: NineMensMorrisState
    let state: SessionState
    let texts: Texts
    let server: URL

    private let points: [(CGFloat, CGFloat)] = [
        (0, 0), (3, 0), (6, 0), (6, 3), (6, 6), (3, 6), (0, 6), (0, 3),
        (1, 1), (3, 1), (5, 1), (5, 3), (5, 5), (3, 5), (1, 5), (1, 3),
        (2, 2), (3, 2), (4, 2), (4, 3), (4, 4), (3, 4), (2, 4), (2, 3),
    ]

    var body: some View {
        let labels = BoardGameTexts(state: state, texts: texts, roles: ["White", "Black"])
        let facts = MatchFacts.lines(round: game.round, target: game.target, texts: texts)
            + (game.draws > 0 ? [texts.t("Draws: {n}", ["n": game.draws])] : [])
        GameScreen(state: state, texts: texts, server: server,
                   status: Text(StatusText.clean(labels.status(turn: game.currentTurn, winner: game.winner, draw: game.isDraw))),
                   contentFillsAvailableHeight: true) {
            TVPanels(head: facts.isEmpty ? nil : facts.joined(separator: " · ")) {
                ForEach(0..<2, id: \.self) { seat in
                    ScoreChip(state: state, seat: seat, fallback: labels.name(seat), texts: texts, server: server,
                              score: game.wins.indices.contains(seat) ? game.wins[seat] : 0,
                              extra: game.phase == "Placing" && game.piecesToPlace.indices.contains(seat)
                                ? texts.t("{n} to place", ["n": game.piecesToPlace[seat]])
                                : texts.t("{n} on the board", ["n": game.board.filter { $0 == (seat == 0 ? "PlayerOne" : "PlayerTwo") }.count]),
                              acting: game.winner == nil && !game.isDraw && game.currentTurn == seat) {
                        Text(texts.t(seat == 0 ? "White" : "Black"))
                    }
                }
            } board: {
                ScaledToFit { board.padding(0.11 * Self.side) }
            }
        }
    }

    private var board: some View {
        let unit = Self.side / 6
        return ZStack {
            Path { path in
                for inset in 0...2 {
                    let start = CGFloat(inset) * unit
                    let side = CGFloat(6 - 2 * inset) * unit
                    path.addRect(CGRect(x: start, y: start, width: side, height: side))
                }
                for (a, b) in [(1, 17), (3, 19), (5, 21), (7, 23)] {
                    path.move(to: position(a))
                    path.addLine(to: position(b))
                }
            }
            .stroke(Color(hex: 0x4A2A10), lineWidth: 3.35)
            ForEach(points.indices, id: \.self) { index in
                point(game.board.indices.contains(index) ? game.board[index] : "None")
                    .position(position(index))
            }
        }
        .frame(width: Self.side, height: Self.side)
        .background(wood.padding(-0.11 * Self.side))
        .environment(\.layoutDirection, .leftToRight)
    }

    // The board's wood (`.morris-board::before`): a diagonal gradient with fine grain, a dark edge and a light inner rim.
    private var wood: some View {
        RoundedRectangle(cornerRadius: 16)
            .fill(LinearGradient(stops: [.init(color: Color(hex: 0xD9A566), location: 0), .init(color: Color(hex: 0xC48A4D), location: 0.5),
                                         .init(color: Color(hex: 0xB07A40), location: 1)], startPoint: .topLeading, endPoint: .bottomTrailing))
            .overlay(
                Canvas { context, size in
                    var x: CGFloat = -size.height * 0.035
                    while x < size.width {
                        for (offset, width, color) in [(0.0, 4.0, Color(hex: 0x5A3414).opacity(0.16)), (18.0, 4.0, Color(hex: 0xFFDCA0).opacity(0.1))] {
                            var line = Path()
                            line.move(to: CGPoint(x: x + offset, y: 0))
                            line.addLine(to: CGPoint(x: x + offset + size.height * 0.035, y: size.height))
                            context.stroke(line, with: .color(color), lineWidth: width)
                        }
                        x += 38
                    }
                }
                .clipShape(RoundedRectangle(cornerRadius: 16))
            )
            .overlay(RoundedRectangle(cornerRadius: 16).inset(by: 10).stroke(Color(hex: 0xFFDCA0).opacity(0.25), lineWidth: 8))
            .overlay(RoundedRectangle(cornerRadius: 16).strokeBorder(Color(hex: 0x5A3414), lineWidth: 6))
            .shadow(color: .black.opacity(0.35), radius: 14, y: 12)
    }

    @ViewBuilder
    private func point(_ piece: String) -> some View {
        let size = 0.09 * Self.side
        switch piece {
        case "PlayerOne":
            Circle()
                .fill(RadialGradient(stops: [.init(color: .white, location: 0), .init(color: Color(hex: 0xE6DFD2), location: 0.6),
                                             .init(color: Color(hex: 0xB9B09F), location: 1)], center: UnitPoint(x: 0.35, y: 0.3), startRadius: 0, endRadius: size * 0.75))
                .overlay(Circle().strokeBorder(Color(hex: 0x6B5F4F), lineWidth: 4))
                .frame(width: size, height: size)
        case "PlayerTwo":
            Circle()
                .fill(RadialGradient(stops: [.init(color: Color(hex: 0x6B645D), location: 0), .init(color: Color(hex: 0x25211E), location: 0.55),
                                             .init(color: Color(hex: 0x050404), location: 1)], center: UnitPoint(x: 0.35, y: 0.3), startRadius: 0, endRadius: size * 0.75))
                .overlay(Circle().strokeBorder(Color(hex: 0x8A8178), lineWidth: 4))
                .frame(width: size, height: size)
        default:
            Circle().fill(Color(hex: 0x3B210E)).frame(width: 0.31 * size, height: 0.31 * size)
        }
    }

    private func position(_ index: Int) -> CGPoint {
        CGPoint(x: points[index].0 * Self.side / 6, y: points[index].1 * Self.side / 6)
    }
}

extension View {
    /// A thin white outline around an emoji (the wolf's `text-shadow` in styles.css).
    func whiteOutline() -> some View {
        self.shadow(color: .white, radius: 0, x: -2, y: -2).shadow(color: .white, radius: 0, x: 2, y: -2)
            .shadow(color: .white, radius: 0, x: -2, y: 2).shadow(color: .white, radius: 0, x: 2, y: 2)
    }
}
