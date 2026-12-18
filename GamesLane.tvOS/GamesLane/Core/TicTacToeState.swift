import Foundation

/// Tic-tac-toe's public state (`TicTacToeState` in Sessions/TicTacToeSession.cs): the round's board ("X", "O" or "None"
/// in each cell), the mark to play, the round's winner ("None" until there is one), each seat's wins and the draws so
/// far, and the wins that win the match (`Match` on the server). Seat 0 plays X, seat 1 plays O.
struct TicTacToeState: Decodable, Equatable {
    static let marks = ["X", "O"]

    let round: Int
    let board: [String]
    let currentTurn: String
    let winner: String
    let isDraw: Bool
    let scores: [Int]
    let draws: Int
    let target: Int

    var isRoundOver: Bool { isDraw || winner != "None" }

    static func seat(_ mark: String) -> Int {
        marks.firstIndex(of: mark) ?? 0
    }
}

/// What the Tic-tac-toe screen says, as an observer sees it on the page (`tictactoe.js` is the reference).
struct TicTacToeTexts {
    let game: TicTacToeState
    let state: SessionState
    let texts: Texts

    /// "Ada (X)", or the mark alone for an empty seat.
    func markName(_ mark: String) -> String {
        "\(state.name(TicTacToeState.seat(mark)) ?? mark) (\(mark))"
    }

    var status: String {
        if !game.isRoundOver {
            return "⏳ " + texts.t("Waiting for {name}", ["name": markName(game.currentTurn)])
        }
        if game.isDraw {
            return "🤝 " + texts.t("Round {n} is a draw", ["n": game.round])
        }
        return "🏆 " + texts.t("{name} wins round {n}", ["name": markName(game.winner), "n": game.round])
    }

    /// The match facts over the scores: the round, the draws and the wins that win the match.
    var facts: String {
        var lines = MatchFacts.lines(round: game.round, target: game.target, texts: texts, roundText: "Round {n}")
        lines.insert(texts.t("Draws: {n}", ["n": game.draws]), at: game.target == 1 ? 0 : 1)
        return lines.joined(separator: " · ")
    }

    /// The seat to play, outlined in the score row, or nil once the round is over.
    var acting: Int? {
        game.isRoundOver ? nil : TicTacToeState.seat(game.currentTurn)
    }
}
