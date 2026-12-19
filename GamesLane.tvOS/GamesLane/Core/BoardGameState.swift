import Foundation

/// The facts of a two-player match played game after game (`matchFacts` in common.js): the round (called by
/// `roundText`) unless the match is one game, and the wins that win it, if any.
enum MatchFacts {
    static func lines(round: Int, target: Int, texts: Texts, roundText: String = "Game {n}", byPoints: Bool = false) -> [String] {
        [target == 1 ? nil : texts.t(roundText, ["n": round]),
         target > 1 ? texts.t(byPoints ? "First to {n} points" : "First to {n} wins", ["n": target]) : nil].compactMap { $0 }
    }
}

/// Wolf and Sheep's public state (`WolfAndSheepState` in Sessions/WolfAndSheepSession.cs): the board, the side to play
/// and the winner ("Wolf" or "Sheep"), the seat playing the wolf in this game (the players change sides after each game
/// of a match), and the match: the game's number, each seat's wins and the wins that win it.
struct WolfAndSheepState: Decodable, Equatable {
    let board: [String]
    let currentTurn: String
    let winner: String?
    let wolfSeat: Int
    let round: Int
    let wins: [Int]
    let target: Int

    func seat(_ side: String) -> Int { side == "Wolf" ? wolfSeat : 1 - wolfSeat }
    var turnSeat: Int { seat(currentTurn) }
    var winnerSeat: Int? { winner.map(seat) }
}

struct MancalaState: Decodable, Equatable {
    let bowls: [Int]
    let currentTurn: Int
    let winner: Int?
    let isDraw: Bool
}

struct NineMensMorrisState: Decodable, Equatable {
    let board: [String]
    let phase: String
    let piecesToPlace: [Int]
    let currentTurn: Int
    let winner: Int?
    let isDraw: Bool
    let mustRemove: Bool
    let quietMoves: Int
    let round: Int
    let wins: [Int]
    let draws: Int
    let target: Int
}

struct BoardGameTexts {
    let state: SessionState
    let texts: Texts
    let roles: [String]

    func name(_ seat: Int) -> String {
        state.name(seat) ?? texts.t(roles.indices.contains(seat) ? roles[seat] : "Empty seat")
    }

    func status(turn: Int, winner: Int?, draw: Bool = false) -> String {
        if draw {
            return "🤝 " + texts.t("Game drawn")
        }
        if let winner {
            return "🏆 " + texts.t("{name} wins!", ["name": name(winner)])
        }
        return "⏳ " + texts.t("Waiting for {name}", ["name": name(turn)])
    }
}
