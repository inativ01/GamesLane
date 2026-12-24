import SwiftUI
import UIKit
import XCTest
@testable import GamesLane

final class CardLookTests: XCTestCase {
    private func viewer(_ extra: [String: Any]) throws -> TvViewer? {
        var viewer: [String: Any] = ["name": "Ada", "icon": "🦊", "language": "en", "sessionId": "ABC123", "gameType": "ClassicRummy"]
        viewer.merge(extra) { $1 }
        let value: [String: Any] = ["code": "2HFMVK", "codeExpiresAt": "2026-11-22T01:45:06Z", "pairedWith": ["Ada"], "viewer": viewer]
        return try SignalRProtocol.decode(TvStatus.self, from: value).viewer
    }

    func testTheViewersCardStyleAndColorsChooseTheLook() throws {
        XCTAssertEqual(CardLook(nil), CardLook())
        XCTAssertEqual(CardLook(try viewer([:])), CardLook())
        XCTAssertEqual(CardLook(try viewer(["cards": "New", "cardColors": "Four"])), CardLook())
        XCTAssertEqual(CardLook(try viewer(["cards": "Classic", "cardColors": "BlackRed"])), CardLook(classic: true, twoColors: true))
        XCTAssertEqual(CardLook(try viewer(["cards": "Classic", "cardColors": "Four"])), CardLook(classic: true))
        XCTAssertEqual(CardLook(try viewer(["cards": "Tiles", "cardColors": "BlackRed"])), CardLook(twoColors: true, tiles: true))
        XCTAssertEqual(CardLook(try viewer(["cards": "Other", "cardColors": "Other"])), CardLook())
        XCTAssertEqual(try viewer(["cards": "Classic"])?.cards, "Classic")
    }

    func testTheCornersAreAsCloseToTheEdgesAsOnThePage() {
        XCTAssertEqual(CardView.cornerInset, 0.11, accuracy: 0.0001)
    }

    @MainActor
    func testSharedCardsShrinkToFitTheirWidth() {
        let slots: [[String]?] = [["9♥"], ["K♠", "2♦", "3♣"], ["4♥"], ["5♥", "6♠"], nil]
        for tiles in [true, false] {
            for width: CGFloat in [500, 1120] {
                let size = CardSlotView.size(of: slots, tiles: tiles, largest: 200, width: width, spacing: 11)
                let row = HStack(alignment: .top, spacing: 11) {
                    ForEach(0..<5, id: \.self) { CardSlotView(cards: slots[$0], size: size) }
                }
                .environment(\.cardLook, CardLook(tiles: tiles))
                let fitted = UIHostingController(rootView: row).sizeThatFits(in: CGSize(width: 5000, height: 5000))
                XCTAssertEqual(fitted.width, width, accuracy: 2)
            }
        }
        XCTAssertEqual(CardSlotView.size(of: slots, tiles: true, largest: 30, width: 1120, spacing: 11), 30)
    }

    func testBlackAndRedCardsHaveRedHeartsAndDiamondsAndBlackClubsAndSpades() {
        XCTAssertEqual(CardView.twoColorSuit("♥"), CardLook.red)
        XCTAssertEqual(CardView.twoColorSuit("♦"), CardLook.red)
        XCTAssertEqual(CardView.twoColorSuit("♣"), CardShapes.ink)
        XCTAssertEqual(CardView.twoColorSuit("♠"), CardShapes.ink)
        XCTAssertEqual(CardLook.blackAndRed, [CardLook.red, CardShapes.ink])
        XCTAssertEqual(CardView.jokerColors.count, 4)
    }

    func testClassicCardsHaveAPictureForEveryCardInBothColorSchemes() {
        let suits: [Character] = ["♣", "♦", "♥", "♠"]
        let ranks = ["2", "3", "4", "5", "6", "7", "8", "9", "10", "J", "Q", "K", "A"]
        for look in [CardLook(classic: true), CardLook(classic: true, twoColors: true)] {
            for face in suits.flatMap({ suit in ranks.map { "\($0)\(suit)" } }) + ["JOKER"] {
                let picture = look.classicPicture(face)
                XCTAssertNotNil(picture.flatMap { UIImage(named: $0) }, "\(face) \(look)")
            }
        }
        XCTAssertEqual(CardLook(classic: true).classicPicture("Q♣"), "ByronKnoll/queen_of_clubs_four")
        XCTAssertEqual(CardLook(classic: true, twoColors: true).classicPicture("Q♣"), "ByronKnoll/queen_of_clubs")
        XCTAssertEqual(CardLook(classic: true).classicPicture("10♥"), "ByronKnoll/10_of_hearts")
        XCTAssertEqual(CardLook(classic: true).classicPicture("JOKER"), "ByronKnoll/black_joker_four")
        XCTAssertEqual(CardLook(classic: true, twoColors: true).classicPicture("JOKER"), "ByronKnoll/black_joker")
    }

    func testGamesLaneCardsAndCardsWithoutAClassicPictureHaveNone() {
        XCTAssertNil(CardLook().classicPicture("Q♣"))
        XCTAssertNil(CardLook(twoColors: true).classicPicture("JOKER"))
        for face in ["1♠", "0♥", "S♥", "R♥", "+2♥", "+♥", "STAR♥", "STAR", "COLOR", "+4", "CROWN", ""] {
            XCTAssertNil(CardLook(classic: true).classicPicture(face), face)
        }
    }
}
