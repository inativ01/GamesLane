import XCTest
import SwiftUI
@testable import GamesLane

final class TableGamesTests: XCTestCase {
    @MainActor
    func testPrivateGameHeaderHasRoomForKeyBesideCode() throws {
        let state = try TestSession.state("Dominoes", [:])
        let server = URL(string: "https://example.com")!
        let code = SessionCodeView(state: state, server: server)
        let withoutKey = HStack(spacing: 18) {
            QRCodeView(text: ServerAddress.joinURL(server, code: state.sessionId).absoluteString, margin: 6)
                .frame(width: code.size, height: code.size)
            Text(state.sessionId)
                .font(.system(size: code.textSize, weight: .heavy, design: .monospaced))
                .fixedSize()
        }
        let withKeyWidth = try XCTUnwrap(ImageRenderer(content: code).uiImage).size.width
        let withoutKeyWidth = try XCTUnwrap(ImageRenderer(content: withoutKey).uiImage).size.width
        XCTAssertGreaterThan(withKeyWidth, withoutKeyWidth + code.textSize / 2)
    }

    func testStatusBarLeavesOutThePointerAndHourglass() {
        XCTAssertEqual(StatusText.clean("👉 Your turn"), "Your turn")
        XCTAssertEqual(StatusText.clean("⏳ Waiting for Ada"), "Waiting for Ada")
        XCTAssertEqual(StatusText.clean("Waiting for Ada (X)"), "Waiting for Ada (X)")
    }

    func testTrickTableCardsFillTheTableUpToTheLimits() {
        let size = TrickTableView<EmptyView>.cardSize(in:)
        XCTAssertEqual(size(CGSize(width: 1377, height: 700)), 1377 / 8 / 2.6, accuracy: 0.001)
        XCTAssertEqual(size(CGSize(width: 3000, height: 260)), 260 / 3.9, accuracy: 0.001, "as high as the height allows")
        XCTAssertEqual(size(CGSize(width: 3000, height: 2000)), TrickTableView<EmptyView>.largestCardSize)
        XCTAssertEqual(size(CGSize(width: 3000, height: 100)), TrickTableView<EmptyView>.smallestCardSize)
    }

    private let four = ["Ada", "Ben", "Cleo", "Dan"]

    private func trick(_ cards: [(Int, String)], winner: Int? = nil) -> [String: Any] {
        ["cards": cards.map { ["seat": $0.0, "card": $0.1] }, "winnerSeat": winner ?? NSNull()]
    }

    private func hearts(_ changes: [String: Any] = [:]) throws -> HeartsTexts {
        let player: (Int) -> [String: Any] = { seat in
            ["seat": seat, "cardCount": 12, "score": 10 * seat, "handPoints": 0, "hasPassed": true, "heartsTaken": 0, "tookQueen": false]
        }
        var value: [String: Any] = [
            "target": 100, "handNumber": 2, "phase": "Playing", "pass": "Right", "turn": 2, "heartsBroken": false,
            "trick": trick([]), "lastTrick": trick([(0, "2♣"), (1, "5♣"), (2, "K♣"), (3, "9♣")], winner: 2),
            "players": (0..<4).map(player), "actions": 4, "lastResult": NSNull(), "winners": [], "shuffles": 2,
        ]
        value.merge(changes) { $1 }
        guard case .hearts(let game) = try TestSession.game("Hearts", value, names: four) else {
            throw XCTSkip("not Hearts")
        }
        return HeartsTexts(game: game, state: try TestSession.state("Hearts", value, names: four), texts: .english)
    }

    func testHeartsShowsTheLastTrickUntilTheNextCard() throws {
        let between = try hearts()
        XCTAssertEqual(between.game.shownTrick.cards.count, 4)
        XCTAssertEqual(between.game.shownTrick.winnerSeat, 2)
        XCTAssertEqual(between.message, "Cleo won the trick")
        XCTAssertEqual(between.status, "⏳ Waiting for Cleo")
        XCTAssertEqual(between.head, "Hand 2 · To 100 points")
        let playing = try hearts(["trick": trick([(2, "Q♠")])])
        XCTAssertEqual(playing.game.shownTrick.cards.map(\.card), ["Q♠"])
        XCTAssertEqual(playing.message, "")
        XCTAssertTrue(playing.game.queenPlayed)
        XCTAssertFalse(between.game.queenPlayed)
        XCTAssertEqual(try hearts(["pass": "Hold", "lastTrick": NSNull()]).message, "No passing in this hand")
        XCTAssertEqual(try hearts(["phase": "Passing"]).status, "⏳ Waiting for the others to pass their cards")
        XCTAssertEqual(try hearts(["phase": "GameOver", "winners": [1, 3]]).status, "🏆 Ben wins! Dan wins!")
        XCTAssertEqual(between.points(HeartsState.ResultPlayer(seat: 0, points: 26, score: 52)), "+26 · 52 points")
        XCTAssertEqual(between.points(HeartsState.ResultPlayer(seat: 0, points: -26, score: 4)), "-26 · 4 points")
        XCTAssertNil(between.game.moonShooter)
        XCTAssertFalse(between.game.showsResult)
    }

    func testHeartsWaitsForTheShooterToChooseHowTheMoonScores() throws {
        let choosing = try hearts(["phase": "MoonChoice", "moonShooter": 3])
        XCTAssertEqual(choosing.status, "⏳ Dan shot the moon and is choosing how it scores")
        XCTAssertEqual(choosing.game.acting, 3)
        XCTAssertFalse(choosing.game.showsResult)
        XCTAssertTrue(try hearts(["phase": "HandOver"]).game.showsResult)
    }

    private func spades(_ changes: [String: Any] = [:]) throws -> SpadesTexts {
        let player: (Int, Any) -> [String: Any] = { seat, bid in
            ["seat": seat, "team": seat % 2, "cardCount": 13, "bid": bid, "blind": false, "tricks": seat, "toGive": 0]
        }
        var value: [String: Any] = [
            "nil": true, "blindNil": true, "target": 500, "handNumber": 1, "phase": "Bidding", "dealer": 3, "bidder": 2, "turn": 0,
            "spadesBroken": false, "trick": trick([]), "lastTrick": NSNull(),
            "players": [player(0, 3), player(1, 0), player(2, NSNull()), player(3, NSNull())],
            "teams": [["team": 0, "seats": [0, 2], "score": 120, "bags": 3], ["team": 1, "seats": [1, 3], "score": 80, "bags": 1]],
            "actions": 2, "lastResult": NSNull(), "winner": NSNull(), "shuffles": 1,
        ]
        value.merge(changes) { $1 }
        guard case .spades(let game) = try TestSession.game("Spades", value, names: four) else {
            throw XCTSkip("not Spades")
        }
        return SpadesTexts(game: game, state: try TestSession.state("Spades", value, names: four), texts: .english)
    }

    func testSpadesBidsTeamsAndResults() throws {
        let bidding = try spades()
        XCTAssertEqual(bidding.status, "⏳ Waiting for Cleo to bid")
        XCTAssertEqual(bidding.game.acting, 2)
        XCTAssertEqual(bidding.teamNames(0), "Ada & Cleo")
        XCTAssertEqual(bidding.facts(3).map(\.text), ["Dealer", "…"])
        XCTAssertEqual(bidding.facts(1).map(\.text), ["Bid: Nil"])
        XCTAssertEqual(bidding.teamBid(bidding.game.teams[0]), "…")
        let playing = try spades(["phase": "Playing", "players": (0..<4).map { ["seat": $0, "team": $0 % 2, "cardCount": 12, "bid": 2, "blind": false, "tricks": 1, "toGive": 0] }])
        XCTAssertEqual(playing.facts(0).map(\.text), ["Bid: 2", "Tricks: 1"])
        XCTAssertEqual(playing.teamBid(playing.game.teams[1]), "4")
        XCTAssertEqual(playing.teamTricks(playing.game.teams[1]), 2)
        XCTAssertEqual(playing.tvSeats(playing.game.teams[0]), [2, 0])
        XCTAssertEqual(playing.tvSeats(playing.game.teams[0]).map(playing.compass), ["North:", "South:"])
        XCTAssertEqual(playing.tvSeats(playing.game.teams[1]).map(playing.compass), ["West:", "East:"])
        XCTAssertEqual(playing.game.acting, 0)
        let result: [String: Any] = [
            "teams": [["team": 0, "bid": 5, "tricks": 6, "made": true, "points": 51, "newBags": 1, "bagPenalty": false, "score": 171, "bags": 4]],
            "nils": [["seat": 2, "blind": true, "made": false]],
        ]
        let over = try spades(["phase": "HandOver", "lastResult": result])
        let team = try XCTUnwrap(over.game.lastResult?.teams.first)
        XCTAssertEqual(over.resultTags(team).map(\.text), ["Bid made", "Cleo: Blind Nil missed"])
        XCTAssertEqual(over.resultPoints(team), "Bid 5, took 6 · +51 · 171 points")
        XCTAssertNil(over.game.acting)
        XCTAssertEqual(try spades(["phase": "GameOver", "winner": 1]).status, "🏆 Ben & Dan win!")
    }

    func testSpadesWaitsForTheCardsABlindNilBidderAndTheirPartnerGive() throws {
        let players: [[String: Any]] = (0..<4).map {
            ["seat": $0, "team": $0 % 2, "cardCount": 13, "bid": $0 == 1 ? 0 : 3, "blind": $0 == 1, "tricks": 0, "toGive": $0 == 1 ? 2 : 0]
        }
        let exchanging = try spades(["phase": "Exchanging", "players": players])
        XCTAssertEqual(exchanging.status, "⏳ Waiting for Ben to give cards")
        XCTAssertEqual(exchanging.game.acting, 1)
        XCTAssertEqual(exchanging.facts(1).map(\.text), ["Bid: Blind Nil", "Giving cards"])
        XCTAssertEqual(exchanging.facts(0).map(\.text), ["Bid: 3", "Tricks: 0"])
    }

    private func dominoes(_ changes: [String: Any] = [:]) throws -> DominoesTexts {
        var value: [String: Any] = [
            "style": "Block", "teams": false, "target": 100, "roundNumber": 2, "phase": "Playing", "turn": 0,
            "hasDrawn": false, "line": ["3-5", "5-5", "5-1"], "openEndSum": 4, "boneyard": 14,
            "spinner": 5, "north": [], "south": [],
            "board": ["width": 5, "height": 2, "tiles": [["tile": "5-5", "x": 2, "y": 0, "rotation": 90]]],
            "players": [["seat": 0, "side": 0, "tileCount": 6], ["seat": 1, "side": 1, "tileCount": 5]],
            "sideScores": [["side": 0, "seats": [0], "score": 12], ["side": 1, "seats": [1], "score": 30]],
            "lastAction": ["seat": 1, "kind": "Played", "tile": "5-1", "target": 1, "points": 0], "actions": 3,
            "lastResult": NSNull(), "winners": [],
        ]
        value.merge(changes) { $1 }
        guard case .dominoes(let game) = try TestSession.game("Dominoes", value) else {
            throw XCTSkip("not Dominoes")
        }
        return DominoesTexts(game: game, state: try TestSession.state("Dominoes", value), texts: .english)
    }

    func testDominoesTextsAndResult() throws {
        let playing = try dominoes()
        XCTAssertEqual(playing.status, "⏳ Waiting for Ada")
        XCTAssertEqual(playing.message, "Ben played 5-1")
        XCTAssertEqual(playing.head, "Round 2 · To 100 points · Boneyard: 14")
        XCTAssertEqual(DominoesState.ends("12-3"), [12, 3])
        XCTAssertEqual(playing.game.board.tiles.first?.rotation, 90)
        XCTAssertEqual(playing.game.openEndSum, 4)
        let result: [String: Any] = ["round": 2, "dominoSeat": 1, "blocked": false, "players": [["seat": 0, "tiles": ["6-6"], "pips": 12]],
                                     "points": [0, 12], "scores": [12, 42]]
        let over = try dominoes(["phase": "GameOver", "lastResult": result, "winners": [1]])
        XCTAssertEqual(over.status, "🏆 Ben wins!")
        XCTAssertEqual(over.resultTags(1), ["Domino!", "🏆 Winner"])
        XCTAssertEqual(over.resultPoints(1), "+12 · 42 points")
        XCTAssertEqual(over.message, "")
    }

    func testDominoesLayoutAdaptsToTheAvailableSpace() throws {
        let line = (0..<40).map { "\($0)-\($0 + 1)" }
        let game = try dominoes(["line": line, "spinner": NSNull()]).game
        let wide = try DominoesLayout.create(game: game, width: 1200, height: 400)
        let tall = try DominoesLayout.create(game: game, width: 400, height: 1200)
        XCTAssertEqual(wide.tiles.count, line.count)
        XCTAssertEqual(tall.tiles.count, line.count)
        XCTAssertGreaterThan(Double(wide.width) / Double(wide.height), Double(tall.width) / Double(tall.height))

        let short = try dominoes(["line": ["5-0", "0-6", "6-6", "6-3", "3-4", "4-4", "4-5", "5-2"],
                                  "spinner": 4, "north": ["4-1", "1-3"]]).game
        let landscape = try DominoesLayout.create(game: short, width: 1200, height: 400)
        let portrait = try DominoesLayout.create(game: short, width: 300, height: 500)
        XCTAssertGreaterThan(portrait.height, portrait.width)
        XCTAssertGreaterThan(min(300 / Double(portrait.width), 500 / Double(portrait.height)),
                             1.5 * min(300 / Double(landscape.width), 500 / Double(landscape.height)))
    }

    func testDominoesFitUsesAvailableHeightToEnlargeTilesWithoutOverflow() throws {
        let line = (0..<40).map { "\($0)-\($0 + 1)" }
        let game = try dominoes(["line": line, "spinner": NSNull()]).game
        let compact = try DominoesLayout.fit(game: game, width: 1700, height: 460)
        let expanded = try DominoesLayout.fit(game: game, width: 1700, height: 700)

        XCTAssertGreaterThan(expanded.tileSize, compact.tileSize)
        XCTAssertLessThanOrEqual(CGFloat(expanded.board.width) * expanded.tileSize, 1700)
        XCTAssertLessThanOrEqual(CGFloat(expanded.board.height) * expanded.tileSize, 700)
        XCTAssertLessThanOrEqual(CGFloat(compact.board.width) * compact.tileSize, 1700)
        XCTAssertLessThanOrEqual(CGFloat(compact.board.height) * compact.tileSize, 460)
    }

    func testDominoesShortBoardUsesLargerTilesAndFitsSmallSpace() throws {
        let game = try dominoes(["line": ["4-6", "6-6"], "spinner": 6]).game
        let roomy = try DominoesLayout.fit(game: game, width: 1700, height: 400)
        XCTAssertGreaterThanOrEqual(roomy.tileSize, 40)
        XCTAssertLessThanOrEqual(roomy.tileSize, 56)

        let small = try DominoesLayout.fit(game: game, width: 100, height: 80)
        XCTAssertLessThan(small.tileSize, roomy.tileSize)
        XCTAssertLessThanOrEqual(CGFloat(small.board.width) * small.tileSize, 100)
        XCTAssertLessThanOrEqual(CGFloat(small.board.height) * small.tileSize, 80)
    }

    private func spit(_ changes: [String: Any] = [:]) throws -> SpitTexts {
        let player: (Int, Bool) -> [String: Any] = { seat, called in
            ["seat": seat, "cards": 26, "called": called, "stock": [["faceUp": ["9♣"], "faceDown": 2]], "spitCards": 11]
        }
        var value: [String: Any] = [
            "phase": "Ready", "deal": 2, "piles": [["top": NSNull(), "count": 0], ["top": NSNull(), "count": 0]],
            "onePile": NSNull(), "players": [player(0, true), player(1, false)], "stuck": false, "countdowns": 1,
            "flipAt": NSNull(), "lastPlay": NSNull(), "actions": 0, "chooser": NSNull(),
            "lastDeal": ["deal": 1, "firstOut": 0, "blocked": false, "players": [["seat": 0, "taken": 20, "cards": 30], ["seat": 1, "taken": 6, "cards": 22]]],
            "winner": NSNull(), "shuffles": 2, "slap": false, "firstOut": 0, "claims": [NSNull(), NSNull()],
        ]
        value.merge(changes) { $1 }
        guard case .spit(let game) = try TestSession.game("Spit", value) else {
            throw XCTSkip("not Spit")
        }
        return SpitTexts(game: game, state: try TestSession.state("Spit", value), texts: .english)
    }

    func testSpitStatusCallsAndTheLastDeal() throws {
        let ready = try spit()
        XCTAssertEqual(ready.status, "⏳ Waiting for Ben")
        XCTAssertEqual(ready.callWord, "Spit!")
        XCTAssertTrue(ready.showsCall(ready.game.players[0]))
        XCTAssertFalse(ready.showsCall(ready.game.players[1]))
        XCTAssertEqual(ready.message, "Ada played all their stock cards first. Ada now has 30 cards. Ben now has 22 cards")
        XCTAssertEqual(try spit(["phase": "Playing"]).status, "⚡ Both players play at once")
        XCTAssertEqual(try spit(["phase": "Playing", "stuck": true]).status, "Nobody can play")
        XCTAssertEqual(try spit(["phase": "Countdown"]).status, "⏳ Get ready…")
        XCTAssertEqual(try spit(["phase": "Over", "winner": 1]).status, "🏆 Ben wins!")
        let onePile = try spit(["onePile": 0])
        XCTAssertTrue(onePile.showsPile(0))
        XCTAssertFalse(onePile.showsPile(1))
        XCTAssertTrue(onePile.message.hasSuffix("This deal has one centre pile"))
    }

    func testSpitSlapSaysTheCardsAreBeingTakenAndShowsNoCounts() throws {
        let chooser = try spit(["phase": "Choosing", "chooser": 1])
        XCTAssertEqual(chooser.status, "⏳ Ben chooses a centre pile")
        XCTAssertTrue(chooser.showsCounts)
        let slap = try spit(["phase": "Choosing", "slap": true, "chooser": NSNull(), "claims": [NSNull(), 1]])
        XCTAssertEqual(slap.status, "⏳ Taking the piles…")
        XCTAssertFalse(slap.showsCounts)
        XCTAssertEqual(slap.game.claims, [nil, 1])
    }

    func testSpitPilesSlideToThePlayersWhoTookThemOnceTheNextDealStarts() throws {
        let dealOne = try spit(["deal": 1, "piles": [["top": "5♣", "count": 7], ["top": "9♦", "count": 12]], "claims": [1, NSNull()]]).game
        let dealTwo = try spit(["deal": 2, "lastDeal": ["deal": 1, "firstOut": 0, "blocked": false,
            "players": [["seat": 0, "taken": 1, "cards": 30], ["seat": 1, "taken": 0, "cards": 22]]]]).game
        let leaving = try XCTUnwrap(SpitLeaving(from: dealOne, to: dealTwo))
        XCTAssertEqual(leaving.piles.map(\.top), ["5♣", "9♦"])
        XCTAssertEqual(leaving.claims, [1, nil])
        XCTAssertEqual(leaving.owners, [1, 0])
        XCTAssertNil(SpitLeaving(from: dealOne, to: dealOne))
    }

    private func speed(_ changes: [String: Any] = [:]) throws -> SpeedTexts {
        var value: [String: Any] = [
            "phase": "Ready", "piles": [["top": NSNull(), "count": 0], ["top": NSNull(), "count": 0]], "sidePiles": [6, 6],
            "players": [["seat": 0, "called": true, "hand": 5, "draw": 15], ["seat": 1, "called": false, "hand": 5, "draw": 1]],
            "stuck": false, "countdowns": 0, "flipAt": NSNull(), "lastPlay": NSNull(), "actions": 0, "winner": NSNull(), "shuffles": 1,
            "round": 1, "wins": [0, 0], "target": 1, "byPoints": false, "gained": 0,
        ]
        value.merge(changes) { $1 }
        guard case .speed(let game) = try TestSession.game("Speed", value) else {
            throw XCTSkip("not Speed")
        }
        return SpeedTexts(game: game, state: try TestSession.state("Speed", value), texts: .english)
    }

    func testSpeedStatusCallsAndThePlayersCards() throws {
        let ready = try speed()
        XCTAssertEqual(ready.status, "⏳ Waiting for Ben")
        XCTAssertEqual(ready.callWord, "Flip!")
        XCTAssertTrue(ready.showsCall(ready.game.players[0]))
        XCTAssertFalse(ready.showsCall(ready.game.players[1]))
        XCTAssertEqual(ready.handText(ready.game.players[0]), "Hand: 5")
        XCTAssertEqual(ready.drawText(ready.game.players[0]), "Draw pile: 15 cards")
        XCTAssertEqual(ready.drawText(ready.game.players[1]), "Draw pile: 1 card")
        XCTAssertEqual(try speed(["phase": "Playing"]).status, "⚡ Both players play at once")
        XCTAssertEqual(try speed(["phase": "Playing", "stuck": true]).status, "Nobody can play")
        XCTAssertFalse(try speed(["phase": "Countdown"]).showsCall(ready.game.players[0]))
        XCTAssertEqual(try speed(["phase": "Over", "winner": 1]).status, "🏆 Ben wins!")
        XCTAssertEqual(try speed(["phase": "Over", "winner": 1, "byPoints": true, "gained": 14]).status, "🏆 Ben wins and scores 14 points")
        XCTAssertEqual(try speed(["phase": "Over", "winner": 0, "byPoints": true, "gained": 1]).status, "🏆 Ada wins and scores 1 point")
        XCTAssertNil(ready.winsText(ready.game.players[0]))
        XCTAssertNil(ready.facts)
        let match = try speed(["round": 2, "wins": [1, 0], "target": 3])
        XCTAssertEqual(match.winsText(match.game.players[0]), "Wins: 1")
        XCTAssertEqual(match.facts, "Game 2 · First to 3 wins")
        let points = try speed(["round": 2, "wins": [20, 5], "target": 50, "byPoints": true])
        XCTAssertEqual(points.winsText(points.game.players[0]), "Points: 20")
        XCTAssertEqual(points.facts, "Game 2 · First to 50 points")
    }
}
