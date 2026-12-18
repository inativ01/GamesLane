import XCTest
@testable import GamesLane

/// A session state as the server sends it, with the game's own state in it, for the TV's games.
enum TestSession {
    static func value(_ gameType: String, _ game: [String: Any], names: [String] = ["Ada", "Ben"], session: [String: Any] = [:]) -> [String: Any] {
        [
            "sessionId": "ABC234", "gameType": gameType, "phase": "Playing", "minSeats": 2, "maxSeats": 4,
            "seats": names.enumerated().map { ["playerId": "p\($0.offset)", "name": $0.element, "icon": "🦊", "status": "Present"] as [String: Any] },
            "gameNumber": 1, "isPublic": false, "hostPlayerId": NSNull(), "notice": NSNull(), "observerCount": 1, "game": game,
        ].merging(session) { $1 }
    }

    static func state(_ gameType: String, _ game: [String: Any], names: [String] = ["Ada", "Ben"], session: [String: Any] = [:]) throws -> SessionState {
        try SignalRProtocol.decode(SessionState.self, from: value(gameType, game, names: names, session: session))
    }

    static func game(_ gameType: String, _ game: [String: Any], names: [String] = ["Ada", "Ben"]) throws -> TvGame {
        let data = try JSONSerialization.data(withJSONObject: value(gameType, game, names: names))
        return try XCTUnwrap(TvGame.decode(gameType, from: data))
    }
}

final class BoardGamesTests: XCTestCase {
    func testNewBoardGameStatesAndObserverStatuses() throws {
        let match: [String: Any] = ["wolfSeat": 0, "round": 1, "wins": [0, 0], "target": 1]
        let wolf = match.merging(["board": ["Wolf", "Sheep"], "currentTurn": "Sheep", "winner": NSNull()]) { $1 }
        guard case .wolfAndSheep(let wolfGame) = try TestSession.game("WolfAndSheep", wolf) else {
            return XCTFail("Expected Wolf and Sheep")
        }
        let wolfLabels = BoardGameTexts(state: try TestSession.state("WolfAndSheep", wolf), texts: .english, roles: ["Wolf", "Sheep"])
        XCTAssertEqual(wolfGame.turnSeat, 1)
        XCTAssertEqual(wolfLabels.status(turn: wolfGame.turnSeat, winner: wolfGame.winnerSeat), "⏳ Waiting for Ben")
        let wonWolf = match.merging(["board": [], "currentTurn": "Wolf", "winner": "Wolf"]) { $1 }
        guard case .wolfAndSheep(let winner) = try TestSession.game("WolfAndSheep", wonWolf) else {
            return XCTFail("Expected Wolf and Sheep")
        }
        XCTAssertEqual(wolfLabels.status(turn: winner.turnSeat, winner: winner.winnerSeat), "🏆 Ada wins!")
        // In the second game of a match, the players have changed sides.
        let swapped = wonWolf.merging(["wolfSeat": 1, "round": 2, "wins": [1, 0], "target": 3]) { $1 }
        guard case .wolfAndSheep(let second) = try TestSession.game("WolfAndSheep", swapped) else {
            return XCTFail("Expected Wolf and Sheep")
        }
        XCTAssertEqual(second.winnerSeat, 1)
        XCTAssertEqual(second.seat("Sheep"), 0)
        XCTAssertEqual(MatchFacts.lines(round: second.round, target: second.target, texts: .english), ["Game 2", "First to 3 wins"])
        XCTAssertEqual(MatchFacts.lines(round: 1, target: 1, texts: .english), [])

        let mancala: [String: Any] = ["bowls": Array(repeating: 4, count: 14), "currentTurn": 0, "winner": NSNull(), "isDraw": true]
        guard case .mancala(let mancalaGame) = try TestSession.game("Mancala", mancala) else {
            return XCTFail("Expected Mancala")
        }
        XCTAssertEqual(mancalaGame.bowls.count, 14)
        XCTAssertEqual(wolfLabels.status(turn: mancalaGame.currentTurn, winner: mancalaGame.winner, draw: mancalaGame.isDraw), "🤝 Game drawn")

        let morris: [String: Any] = ["board": Array(repeating: "None", count: 24), "phase": "Placing",
                                     "piecesToPlace": [9, 8], "currentTurn": 1, "winner": 0, "isDraw": false,
                                     "mustRemove": false, "quietMoves": 0, "round": 1, "wins": [0, 0], "draws": 0, "target": 1]
        guard case .nineMensMorris(let morrisGame) = try TestSession.game("NineMensMorris", morris) else {
            return XCTFail("Expected Nine Men's Morris")
        }
        XCTAssertEqual(morrisGame.piecesToPlace, [9, 8])
        XCTAssertEqual(wolfLabels.status(turn: morrisGame.currentTurn, winner: morrisGame.winner), "🏆 Ada wins!")
    }

    private func ticTacToe(_ changes: [String: Any] = [:]) throws -> TicTacToeTexts {
        var value: [String: Any] = [
            "round": 2, "board": ["X", "None", "O", "None", "X", "None", "None", "None", "None"], "currentTurn": "O",
            "winner": "None", "isDraw": false, "scores": [1, 0], "draws": 3, "target": 0,
        ]
        value.merge(changes) { $1 }
        guard case .ticTacToe(let game) = try TestSession.game("TicTacToe", value) else {
            throw XCTSkip("not Tic-tac-toe")
        }
        return TicTacToeTexts(game: game, state: try TestSession.state("TicTacToe", value), texts: .english)
    }

    func testTicTacToeStatusFactsAndTheMarkToPlay() throws {
        XCTAssertEqual(try ticTacToe().status, "⏳ Waiting for Ben (O)")
        XCTAssertEqual(try ticTacToe().facts, "Round 2 · Draws: 3")
        XCTAssertEqual(try ticTacToe(["target": 5]).facts, "Round 2 · Draws: 3 · First to 5 wins")
        XCTAssertEqual(try ticTacToe(["round": 1, "target": 1]).facts, "Draws: 3")
        XCTAssertEqual(try ticTacToe().acting, 1)
        XCTAssertEqual(try ticTacToe(["winner": "X"]).status, "🏆 Ada (X) wins round 2")
        XCTAssertNil(try ticTacToe(["winner": "X"]).acting)
        XCTAssertEqual(try ticTacToe(["isDraw": true]).status, "🤝 Round 2 is a draw")
    }

    private func backgammon(_ changes: [String: Any] = [:]) throws -> BackgammonTexts {
        var points = Array(repeating: 0, count: 24)
        points[0] = 2
        points[23] = -2
        var value: [String: Any] = [
            "matchLength": 3, "cubeEnabled": true, "gameNumber": 2, "scores": [1, 0], "points": points, "bar": [0, 1], "off": [0, 0],
            "pips": [48, 30], "phase": "Moving", "turn": 1, "dice": [6, 3], "diceLeft": [3], "openingRoll": NSNull(),
            "openingDice": [NSNull(), NSNull()], "rolls": 4, "played": [["from": 24, "to": 18]], "legalMoves": [], "canEndTurn": false,
            "lastTurn": NSNull(), "cubeValue": 1, "cubeOwner": NSNull(), "isCrawford": false, "canDouble": false, "result": NSNull(),
        ]
        value.merge(changes) { $1 }
        guard case .backgammon(let game) = try TestSession.game("Backgammon", value) else {
            throw XCTSkip("not Backgammon")
        }
        return BackgammonTexts(game: game, state: try TestSession.state("Backgammon", value), texts: .english)
    }

    func testBackgammonCheckersFromBlacksSideAndTheLastMove() throws {
        let game = try backgammon().game
        // White's first point (points[0]) is black's 24th; black's own first point is points[23].
        XCTAssertEqual(game.checkers(24)?.seat, 0)
        XCTAssertEqual(game.checkers(24)?.count, 2)
        XCTAssertEqual(game.checkers(1)?.seat, 1)
        XCTAssertNil(game.checkers(12))
        XCTAssertEqual(BackgammonState.toBlack(24, 0), 1)
        XCTAssertEqual(BackgammonState.toBlack(24, 1), 24)
        XCTAssertEqual(BackgammonState.toBlack(BackgammonState.bar, 0), BackgammonState.bar)
        XCTAssertEqual(game.lastMove?.seat, 1)
        XCTAssertEqual(game.lastMove?.move, BackgammonState.Move(from: 24, to: 18))
        XCTAssertEqual(game.actingSeat, 1)
    }

    func testBackgammonTextsAsAnObserverSeesThem() throws {
        XCTAssertEqual(try backgammon().status, "⏳ Waiting for Ben (Black): 6-3")
        XCTAssertEqual(try backgammon().facts, "Match to 3 points · Game 2")
        XCTAssertEqual(try backgammon(["phase": "Doubled", "cubeValue": 2]).status, "Ben doubles to 4. ⏳ Waiting for Ada")
        XCTAssertEqual(try backgammon(["phase": "Doubled"]).game.actingSeat, 0)
        let opening: [String: Any] = ["phase": "Opening", "dice": [], "openingDice": [4, NSNull()]]
        XCTAssertEqual(try backgammon(opening).status, "⏳ Waiting for Ben")
        XCTAssertEqual(try backgammon(opening).message, "Ada rolled 4")
        XCTAssertEqual(try backgammon(opening).game.actingSeat, 1)
        XCTAssertEqual(try backgammon(["phase": "Opening", "openingDice": [5, 5]]).message, "Both rolled 5: roll again")
        let won: [String: Any] = ["phase": "MatchOver", "scores": [3, 1], "result": ["seat": 0, "points": 2, "kind": "Gammon"]]
        XCTAssertEqual(try backgammon(won).status, "🏆 Ada wins the match 3–1!")
        XCTAssertEqual(try backgammon(won).message, "Ada wins a gammon: 2 points")
        let dropped: [String: Any] = ["phase": "GameOver", "result": ["seat": 1, "points": 1, "kind": "Dropped"]]
        XCTAssertEqual(try backgammon(dropped).message, "Ada dropped the double: Ben wins 1 point")
    }

    private func fiveDice(_ changes: [String: Any] = [:]) throws -> FiveDiceTexts {
        let player: (Int, Int) -> [String: Any] = { seat, total in
            ["seat": seat, "scores": [3] + Array(repeating: NSNull(), count: 12), "upperTotal": 3, "upperBonus": 0, "lowerTotal": 0,
             "fiveDiceBonus": 0, "total": total]
        }
        var value: [String: Any] = [
            "round": 4, "turn": 1, "dice": [2, 2, 5, 6, 1], "held": [true, true, false, false, false], "rollsLeft": 1, "rolls": 9,
            "possibleScores": Array(repeating: 4, count: 13), "players": [player(0, 40), player(1, 32)],
            "lastTurn": ["seat": 0, "category": "FullHouse", "points": 25, "bonus": false, "dice": [2, 2, 3, 3, 3]], "isOver": false, "winners": [],
        ]
        value.merge(changes) { $1 }
        guard case .fiveDice(let game) = try TestSession.game("FiveDice", value) else {
            throw XCTSkip("not FiveDice")
        }
        return FiveDiceTexts(game: game, state: try TestSession.state("FiveDice", value), texts: .english)
    }

    func testFiveDiceStatusLastTurnAndRound() throws {
        XCTAssertEqual(try fiveDice().status, "⏳ Waiting for Ben")
        XCTAssertEqual(try fiveDice().message, "Ada scored 25 in Full house")
        XCTAssertEqual(try fiveDice(["lastTurn": ["seat": 1, "category": "FiveDice", "points": 50, "bonus": true, "dice": [6, 6, 6, 6, 6]]]).message,
                       "Ben scored 50 in Five of a kind. 5 Dice bonus: +100!")
        XCTAssertEqual(try fiveDice().round, "Round 4 of 13")
        XCTAssertEqual(try fiveDice(["isOver": true, "winners": [0]]).status, "🏆 Ada wins with 40 points!")
        XCTAssertEqual(try fiveDice(["isOver": true, "winners": [0]]).round, "Final scores")
        XCTAssertEqual(FiveDiceTexts.boxes.count, 13)
        XCTAssertEqual(FiveDiceTexts.plus(35), "+35")
        XCTAssertEqual(FiveDiceTexts.plus(0), "–")
    }
}
