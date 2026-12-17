import SwiftUI
import XCTest
@testable import GamesLane

@MainActor
final class ScaledToFitTests: XCTestCase {
    private func size(in room: CGSize, largest: CGFloat) -> CGSize {
        let view = ScaledToFit(largest: largest) { Color.clear.frame(width: 200, height: 100) }
        return UIHostingController(rootView: view).sizeThatFits(in: room)
    }

    func testContentIsScaledDownUntilItFits() {
        let fitted = size(in: CGSize(width: 101, height: 400), largest: 1)
        XCTAssertEqual(fitted.width, 100, accuracy: 1)
        XCTAssertEqual(fitted.height, 50, accuracy: 1)
    }

    func testContentGrowsNoFurtherThanTheLargestScale() {
        let fitted = size(in: CGSize(width: 1000, height: 1000), largest: 1.3)
        XCTAssertEqual(fitted.width, 260, accuracy: 1)
        XCTAssertEqual(fitted.height, 130, accuracy: 1)
    }
}
