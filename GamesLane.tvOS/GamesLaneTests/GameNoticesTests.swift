import XCTest
@testable import GamesLane

final class GameNoticesTests: XCTestCase {
    private func ticTacToe(_ board: [String], winner: String = "None", round: Int = 1) throws -> (TvGame, SessionState) {
        let value: [String: Any] = ["round": round, "board": board, "currentTurn": "O", "winner": winner, "isDraw": false, "scores": [0, 0], "draws": 0]
        return (try TestSession.game("TicTacToe", value), try TestSession.state("TicTacToe", value))
    }

    private let empty = Array(repeating: "None", count: 9)

    func testNothingPlaysWhenTheTvOpensAGameUnderWay() throws {
        var notices = GameNotices()
        let (game, state) = try ticTacToe(["X"] + Array(repeating: "None", count: 8), winner: "X")
        XCTAssertEqual(notices.notice(game, state, .english), [])
    }

    func testANewMarkKnocksAndAWinIsCelebratedOnce() throws {
        var notices = GameNotices()
        let (start, state) = try ticTacToe(empty)
        _ = notices.notice(start, state, .english)
        let (marked, _) = try ticTacToe(["X"] + Array(repeating: "None", count: 8))
        XCTAssertEqual(notices.notice(marked, state, .english), [.sound(.checker)])
        let (won, _) = try ticTacToe(["X", "X", "X"] + Array(repeating: "None", count: 6), winner: "X")
        XCTAssertEqual(notices.notice(won, state, .english), [.sound(.checker), .celebrate])
        XCTAssertEqual(notices.notice(won, state, .english), [])
    }

    func testTheFirstUpdateAfterTheLobbyCounts() throws {
        var notices = GameNotices()
        notices.lobby()
        let value: [String: Any] = [
            "gameNumber": 1, "phase": "Playing", "players": [], "turn": 0, "currentThrow": NSNull(), "lastThrow": NSNull(), "throws": 0,
            "lastRoundWinner": NSNull(), "ranking": [], "joinRequests": [], "shuffles": 1,
        ]
        let game = try TestSession.game("RichManPoorMan", value)
        XCTAssertEqual(notices.notice(game, try TestSession.state("RichManPoorMan", value), .english), [.shuffle])
    }

    func testYanivCallsAndAssafGetTheirBanners() throws {
        var notices = GameNotices()
        var value: [String: Any] = [
            "end": "OneRound", "target": 0, "bonus": false, "roundNumber": 1, "phase": "Playing", "turn": 1, "caller": NSNull(), "lastTurns": [],
            "openTop": NSNull(), "openPile": 0, "closedPile": 30, "players": [], "lastTurn": NSNull(), "actions": 0, "lastResult": NSNull(),
            "winner": NSNull(), "shuffles": 1,
        ]
        _ = notices.notice(try TestSession.game("Yaniv", value), try TestSession.state("Yaniv", value), .english)
        value["caller"] = 0
        let state = try TestSession.state("Yaniv", value)
        XCTAssertEqual(notices.notice(try TestSession.game("Yaniv", value), state, .english),
                       [.banner(Banner(title: "Yaniv!", text: "Ada called Yaniv!", kind: .gold), sound: .yaniv)])
        value["phase"] = "RoundOver"
        value["lastResult"] = ["callerSeat": 0, "winnerSeat": 1, "assaf": true, "players": []]
        let effects = notices.notice(try TestSession.game("Yaniv", value), state, .english)
        XCTAssertEqual(effects.first, .banner(Banner(title: "Assaf!", text: "Ben has the lowest hand and wins round 1", kind: .assaf), sound: .assaf, after: 1.2))
        XCTAssertTrue(effects.contains(.celebrate))
    }

    func testHeartsBreakingGlassThenTheQueensDoom() throws {
        var notices = GameNotices()
        var value: [String: Any] = [
            "target": 100, "handNumber": 1, "phase": "Playing", "pass": "Left", "turn": 0, "heartsBroken": false,
            "trick": ["cards": [], "winnerSeat": NSNull()], "lastTrick": NSNull(), "players": [], "actions": 0, "lastResult": NSNull(),
            "winners": [], "shuffles": 1,
        ]
        let state = try TestSession.state("Hearts", value)
        _ = notices.notice(try TestSession.game("Hearts", value), state, .english)
        value["heartsBroken"] = true
        value["trick"] = ["cards": [["seat": 3, "card": "Q♠"]], "winnerSeat": NSNull()]
        XCTAssertEqual(notices.notice(try TestSession.game("Hearts", value), state, .english),
                       [.sound(.card), .sound(.glass), .sound(.doom, after: 0.7)])
    }

    func testSpitCountdownStartsOnceAndEndsWhenTheCardsTurnUp() throws {
        var notices = GameNotices()
        var value: [String: Any] = [
            "phase": "Ready", "deal": 1, "piles": [], "onePile": NSNull(), "players": [], "stuck": false,
            "countdowns": 0, "lastPlay": NSNull(), "actions": 0, "chooser": NSNull(), "lastDeal": NSNull(), "winner": NSNull(), "shuffles": 1,
        ]
        let state = try TestSession.state("Spit", value)
        _ = notices.notice(try TestSession.game("Spit", value), state, .english)
        value["phase"] = "Countdown"
        value["countdowns"] = 1
        XCTAssertEqual(notices.notice(try TestSession.game("Spit", value), state, .english), [.countdown(word: "Spit!")])
        XCTAssertEqual(notices.notice(try TestSession.game("Spit", value), state, .english), [])
        value["phase"] = "Playing"
        XCTAssertEqual(notices.notice(try TestSession.game("Spit", value), state, .english), [.countdownEnd])
    }

    func testSpeedCountdownSaysFlipAndAPlayMakesTheCardSound() throws {
        var notices = GameNotices()
        var value: [String: Any] = [
            "phase": "Ready", "piles": [], "sidePiles": [6, 6], "players": [], "stuck": false, "countdowns": 0,
            "flipAt": NSNull(), "lastPlay": NSNull(), "actions": 0, "winner": NSNull(), "shuffles": 1,
        ]
        let state = try TestSession.state("Speed", value)
        _ = notices.notice(try TestSession.game("Speed", value), state, .english)
        value["phase"] = "Countdown"
        value["countdowns"] = 1
        XCTAssertEqual(notices.notice(try TestSession.game("Speed", value), state, .english), [.countdown(word: "Flip!")])
        value["phase"] = "Playing"
        XCTAssertEqual(notices.notice(try TestSession.game("Speed", value), state, .english), [.countdownEnd])
        value["actions"] = 1
        XCTAssertEqual(notices.notice(try TestSession.game("Speed", value), state, .english), [.sound(.card)])
    }

    func testEveryGameTypeDecodesItsOwnState() throws {
        let data = try JSONSerialization.data(withJSONObject: TestSession.value("Unknown", [:]))
        XCTAssertNil(TvGame.decode("Unknown", from: data))
        XCTAssertNil(TvGame.decode("FiveDice", from: data))
    }

    func testCardFacesAndRoadsForFinalCard() {
        XCTAssertNotNil(CardShapes.road("S"))
        XCTAssertEqual(CardShapes.road("+4")?.parts.count, 2)
        XCTAssertEqual(CardShapes.road("STAR")?.parts.count, 1)
        XCTAssertEqual(CardShapes.road("CROWN")?.parts.count, 3)
        XCTAssertNil(CardShapes.road("JOKER"))
        // The crown's balls are arcs: each one's path spans its 8 units.
        let ball = SVGPath.path("M0 14a4 4 0 1 0 8 0a4 4 0 1 0 -8 0")
        XCTAssertEqual(ball.boundingRect.width, 8, accuracy: 0.01)
        XCTAssertEqual(ball.boundingRect.height, 8, accuracy: 0.01)
    }

    func testTheGamesOwnSoundsAreBuilt() {
        for sound: GameSounds.Sound in [.checker, .dice, .finished, .yaniv, .assaf, .protect, .caught, .glass, .doom, .beep(4), .burst] {
            let samples = GameSounds.samples(sound)
            XCTAssertGreaterThan(samples.map(abs).max() ?? 0, 0.001, "\(sound)")
        }
        XCTAssertEqual(Double(GameSounds.samples(.doom).count), (1.25 + 1.8 + 0.02) * SoundSynth.sampleRate, accuracy: 2)
    }
}
