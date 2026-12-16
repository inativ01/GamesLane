import XCTest
@testable import GamesLane

final class TextsTests: XCTestCase {
    private let hebrew = Texts(code: "he", table: [
        "Seat {n}": "מקום {n}",
        "At least {n} players must be seated": "צריך לפחות {n} שחקנים במקומות.",
        "{color}: {dice}": "{color}: {dice}",
        "Pair": "זוג",
    ])

    func testTranslatesAndFillsTheVaryingParts() {
        XCTAssertEqual(hebrew.t("Seat {n}", ["n": 2]), "מקום 2")
        XCTAssertEqual(hebrew.t("Not translated {n}", ["n": 3]), "Not translated 3")
        XCTAssertEqual(hebrew.t("Seat {n}"), "מקום {n}")
        XCTAssertTrue(hebrew.isRightToLeft)
        XCTAssertFalse(Texts.english.isRightToLeft)
    }

    func testCountsOfOneCardAreSingular() {
        XCTAssertEqual(Texts.english.cards("{n} cards", 1, ["n": 1]), "1 card")
        XCTAssertEqual(Texts.english.cards("{n} cards", 5, ["n": 5]), "5 cards")
        XCTAssertEqual(Texts.english.cards("{name} played {n} cards and discarded {card}", 1, ["name": "Ada", "n": 1, "card": "5♦"]),
                       "Ada played 1 card and discarded 5♦")
        let french = Texts(code: "fr", table: ["1 card": "1 carte", "{n} cards": "{n} cartes"])
        XCTAssertEqual(french.cards("{n} cards", 1, ["n": 1]), "1 carte")
    }

    func testServerTextsMatchTranslationsWithVaryingParts() {
        XCTAssertEqual(hebrew.server("Pair"), "זוג")
        XCTAssertEqual(hebrew.server("At least 4 players must be seated"), "צריך לפחות 4 שחקנים במקומות.")
        // Keys that are mostly varying parts do not match other texts.
        XCTAssertEqual(hebrew.server("Red: 5"), "Red: 5")
        XCTAssertEqual(hebrew.server(nil), "")
    }

    func testLanguageCodesAsInI18n() {
        XCTAssertEqual(Texts.languageCode("fr-CA"), "fr")
        XCTAssertEqual(Texts.languageCode("zh-Hant"), "zh-TW")
        XCTAssertEqual(Texts.languageCode("zh-HK"), "zh-TW")
        XCTAssertEqual(Texts.languageCode("zh-Hans-HK"), "zh-CN")
        XCTAssertEqual(Texts.languageCode("zh"), "zh-CN")
        XCTAssertEqual(Texts.deviceLanguage(["de-DE", "he-IL", "en"]), "he")
        XCTAssertEqual(Texts.deviceLanguage(["de-DE"]), "en")
    }

    func testSentencesHaveAFullStopBetweenThemAndNoneAfterTheLast() {
        XCTAssertEqual(["Ben doubles to 4", "⏳ Waiting for Ada"].sentences, "Ben doubles to 4. ⏳ Waiting for Ada")
        XCTAssertEqual(["Ada discarded 5♦", "", "Ada called Yaniv!"].sentences, "Ada discarded 5♦. Ada called Yaniv!")
        XCTAssertEqual(["Ada called Yaniv!", "Round 2"].sentences, "Ada called Yaniv! Round 2")
        XCTAssertEqual([""].sentences, "")
    }
}
