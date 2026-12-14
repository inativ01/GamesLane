import Foundation

struct WolfAndSheepState: Decodable, Equatable {
    let board: [String]
    let currentTurn: String
    let winner: String?

    var turnSeat: Int { currentTurn == "Wolf" ? 0 : 1 }
    var winnerSeat: Int? { winner.map { $0 == "Wolf" ? 0 : 1 } }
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
