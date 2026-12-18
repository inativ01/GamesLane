import SwiftUI

/// The results screen over a finished game, as a watcher sees it on the page (`updateResults` in common.js): the winners
/// (or the crew's success or failure, or a draw), then every place with its medal or number, its players and its score.
struct ResultsView: View {
    let result: GameResult
    let state: SessionState
    let texts: Texts
    let server: URL

    var body: some View {
        ZStack {
            Color.black.opacity(0.4).ignoresSafeArea()
            Panel {
                VStack(spacing: 28) {
                    Text(Self.title(result, state, texts))
                        .font(.system(size: 54, weight: .heavy))
                        .multilineTextAlignment(.center)
                    if !result.places.isEmpty {
                        VStack(spacing: 12) {
                            ForEach(Array(result.places.enumerated()), id: \.offset) { _, place in
                                line(place)
                            }
                        }
                    }
                }
                .frame(width: 900)
            }
        }
        .transition(.opacity)
    }

    /// The title a watcher sees: the crew's success or failure, a draw, or the winners.
    static func title(_ result: GameResult, _ state: SessionState, _ texts: Texts) -> String {
        if let crewWon = result.crewWon {
            return crewWon ? "🏆 " + texts.t("The crew wins!") : "🚨 " + texts.t("The alarm went off")
        }
        if result.isDraw {
            return "🤝 " + texts.t("Game drawn")
        }
        let first = result.places.filter { $0.place == 1 }.flatMap(\.seats)
        return "🏆 " + (first.count == 1
            ? texts.t("{name} wins!", ["name": state.names(first, texts)])
            : texts.t("{names} win the game!", ["names": state.names(first, texts)]))
    }

    /// A place's medal (🥇🥈🥉) or number.
    static func medal(_ place: Int) -> String {
        place <= 3 ? ["🥇", "🥈", "🥉"][place - 1] : "#\(place)"
    }

    private func line(_ place: GameResult.Place) -> some View {
        HStack(spacing: 20) {
            Text(Self.medal(place.place))
                .font(.system(size: 40, weight: .heavy))
                .frame(minWidth: 60)
            VStack(alignment: .leading, spacing: 6) {
                ForEach(place.seats, id: \.self) { seat in
                    SeatLabel(seat: state.seat(seat), fallback: state.name(seat) ?? texts.t("Empty seat"), texts: texts, server: server, size: 40)
                }
            }
            Spacer(minLength: 20)
            if let score = place.score {
                Text(String(score))
                    .font(.system(size: 40, weight: .bold).monospacedDigit())
                    .environment(\.layoutDirection, .leftToRight)
            }
        }
        .padding(.horizontal, 24)
        .padding(.vertical, 12)
        .background(Theme.surfaceSoft, in: RoundedRectangle(cornerRadius: 16))
    }
}
