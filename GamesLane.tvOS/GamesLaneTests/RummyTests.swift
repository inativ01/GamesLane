import XCTest
@testable import GamesLane

final class RummyTextsTests: XCTestCase {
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

    private func game(_ changes: [String: Any] = [:]) throws -> RummyState {
        var value: [String: Any] = [
            "style": "Tile", "opening": 30, "target": 100, "turnSeconds": 120, "roundNumber": 1, "phase": "Playing", "turn": 1,
            "hasDrawn": false, "tookDiscard": NSNull(),
            "table": [["cards": ["10♥#1", "J♥#1", "Q♥#1"], "valid": true], ["cards": ["5♣#2"], "valid": false]],
            "changed": false, "canUndo": false, "played": [], "draftValue": 0, "lastPlayed": ["10♥#1", "J♥#1", "Q♥#1"],
            "deck": 75, "discard": NSNull(), "discardCount": 0, "players": [
                ["seat": 0, "cardCount": 11, "opened": true, "score": 0],
                ["seat": 1, "cardCount": 14, "opened": false, "score": 0],
            ],
            "lastAction": ["seat": 0, "kind": "Played", "cards": 3, "discard": NSNull()], "actions": 2,
            "turnEndsAt": "2026-11-30T12:02:00.1234567+00:00", "lastResult": NSNull(), "winners": [],
        ]
        value.merge(changes) { $1 }
        return try SignalRProtocol.decode(RummyState.self, from: value)
    }

    private func texts(_ game: RummyState) throws -> RummyTexts {
        RummyTexts(game: game, state: try session(), texts: .english)
    }

    func testTheStateDecodesWithItsTimerAndOneRoundGames() throws {
        let state = try game()
        XCTAssertEqual(state.table.map(\.valid), [true, false])
        XCTAssertEqual(state.player(1)?.opened, false)
        XCTAssertFalse(state.isClassic)
        XCTAssertEqual(state.turnEndsAt, ISO8601DateFormatter().date(from: "2026-11-30T12:02:00Z"))
        XCTAssertNil(try game(["turnEndsAt": NSNull(), "lastAction": NSNull()]).turnEndsAt)
        XCTAssertEqual(try texts(game()).round, "Round 1 · To 100 points")
        XCTAssertEqual(try texts(game(["target": NSNull()])).round, "Round 1 · One round")
        XCTAssertEqual(RummyState.face("7♥#2"), "7♥")
        XCTAssertEqual(RummyState.face("JOKER#1"), "JOKER")
    }

    func testStatusAndMessageAsAnObserverSeesThem() throws {
        XCTAssertEqual(try texts(game()).status, "⏳ Waiting for Ben")
        XCTAssertEqual(try texts(game()).message, "Ada played 3 cards")
        XCTAssertEqual(try texts(game(["changed": true, "played": ["5♣#2"]])).message, "Ben is changing the table…")
        XCTAssertEqual(try texts(game(["lastAction": ["seat": 0, "kind": "TimedOut", "cards": 3, "discard": NSNull(), "drawn": 0]])).message,
                       "Ada's time ran out: they played 3 cards")
        XCTAssertEqual(try texts(game(["lastAction": ["seat": 0, "kind": "TimedOut", "cards": 0, "discard": NSNull(), "drawn": 1]])).message,
                       "Ada's time ran out: they drew a card")
        XCTAssertEqual(try texts(game(["phase": "RoundOver"])).status, "🏁 Round 1 is over")
        XCTAssertNil(try texts(game(["phase": "RoundOver"])).message)
        XCTAssertEqual(try texts(game(["phase": "GameOver", "winners": [0]])).status, "🏆 Ada wins!")
    }

    func testClassicDrawsAndDiscards() throws {
        let classic: [String: Any] = ["style": "Classic", "discard": "9♦#1", "discardCount": 4]
        XCTAssertTrue(try game(classic).isClassic)
        XCTAssertEqual(try texts(game(classic.merging(["hasDrawn": true]) { $1 })).message, "Ben drew a card")
        XCTAssertEqual(try texts(game(classic.merging(["hasDrawn": true, "tookDiscard": "9♦#1"]) { $1 })).message,
                       "Ben took 9♦ from the discard pile")
        let discarded: [String: Any] = ["seat": 0, "kind": "Discarded", "cards": 3, "discard": "JOKER#1"]
        XCTAssertEqual(try texts(game(classic.merging(["lastAction": discarded]) { $1 })).message, "Ada played 3 cards and discarded Joker")
        let timedOut: [String: Any] = ["seat": 0, "kind": "TimedOut", "cards": 0, "discard": "2♣#1"]
        XCTAssertEqual(try texts(game(classic.merging(["lastAction": timedOut]) { $1 })).message, "Ada's time ran out: they discarded 2♣")
        let kept: [String: Any] = ["seat": 0, "kind": "TimedOut", "cards": 3, "discard": "K♠#1", "drawn": 0]
        XCTAssertEqual(try texts(game(classic.merging(["lastAction": kept]) { $1 })).message,
                       "Ada's time ran out: they played 3 cards and discarded K♠")
    }

    func testInfoTimerMarkedCardsAndPoints() throws {
        XCTAssertEqual(try texts(game(["draftValue": 12])).info, "Deck: 75 · First play: 12 of 30 points")
        XCTAssertEqual(try texts(game(["turn": 0])).info, "Deck: 75")
        let rummy = try texts(game())
        let ends = try XCTUnwrap(rummy.game.turnEndsAt)
        XCTAssertEqual(rummy.secondsLeft(at: ends.addingTimeInterval(-61.5)), 62)
        XCTAssertEqual(rummy.secondsLeft(at: ends.addingTimeInterval(5)), 0)
        XCTAssertEqual(RummyTexts.clock(62), "⏱ 1:02")
        let paused = try texts(game(["turnEndsAt": NSNull(), "turnPausedSeconds": 75]))
        XCTAssertTrue(paused.isPaused)
        XCTAssertEqual(paused.secondsLeft(at: .now), 75)
        XCTAssertEqual(RummyTexts.clock(75, paused: true), "⏸ 1:15")
        XCTAssertEqual(rummy.marked, ["10♥#1", "J♥#1", "Q♥#1"])
        XCTAssertEqual(try texts(game(["changed": true, "played": ["5♣#2"]])).marked, ["5♣#2"])
        XCTAssertEqual(try texts(game(["changed": true])).marked, [])
        XCTAssertEqual(try texts(game(["hasDrawn": true])).marked, [])
        XCTAssertEqual(try texts(game(["phase": "RoundOver", "hasDrawn": true])).marked, ["10♥#1", "J♥#1", "Q♥#1"])
        XCTAssertEqual(try texts(game(["lastAction": ["seat": 1, "kind": "Drew", "cards": 1, "discard": NSNull()]])).marked, [])
        XCTAssertEqual(try texts(game(["lastAction": ["seat": 1, "kind": "Discarded", "cards": 0, "discard": "K♠#1"]])).marked, [])
        let player = RummyState.ResultPlayer(seat: 1, cards: ["JOKER#1"], penalty: 30, points: -30, score: -30)
        XCTAssertEqual(rummy.points(player), "-30 · -30 points")
        let winner = RummyState.ResultPlayer(seat: 0, cards: [], penalty: 0, points: 30, score: 30)
        XCTAssertEqual(rummy.points(winner), "+30 · 30 points")
    }

    func testTileRummyAndClassicRummyShowTheSameScreen() throws {
        let classic: [String: Any] = ["style": "Classic", "opening": 0, "target": 100, "turnSeconds": 0, "roundNumber": 1,
            "phase": "Playing", "turn": 0, "hasDrawn": false, "tookDiscard": NSNull(), "table": [], "changed": false, "canUndo": false,
            "played": [], "draftValue": 0, "lastPlayed": [], "deck": 30, "discard": "9♦#1", "discardCount": 1,
            "players": [["seat": 0, "cardCount": 10, "opened": false, "score": 0]], "lastAction": NSNull(), "actions": 1,
            "turnEndsAt": NSNull(), "lastResult": NSNull(), "winners": []]
        for gameType in ["TileRummy", "ClassicRummy"] {
            guard case .rummy = try TestSession.game(gameType, classic) else {
                return XCTFail("\(gameType) is not shown as Rummy")
            }
        }
        XCTAssertEqual(Games.names["TileRummy"], "Tile Rummy")
        XCTAssertEqual(Games.pictures["ClassicRummy"], "classic-rummy")
    }

    func testTilesShowNumbersAndLieSideBySide() throws {
        XCTAssertEqual(try game().piece, .card)
        XCTAssertEqual(try game(["tiles": false]).piece, .card)
        XCTAssertEqual(try game(["tiles": true]).piece, .tile)
        XCTAssertEqual(try game().shown(tiles: true).piece, .tile)
        XCTAssertEqual(["A♥", "10♥", "J♥", "Q♥", "K♥"].map { RummyPiece.rank($0, numbers: true) }, ["1", "10", "11", "12", "13"])
        XCTAssertEqual(["A♥", "10♥", "J♥", "Q♥", "K♥"].map { RummyPiece.rank($0, numbers: false) }, ["A", "10", "J", "Q", "K"])
        XCTAssertTrue(try game(["tiles": true]).numbers)
        XCTAssertFalse(try game(["tiles": true, "values": "Classic"]).numbers)
        let letters: [String: Any] = ["seat": 0, "kind": "Discarded", "cards": 0, "discard": "K♠#1"]
        XCTAssertEqual(try texts(game(["tiles": true, "values": "Classic", "lastAction": letters])).message, "Ada discarded K♠")
        let discarded: [String: Any] = ["seat": 0, "kind": "Discarded", "cards": 0, "discard": "K♠#1"]
        XCTAssertEqual(try texts(game(["tiles": true, "lastAction": discarded])).message, "Ada discarded 13♠")
        XCTAssertEqual(try texts(game(["tiles": true])).message, "Ada played 3 tiles")
        XCTAssertEqual(try texts(game(["tiles": true, "lastAction": ["seat": 0, "kind": "TimedOut", "cards": 1, "discard": "K♠#1"]])).message,
                       "Ada's time ran out: they played 1 tile and discarded 13♠")
        let hebrew = Texts(code: "he", table: ["{name} drew a card": "קלף", "Tiles: {name} drew a card": "אבן", "Lowest cards": "מעט"])
        let drew: [String: Any] = ["seat": 0, "kind": "Drew", "cards": 1, "discard": NSNull()]
        let rummy = RummyTexts(game: try game(["tiles": true, "lastAction": drew]), state: try session(), texts: hebrew)
        XCTAssertEqual(rummy.message, "אבן")
        XCTAssertEqual(rummy.words("Lowest cards"), "מעט")
        XCTAssertEqual(RummyTexts(game: try game(["lastAction": drew]), state: try session(), texts: hebrew).message, "קלף")
        // A set of 3 tiles at 100: 1.7 + 2 * 1.8 = 5.3 card sizes, and its padding.
        XCTAssertEqual(RummyTexts.tableHeight([3], piece: .tile, piles: false, size: 100, width: 557), 2.3 * 100 + 26, accuracy: 0.01)
        XCTAssertEqual(RummyTexts.tableCardSize([3], piece: .tile, in: CGSize(width: 557, height: 1000)), 100)
    }

    func testTableCardsShrinkUntilTheSetsFit() {
        XCTAssertEqual(RummyTexts.tableCardSize([], in: CGSize(width: 1700, height: 400)), RummyTexts.largestCardSize)
        // One row of two sets: at 96 it is just over 400 high.
        XCTAssertEqual(RummyTexts.tableCardSize([3, 4], in: CGSize(width: 1700, height: 400)), 95)
        // Six sets of 13: at 40 two fit a row and three rows are too high; at 39 three fit a row, in two rows.
        XCTAssertEqual(RummyTexts.tableCardSize(Array(repeating: 13, count: 6), in: CGSize(width: 1700, height: 400)), 39)
        XCTAssertEqual(RummyTexts.tableCardSize([13], in: CGSize(width: 100, height: 100)), RummyTexts.smallestCardSize)
    }

    func testTableHeightCountsTheSetsRowsAndTheClassicPiles() {
        XCTAssertEqual(RummyTexts.tableHeight([], piles: false, size: 95, width: 1700), 0)
        XCTAssertEqual(RummyTexts.tableHeight([3, 4], piles: false, size: 95, width: 1700), 3.9 * 95 + 26, accuracy: 0.01)
        XCTAssertEqual(RummyTexts.tableHeight([3, 4], piles: true, size: 95, width: 1700),
                       2 * 3.9 * 95 + 26 + RummyTexts.pilesExtra, accuracy: 0.01)
        XCTAssertEqual(RummyTexts.tableHeight([13, 13], piles: false, size: 39, width: 600), 2 * (3.9 * 39 + 26) + 13, accuracy: 0.01)
    }
}
