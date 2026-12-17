import XCTest
@testable import GamesLane

final class CardGamesTests: XCTestCase {
    func testCanastaUsesRedAndBlackSuitColors() {
        XCTAssertEqual(CardView.twoColorSuit("♥"), CardView.twoColorSuit("♦"))
        XCTAssertEqual(CardView.twoColorSuit("♣"), CardView.twoColorSuit("♠"))
        XCTAssertNotEqual(CardView.twoColorSuit("♥"), CardView.twoColorSuit("♠"))
    }

    func testCanastaPublicStateAndObserverStatus() throws {
        let value: [String: Any] = [
            "players": 4, "target": 5000, "roundNumber": 2, "phase": "Playing", "dealer": 0, "turn": 1,
            "deck": 57, "discard": "JOKER#1", "discardCount": 4, "discardFrozen": true,
            "playersState": [["seat": 0, "team": 0, "cardCount": 8], ["seat": 1, "team": 1, "cardCount": 10]],
            "teams": [["team": 0, "seats": [0, 2], "score": 200, "hasMelded": true, "redThrees": ["3♦#1"],
                       "melds": [["rank": 7, "cards": ["7♥#1", "7♥#2", "JOKER#1"], "isCanasta": false, "isNatural": false]]],
                      ["team": 1, "seats": [1, 3], "score": 0, "hasMelded": false, "redThrees": [], "melds": []]],
            "actions": 2, "lastResult": NSNull(), "winners": [],
        ]
        guard case .canasta(let game) = try TestSession.game("Canasta", value, names: ["Ada", "Ben", "Cleo", "Dan"]) else {
            return XCTFail("Expected Canasta")
        }
        let labels = CanastaTexts(game: game, state: try TestSession.state("Canasta", value, names: ["Ada", "Ben", "Cleo", "Dan"]),
                                  texts: .english)
        XCTAssertEqual(labels.status, "⏳ Waiting for Ben")
        XCTAssertEqual(labels.headLines(game.teams[0]), [
            .init(seat: 0, end: .team("Team 1")), .init(seat: 2, end: .score("200 points")),
        ])
        var twoPlayers = value
        twoPlayers["players"] = 2
        twoPlayers["teams"] = [["team": 0, "seats": [0], "score": 90, "hasMelded": false, "redThrees": [], "melds": []],
                               ["team": 1, "seats": [1], "score": 0, "hasMelded": false, "redThrees": [], "melds": []]]
        guard case .canasta(let twoGame) = try TestSession.game("Canasta", twoPlayers) else {
            return XCTFail("Expected Canasta")
        }
        XCTAssertEqual(CanastaTexts(game: twoGame, state: labels.state, texts: .english).headLines(twoGame.teams[0]),
                       [.init(seat: 0, end: .score("90 points"))])
        var taking = value
        taking["takingDiscardSeat"] = 1
        guard case .canasta(let takingGame) = try TestSession.game("Canasta", taking) else {
            return XCTFail("Expected Canasta")
        }
        XCTAssertEqual(CanastaTexts(game: takingGame, state: labels.state, texts: .english).status,
                       "⏳ Ben is taking the discard pile")
        XCTAssertNil(game.takingDiscardSeat)
        XCTAssertTrue(game.discardFrozen)
        XCTAssertEqual(game.teams[0].melds[0].cards.map(RummyState.face), ["7♥", "7♥", "JOKER"])
        XCTAssertEqual(game.playersState[0].cardCount, 8)
        XCTAssertEqual(game.teams[0].redThrees.map(RummyState.face), ["3♦"])

        var over = value
        over["phase"] = "RoundOver"
        over["lastResult"] = ["round": 2, "outSeat": 0, "concealed": true, "points": [300, -20],
                              "scores": [500, -20], "cardsLeft": [0, 10]]
        guard case .canasta(let round) = try TestSession.game("Canasta", over) else {
            return XCTFail("Expected Canasta")
        }
        XCTAssertEqual(round.lastResult?.points, [300, -20])
        XCTAssertEqual(CanastaTexts(game: round, state: labels.state, texts: .english).status, "🏁 Round 2 is over")
        let roundLabels = CanastaTexts(game: round, state: labels.state, texts: .english)
        XCTAssertNil(labels.shownResult)
        XCTAssertEqual(roundLabels.resultTags(round.teams[0]), ["Concealed out: 200 bonus points"])
        XCTAssertEqual(roundLabels.resultTags(round.teams[1]), [])
        XCTAssertEqual(roundLabels.resultPoints(round.teams[0]), "+300 · 500 points")
        XCTAssertEqual(roundLabels.resultPoints(round.teams[1]), "-20 · -20 points")
        over["phase"] = "GameOver"
        over["winners"] = [0, 2]
        guard case .canasta(let finished) = try TestSession.game("Canasta", over) else {
            return XCTFail("Expected Canasta")
        }
        XCTAssertEqual(CanastaTexts(game: finished, state: labels.state, texts: .english).status, "🏆 Ada's team wins!")
        XCTAssertEqual(CanastaTexts(game: finished, state: labels.state, texts: .english).resultTags(finished.teams[0]),
                       ["Concealed out: 200 bonus points", "🏆 Winner"])
        var nextRound = over
        nextRound["phase"] = "Playing"
        nextRound["roundNumber"] = 3
        guard case .canasta(let playing) = try TestSession.game("Canasta", nextRound) else {
            return XCTFail("Expected Canasta")
        }
        XCTAssertNil(CanastaTexts(game: playing, state: labels.state, texts: .english).shownResult)
        XCTAssertEqual(labels.rank(12), "Q")
        XCTAssertEqual(labels.rank(2), "Wild cards")
    }

    func testCanastaTeamShowsRedThreesFirstThenCanastasAsPilesThenMeldsByCount() throws {
        let sevens = ["7♣#1", "7♥#1", "7♠#1", "7♦#1", "7♣#2", "7♥#2", "7♠#2"]
        let value: [String: Any] = [
            "players": 2, "target": 5000, "roundNumber": 1, "phase": "Playing", "dealer": 1, "turn": 0,
            "deck": 40, "discard": "9♣#2", "discardCount": 3, "discardFrozen": false,
            "playersState": [["seat": 0, "team": 0, "cardCount": 5], ["seat": 1, "team": 1, "cardCount": 9]],
            "teams": [["team": 0, "seats": [0], "score": 0, "hasMelded": true, "redThrees": ["3♦#1"], "melds": [
                ["rank": 9, "cards": ["9♣#1", "9♥#1", "9♠#1"], "isCanasta": false, "isNatural": true],
                ["rank": 13, "cards": ["K♣#1", "JOKER#1", "K♥#1", "K♣#2", "K♠#2", "K♦#1", "K♠#1"], "isCanasta": true, "isNatural": false],
                ["rank": 8, "cards": ["8♣#1", "8♠#1", "8♦#1", "2♣#1", "8♣#2"], "isCanasta": false, "isNatural": false],
                ["rank": 7, "cards": sevens, "isCanasta": true, "isNatural": true],
            ]], ["team": 1, "seats": [1], "score": 0, "hasMelded": false, "redThrees": [], "melds": []]],
            "actions": 4, "lastResult": NSNull(), "winners": [],
        ]
        guard case .canasta(let game) = try TestSession.game("Canasta", value, names: ["Ada", "Ben"]) else {
            return XCTFail("Expected Canasta")
        }
        let labels = CanastaTexts(game: game, state: try TestSession.state("Canasta", value, names: ["Ada", "Ben"]), texts: .english)
        let items = labels.items(game.teams[0])

        XCTAssertEqual(items.map(\.label), ["Red 3's", nil, nil, nil, nil])
        XCTAssertEqual(items[1], CanastaTexts.MeldItem(label: nil, cards: ["K♣#1"], stacked: true, note: "×7"))
        XCTAssertEqual(items[2], CanastaTexts.MeldItem(label: nil, cards: ["7♥#1"], stacked: true, note: "×7"))
        XCTAssertEqual(items[3].note, "×5")
        XCTAssertEqual(items[4].note, "×3")
        XCTAssertEqual(labels.items(game.teams[1]), [])
        XCTAssertEqual(labels.cardCount(1), 9)

        let roomy = CanastaTexts.meldCardSize([items], in: CGSize(width: 1200, height: 900), largest: 52)
        let tight = CanastaTexts.meldCardSize([items], in: CGSize(width: 1200, height: 250), largest: 52)
        XCTAssertEqual(roomy, 52)
        XCTAssertLessThan(tight, roomy)
        XCTAssertEqual(CanastaTexts.meldCardSize([items], in: CGSize(width: 100, height: 2000), largest: 52), CanastaTexts.smallestMeldCardSize)
        XCTAssertEqual(CanastaTexts.meldsHeight([], size: 40, width: 600), 1.4 * CanastaTexts.meldFontSize)
    }

    func testCanastaColumnsAreAFifthForThePilesAndTwoFifthsForEachTeam() {
        let widths = CanastaTexts.columnWidths(1000 + 2 * CanastaTexts.columnSpacing)
        XCTAssertEqual(widths.piles, 200, accuracy: 0.001)
        XCTAssertEqual(widths.team, 400, accuracy: 0.001)
        XCTAssertEqual(CanastaTexts.columnWidths(0).team, 0)
    }

    func testCanastaPilesFillTheirColumn() {
        let room = CGSize(width: 320, height: CanastaTexts.pilesFixedHeight(frozen: false) + 2 * 3.9 * 60)
        XCTAssertEqual(CanastaTexts.pileCardSize(in: room, frozen: false), 60)
        XCTAssertLessThan(CanastaTexts.pileCardSize(in: room, frozen: true), 60)
        XCTAssertEqual(CanastaTexts.pileCardSize(in: CGSize(width: 2.6 * 40, height: 2000), frozen: false), 40)
        XCTAssertEqual(CanastaTexts.pileCardSize(in: CGSize(width: 320, height: 100), frozen: true), CanastaTexts.smallestPileCardSize)
    }

    private let four = ["Ada", "Ben", "Cleo", "Dan"]

    private func rich(_ changes: [String: Any] = [:]) throws -> RichManPoorManTexts {
        let player: (Int, Int, Int) -> [String: Any] = { seat, place, cards in
            ["seat": seat, "place": place, "cardCount": cards, "passed": false, "roundThrow": NSNull(), "finished": NSNull(), "isActive": true,
             "exchangeCount": 0, "hasGiven": false]
        }
        var value: [String: Any] = [
            "gameNumber": 2, "phase": "Playing", "players": [player(2, 1, 5), player(0, 2, 7), player(1, 3, 6), player(3, 4, 9)], "turn": 0,
            "currentThrow": ["seat": 2, "cards": ["9♥", "9♣"]], "lastThrow": NSNull(), "throws": 6, "lastRoundWinner": NSNull(),
            "ranking": [], "joinRequests": [], "shuffles": 2,
        ]
        value.merge(changes) { $1 }
        guard case .richManPoorMan(let game) = try TestSession.game("RichManPoorMan", value, names: four) else {
            throw XCTSkip("not Rich Man, Poor Man")
        }
        return RichManPoorManTexts(game: game, state: try TestSession.state("RichManPoorMan", value, names: four), texts: .english)
    }

    func testRichManPoorManTableCallsAndExchange() throws {
        let playing = try rich()
        XCTAssertEqual(playing.status, "⏳ Waiting for Ada")
        XCTAssertEqual(playing.pileText, "Cleo threw:")
        XCTAssertEqual(playing.pileCards?.cards, ["9♥", "9♣"])
        XCTAssertEqual(playing.pileCards?.faded, false)
        let last = try rich(["currentThrow": NSNull(), "lastThrow": ["seat": 1, "cards": ["A♠"]], "lastRoundWinner": 1])
        XCTAssertEqual(last.pileText, "Ben won the round")
        XCTAssertEqual(last.pileCards?.faded, true)
        var player = playing.game.players[0]
        XCTAssertNil(playing.call(player))
        player = RichManPoorManState.Player(seat: 2, place: 1, cardCount: 5, passed: false, roundThrow: ["10♦", "10♠"], finished: nil,
                                            isActive: true, exchangeCount: 0, hasGiven: false)
        XCTAssertEqual(playing.call(player)?.text, "2×10")
        let exchanging = try rich(["phase": "Exchanging"])
        let giver = RichManPoorManState.Player(seat: 2, place: 1, cardCount: 5, passed: false, roundThrow: nil, finished: nil, isActive: true,
                                               exchangeCount: 2, hasGiven: true)
        XCTAssertEqual(exchanging.exchange(giver), "✓ Gave 2 cards to #4")
        XCTAssertEqual(exchanging.status, "🔄 Card exchange: 0/0 given")
    }

    func testRichManPoorManAfterAGame() throws {
        let over = try rich(["phase": "GameOver", "ranking": [2, 0, 1, 3]])
        XCTAssertEqual(over.status, "🏁 Game 2 is over")
        XCTAssertEqual(over.pileText, "The next game's places:")
        XCTAssertEqual(over.ranked, [2, 0, 1, 3])
        XCTAssertNil(over.fewPlayersNote)
        XCTAssertNil(over.pileCards)
    }

    private func finalCard(_ changes: [String: Any] = [:]) throws -> FinalCardTexts {
        let player: (Int, Int) -> [String: Any] = { seat, cards in
            ["seat": seat, "cardCount": cards, "score": 0, "handSize": 7, "finished": NSNull(), "protected": false, "penaltyCards": 0]
        }
        var value: [String: Any] = [
            "style": "Israeli", "end": "OneGame", "target": 0, "stacking": "None", "drawUntilPlayable": false, "wildDrawFour": "Any",
            "handNumber": 1, "phase": "Playing", "turn": 1, "direction": 1, "topCard": "R7", "color": "Red", "drawPile": 40, "pendingDraw": 0,
            "hasDrawn": false, "canChallenge": false, "waitingForPenalty": false, "starColor": NSNull(), "threeBy": NSNull(), "anyCard": false,
            "players": [player(0, 6), player(1, 7)], "events": [["seat": 0, "kind": "Played", "card": "R7", "count": 0, "color": NSNull(), "bySeat": NSNull()]],
            "actions": 3, "lastResult": NSNull(), "ranking": [], "winner": NSNull(), "shuffles": 1,
        ]
        value.merge(changes) { $1 }
        guard case .finalCard(let game) = try TestSession.game("FinalCard", value) else {
            throw XCTSkip("not Final Card")
        }
        return FinalCardTexts(game: game, state: try TestSession.state("FinalCard", value), texts: .english)
    }

    func testFinalCardFacesAndNames() throws {
        XCTAssertEqual(FinalCardState.face("R7"), "7♥")
        XCTAssertEqual(FinalCardState.face("BS"), "S♠")
        XCTAssertEqual(FinalCardState.face("G*"), "STAR♣")
        XCTAssertEqual(FinalCardState.face("Y+2"), "+2♦")
        XCTAssertEqual(FinalCardState.face("W"), "COLOR")
        XCTAssertEqual(FinalCardState.face("W+4"), "+4")
        XCTAssertEqual(FinalCardState.face("W*"), "STAR")
        XCTAssertEqual(FinalCardState.face("WC"), "CROWN")
        XCTAssertEqual(FinalCardState.face("W+3X"), "+3X")
        let texts = try finalCard()
        XCTAssertEqual(texts.cardName("R7"), "Red ♥\u{FE0E} 7")
        XCTAssertEqual(texts.cardName("R*"), "Red ♥\u{FE0E} Star")
        XCTAssertEqual(texts.cardName("W*"), "Transparent Star")
        XCTAssertEqual(texts.cardName("BR"), "Blue ♠\u{FE0E} Change Direction")
        XCTAssertEqual(texts.cardName("W+3X"), "+3 Breaker")
    }

    func testFinalCardStatusAndMessageWithMarkedColors() throws {
        let texts = try finalCard()
        XCTAssertEqual(texts.status, "⏳ Waiting for Ben")
        XCTAssertEqual(FinalCardTexts.parts(texts.message).map(\.text), ["Ada played ", "Red ♥\u{FE0E} 7"])
        XCTAssertEqual(FinalCardTexts.parts(texts.message).map(\.color), [nil, "Red"])
        let chose = try finalCard(["events": [["seat": 0, "kind": "Played", "card": "W", "count": 0, "color": "Blue", "bySeat": NSNull()]]])
        XCTAssertEqual(FinalCardTexts.parts(chose.message).map(\.text), ["Ada played Change Color and chose ", "Blue ♠\u{FE0E}"])
        let caught = try finalCard(["events": [["seat": 1, "kind": "Caught", "card": NSNull(), "count": 2, "color": NSNull(), "bySeat": 0]]])
        XCTAssertEqual(caught.message, "Ada caught Ben without Final Card: Ben must draw 2 cards")
        XCTAssertEqual(try finalCard(["phase": "GameOver", "winner": 0]).status, "🏆 Ada wins!")
        XCTAssertEqual(try finalCard(["phase": "HandOver", "lastResult": ["seat": 1, "points": 30]]).status,
                       "🏁 Ben wins hand 1 and scores 30 points")
        XCTAssertEqual(try finalCard().sides.start.map(\.seat), [0, 1])
        XCTAssertTrue(try finalCard().sides.end.isEmpty)
    }

    private func yaniv(_ changes: [String: Any] = [:]) throws -> YanivTexts {
        var value: [String: Any] = [
            "end": "Score", "target": 200, "bonus": true, "roundNumber": 3, "phase": "Playing", "turn": 1, "caller": NSNull(), "lastTurns": [],
            "openTop": "5♦", "openPile": 4, "closedPile": 30, "players": [
                ["seat": 0, "cardCount": 4, "score": 20, "isOut": false], ["seat": 1, "cardCount": 5, "score": 35, "isOut": false],
            ],
            "lastTurn": ["seat": 0, "cards": ["5♦"], "tookOpen": true, "taken": "JOKER", "skipped": false, "passed": false],
            "actions": 8, "lastResult": NSNull(), "winner": NSNull(), "shuffles": 3,
        ]
        value.merge(changes) { $1 }
        guard case .yaniv(let game) = try TestSession.game("Yaniv", value) else {
            throw XCTSkip("not Yaniv")
        }
        return YanivTexts(game: game, state: try TestSession.state("Yaniv", value), texts: .english)
    }

    func testYanivStatusMessageAndRound() throws {
        XCTAssertEqual(try yaniv().status, "⏳ Waiting for Ben")
        XCTAssertEqual(try yaniv().message, "Ada discarded 5♦ and took Joker")
        XCTAssertEqual(try yaniv(["caller": 0]).message, "Ada discarded 5♦ and took Joker. Ada called Yaniv!")
        XCTAssertEqual(try yaniv().round, "Round 3 · To 200 points")
        let bonus: [String: Any] = ["phase": "RoundOver", "lastResult": [
            "callerSeat": 0, "winnerSeat": 1, "assaf": false,
            "players": [["seat": 1, "cards": ["5♦"], "handScore": 5, "points": 5, "bonus": true, "bonusPoints": 100, "score": 100, "isOut": false]],
        ]]
        XCTAssertEqual(try yaniv(bonus).game.lastResult?.players.first?.bonusPoints, 100)
        let assaf: [String: Any] = ["phase": "RoundOver", "lastResult": ["callerSeat": 0, "winnerSeat": 1, "assaf": true, "players": []]]
        XCTAssertEqual(try yaniv(assaf).status, "🏁 Assaf! Ben has the lowest hand and wins round 3")
        let called: [String: Any] = ["phase": "RoundOver", "lastResult": ["callerSeat": 0, "winnerSeat": 0, "assaf": false, "players": []]]
        XCTAssertEqual(try yaniv(called).status, "🏁 Ada called Yaniv and wins round 3")
    }
}
