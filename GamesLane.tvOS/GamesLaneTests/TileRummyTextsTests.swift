import XCTest
@testable import GamesLane

final class TileRummyTextsTests: XCTestCase {
    private func session() throws -> SessionState {
        let value: [String: Any] = [
            "sessionId": "ABC234", "gameType": "TileRummy", "phase": "Playing", "minSeats": 2, "maxSeats": 4,
            "seats": [seat("p1", "Ada"), seat("p2", "Ben"), NSNull(), NSNull()],
            "gameNumber": 1, "isPublic": false, "hostPlayerId": NSNull(), "notice": NSNull(), "observerCount": 1,
        ]
        return try SignalRProtocol.decode(SessionState.self, from: value)
    }

    private func seat(_ playerId: String, _ name: String) -> [String: Any] {
        ["playerId": playerId, "name": name, "icon": "🦊", "status": "Present"]
    }

    private func game(_ changes: [String: Any] = [:]) throws -> TileRummyState {
        var value: [String: Any] = [
            "opening": 30, "target": 100, "turnSeconds": 120, "roundNumber": 1, "phase": "Playing", "turn": 1,
            "table": [["tiles": ["R10-1", "R11-1", "R12-1"], "valid": true], ["tiles": ["K5-1"], "valid": false]],
            "changed": false, "canUndo": false, "played": [], "draftValue": 0, "lastPlayed": ["R10-1", "R11-1", "R12-1"],
            "pool": 75, "players": [
                ["seat": 0, "tileCount": 11, "opened": true, "score": 0],
                ["seat": 1, "tileCount": 14, "opened": false, "score": 0],
            ],
            "lastAction": ["seat": 0, "kind": "Played", "tiles": 3], "actions": 2,
            "turnEndsAt": "2026-11-30T12:02:00.1234567+00:00", "lastResult": NSNull(), "winners": [],
        ]
        value.merge(changes) { $1 }
        return try SignalRProtocol.decode(TileRummyState.self, from: value)
    }

    private func texts(_ game: TileRummyState) throws -> TileRummyTexts {
        TileRummyTexts(game: game, state: try session(), texts: .english)
    }

    func testTheStateDecodesWithItsTimer() throws {
        let state = try game()
        XCTAssertEqual(state.table.map(\.valid), [true, false])
        XCTAssertEqual(state.player(1)?.opened, false)
        XCTAssertEqual(state.turnEndsAt, ISO8601DateFormatter().date(from: "2026-11-30T12:02:00Z"))
        XCTAssertNil(try game(["turnEndsAt": NSNull(), "lastAction": NSNull()]).turnEndsAt)
    }

    func testStatusAndMessageAsAnObserverSeesThem() throws {
        XCTAssertEqual(try texts(game()).status, "⏳ Waiting for Ben")
        XCTAssertEqual(try texts(game()).message, "Ada played 3 tiles.")
        XCTAssertEqual(try texts(game(["changed": true, "played": ["K5-1"]])).message, "Ben is changing the table…")
        XCTAssertEqual(try texts(game(["lastAction": ["seat": 0, "kind": "TimedOut", "tiles": 3]])).message,
                       "Ada's time ran out: they drew 3 tiles.")
        XCTAssertEqual(try texts(game(["phase": "RoundOver"])).status, "🏁 Round 1 is over.")
        XCTAssertNil(try texts(game(["phase": "RoundOver"])).message)
        XCTAssertEqual(try texts(game(["phase": "GameOver", "winners": [0]])).status, "🏆 Ada wins!")
    }

    func testInfoTimerAndMarkedTiles() throws {
        XCTAssertEqual(try texts(game(["draftValue": 12])).info, "Pool: 75 · First play: 12 of 30 points")
        XCTAssertEqual(try texts(game(["turn": 0])).info, "Pool: 75")
        let rummy = try texts(game())
        let ends = try XCTUnwrap(rummy.game.turnEndsAt)
        XCTAssertEqual(rummy.secondsLeft(at: ends.addingTimeInterval(-61.5)), 62)
        XCTAssertEqual(rummy.secondsLeft(at: ends.addingTimeInterval(5)), 0)
        XCTAssertEqual(TileRummyTexts.clock(62), "⏱ 1:02")
        XCTAssertEqual(rummy.marked, ["R10-1", "R11-1", "R12-1"])
        XCTAssertEqual(try texts(game(["changed": true, "played": ["K5-1"]])).marked, ["K5-1"])
    }

    func testTileFacesAndResultPoints() throws {
        XCTAssertEqual(RummyTileFace("R12-2"), RummyTileFace(number: 12, color: "R"))
        XCTAssertTrue(RummyTileFace("J-1").isJoker)
        let player = TileRummyState.ResultPlayer(seat: 1, tiles: ["J-1"], penalty: 30, points: -30, score: -30)
        XCTAssertEqual(try texts(game()).points(player), "-30 · -30 points")
        let winner = TileRummyState.ResultPlayer(seat: 0, tiles: [], penalty: 0, points: 30, score: 30)
        XCTAssertEqual(try texts(game()).points(winner), "+30 · 30 points")
    }
}
