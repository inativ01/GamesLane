import XCTest
@testable import GamesLane

final class GameNoticesTests: XCTestCase {
    private func ticTacToe(_ board: [String], winner: String = "None", round: Int = 1) throws -> (TvGame, SessionState) {
        let value: [String: Any] = ["round": round, "board": board, "currentTurn": "O", "winner": winner, "isDraw": false, "scores": [0, 0], "draws": 0, "target": 0]
        return (try TestSession.game("TicTacToe", value), try TestSession.state("TicTacToe", value))
    }

    private let empty = Array(repeating: "None", count: 9)

    func testNothingPlaysWhenTheTvOpensAGameUnderWay() throws {
        var notices = GameNotices()
        let (game, state) = try ticTacToe(["X"] + Array(repeating: "None", count: 8), winner: "X")
        XCTAssertEqual(notices.notice(game, state, .english), [])
    }

    func testBoardGameMovesKnockAndMancalaSeedsPatterButNotWhenANewGameIsLaidOut() throws {
        func wolf(_ board: [String], round: Int = 1) throws -> (TvGame, SessionState) {
            let value: [String: Any] = ["board": board, "currentTurn": "Wolf", "winner": NSNull(), "wolfSeat": 0, "round": round, "wins": [0, 0], "target": 3]
            return (try TestSession.game("WolfAndSheep", value), try TestSession.state("WolfAndSheep", value))
        }
        var notices = GameNotices()
        let (start, state) = try wolf(["Sheep", "None"])
        XCTAssertEqual(notices.notice(start, state, .english), [])
        let (moved, _) = try wolf(["None", "Sheep"])
        XCTAssertEqual(notices.notice(moved, state, .english), [.sound(.checker)])
        let (nextGame, nextState) = try wolf(["Sheep", "None"], round: 2)
        XCTAssertEqual(notices.notice(nextGame, nextState, .english), [])

        func mancala(_ bowls: [Int]) throws -> (TvGame, SessionState) {
            let value: [String: Any] = ["bowls": bowls, "currentTurn": 0, "winner": NSNull(), "isDraw": false]
            return (try TestSession.game("Mancala", value), try TestSession.state("Mancala", value))
        }
        var sowing = GameNotices()
        let (pits, pitsState) = try mancala([4, 4, 4, 4, 4, 4, 0, 4, 4, 4, 4, 4, 4, 0])
        _ = sowing.notice(pits, pitsState, .english)
        let (sown, _) = try mancala([0, 5, 5, 5, 5, 4, 0, 4, 4, 4, 4, 4, 4, 0])
        XCTAssertEqual(sowing.notice(sown, pitsState, .english), [.sound(.seeds)])
    }

    func testANewMarkKnocks() throws {
        var notices = GameNotices()
        let (start, state) = try ticTacToe(empty)
        _ = notices.notice(start, state, .english)
        let (marked, _) = try ticTacToe(["X"] + Array(repeating: "None", count: 8))
        XCTAssertEqual(notices.notice(marked, state, .english), [.sound(.checker)])
        XCTAssertEqual(notices.notice(marked, state, .english), [])
    }

    private func moment(_ key: String, _ text: String, seats: [Int] = [], values: [String: Int] = [:], everyone: Any = NSNull()) -> [String: Any] {
        ["key": key, "text": text, "youText": NSNull(), "seats": seats, "values": values, "cheered": seats, "disappointed": [], "everyone": everyone]
    }

    func testMomentsShowTheirBannersOnceOneAfterTheOtherWithTheSoundEveryoneHears() throws {
        var notices = GameNotices()
        let (game, start) = try ticTacToe(empty)
        _ = notices.notice(game, start, .english)
        let moments = [moment("round-1", "{name} wins the round", seats: [0]), moment("heist-1", "🔓 The vault opens", everyone: "Fanfare"),
                       moment("down", "{name} goes down to {n} cards", seats: [1], values: ["n": 5])]
        let state = try TestSession.state("TicTacToe", [:], session: ["moments": moments])
        XCTAssertEqual(notices.notice(game, state, .english), [
            .banner(Banner(title: "Ada wins the round", kind: .small), sound: nil, after: 0),
            .banner(Banner(title: "🔓 The vault opens", kind: .small), sound: .fanfare, after: GameNotices.momentSpacing),
            .banner(Banner(title: "Ben goes down to 5 cards", kind: .small), sound: nil, after: 2 * GameNotices.momentSpacing),
        ])
        XCTAssertEqual(notices.notice(game, state, .english), [])
    }

    func testMomentsAndResultsAlreadyThereWhenTheTvOpensAreNotShown() throws {
        var notices = GameNotices()
        let (game, _) = try ticTacToe(empty)
        let result: [String: Any] = ["places": [["place": 1, "seats": [0], "score": 3], ["place": 2, "seats": [1], "score": 1]], "crewWon": NSNull()]
        let state = try TestSession.state("TicTacToe", [:], session: ["moments": [moment("round-1", "{name} wins the round", seats: [0])], "result": result])
        XCTAssertEqual(notices.notice(game, state, .english), [])
        XCTAssertEqual(notices.notice(game, state, .english), [])
    }

    func testAResultCelebratesOnceTheCrewsFailureSoundsSadAndADrawIsQuiet() throws {
        let (game, start) = try ticTacToe(empty)
        func celebration(_ result: [String: Any]) throws -> [[GameEffect]] {
            var notices = GameNotices()
            _ = notices.notice(game, start, .english)
            let state = try TestSession.state("TicTacToe", [:], session: ["result": result])
            return [notices.notice(game, state, .english), notices.notice(game, state, .english)]
        }
        let won: [String: Any] = ["places": [["place": 1, "seats": [1], "score": 3], ["place": 2, "seats": [0], "score": 1]], "crewWon": NSNull()]
        XCTAssertEqual(try celebration(won), [[.celebrate], []])
        XCTAssertEqual(try celebration(["places": [], "crewWon": true]), [[.celebrate], []])
        XCTAssertEqual(try celebration(["places": [], "crewWon": false]), [[.sound(.defeat)], []])
        let drawn: [String: Any] = ["places": [["place": 1, "seats": [0], "score": 0], ["place": 1, "seats": [1], "score": 0]], "crewWon": NSNull()]
        XCTAssertEqual(try celebration(drawn), [[], []])
    }

    func testTheResultsScreenTitlesTheWinnersTheCrewOrADraw() throws {
        let state = try TestSession.state("Hearts", [:], names: ["Ada", "Ben", "Cy"])
        func title(_ places: [GameResult.Place], crewWon: Bool? = nil) -> String {
            ResultsView.title(GameResult(places: places, crewWon: crewWon), state, .english)
        }
        XCTAssertEqual(title([.init(place: 1, seats: [2], score: 20), .init(place: 2, seats: [0], score: 50)]), "🏆 Cy wins!")
        XCTAssertEqual(title([.init(place: 1, seats: [0, 2], score: 300), .init(place: 2, seats: [1], score: 100)]), "🏆 Ada and Cy win the game!")
        XCTAssertEqual(title([.init(place: 1, seats: [0], score: nil), .init(place: 1, seats: [1], score: nil)]), "🤝 Game drawn")
        XCTAssertEqual(title([], crewWon: true), "🏆 The crew wins!")
        XCTAssertEqual(title([], crewWon: false), "🚨 The alarm went off")
        XCTAssertEqual(ResultsView.medal(2), "🥈")
        XCTAssertEqual(ResultsView.medal(4), "#4")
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

    func testYanivCallsGetTheirBanner() throws {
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
            "slap": true, "firstOut": NSNull(), "claims": [NSNull(), NSNull()],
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
            "flipAt": NSNull(), "lastPlay": NSNull(), "actions": 0, "winner": NSNull(), "shuffles": 1, "round": 1, "wins": [0, 0], "target": 1,
            "byPoints": false, "gained": 0,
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
        for sound: GameSounds.Sound in [.checker, .seeds, .dice, .fanfare, .victory, .defeat, .ohoh, .yaniv, .protect, .caught, .glass, .doom, .beep(4), .burst] {
            let samples = GameSounds.samples(sound)
            XCTAssertGreaterThan(samples.map(abs).max() ?? 0, 0.001, "\(sound)")
        }
        XCTAssertEqual(Double(GameSounds.samples(.doom).count), (1.25 + 1.8 + 0.02) * SoundSynth.sampleRate, accuracy: 2)
    }
}
