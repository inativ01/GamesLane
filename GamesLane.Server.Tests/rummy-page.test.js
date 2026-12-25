"use strict";

const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const test = require("node:test");
const vm = require("node:vm");

const source = fs.readFileSync(path.join(__dirname, "..", "GamesLane.Server", "wwwroot", "rummy.js"), "utf8").replace(/\r\n/g, "\n");

function loadFunction(name) {
    const start = source.indexOf(`function ${name}(`);
    assert.notEqual(start, -1, `${name} is defined in rummy.js`);
    const end = source.indexOf("\n}\n", start);
    const context = {};
    vm.runInNewContext(`${source.slice(start, end + 2)}\nthis.testFunction = ${name};`, context);
    return context.testFunction;
}

test("a tile shows J, Q, K and A as numbers with the Numbers option, otherwise as letters", () => {
    const start = source.indexOf("const RANKS =");
    const constants = source.slice(start, source.indexOf("\n", start));
    const names = source.slice(source.indexOf("const faceOf ="), source.indexOf("const isClassic ="));
    const load = (tiles, values) => vm.runInNewContext(`let tileRank; const currentGame = { values: "${values}" };\n${constants}\n${names}
        ({ tileRank, cardName })`, { t: (text) => text, showsTiles: () => tiles });
    const faces = ["A♥#1", "10♥#1", "J♥#1", "Q♥#1", "K♥#1"];
    assert.deepEqual(faces.map(load(true, "Tile").tileRank), ["1", "10", "11", "12", "13"]);
    assert.deepEqual(faces.map(load(true, "Classic").tileRank), ["A", "10", "J", "Q", "K"]);
    assert.equal(load(true, "Tile").cardName("K♥#1"), "13♥");
    assert.equal(load(false, "Tile").cardName("K♥#1"), "K♥");
    assert.equal(load(true, "Tile").cardName("JOKER#1"), "Joker");
});

// Rummy's texts in a language (without translations: English), for a game with tiles or cards.
function loadTexts(code, tiles) {
    const wwwroot = path.join(__dirname, "..", "GamesLane.Server", "wwwroot");
    const translations = code === "en" ? "" : fs.readFileSync(path.join(wwwroot, "lang", `${code}.js`), "utf8");
    const i18n = fs.readFileSync(path.join(wwwroot, "i18n.js"), "utf8").replace(/\r\n/g, "\n");
    const take = (text, name) => text.slice(text.indexOf(`function ${name}(`), text.indexOf("\n}\n", text.indexOf(`function ${name}(`)) + 2);
    const hooks = source.slice(source.indexOf("function tileText("), source.indexOf("// Cards overlapping in a row"));
    return vm.runInNewContext(`var window = globalThis; window.TRANSLATIONS = window.TRANSLATIONS ?? {};\n${translations}
        const language = { code: "${code}" }; let serverPatterns = null; let serverMessageText; let optionText;
        ${take(i18n, "t")}\n${take(i18n, "translateServerText")}\nconst showsTiles = () => ${tiles};\n${hooks}
        ({ words, serverMessageText, optionText, table: TRANSLATIONS["${code}"] })`, {});
}

test("Rummy says tile instead of card when it shows tiles, in its own texts, the server's errors and the options", () => {
    const english = loadTexts("en", true);
    assert.equal(english.words("Play cards if you can, or end turn & draw"), "Play tiles if you can, or end turn & draw");
    assert.equal(english.words("{name} played 1 card and discarded {card}", { name: "Ada", card: "13♠" }), "Ada played 1 tile and discarded 13♠");
    assert.equal(english.serverMessageText("You do not have that card"), "You do not have that tile");
    assert.equal(english.optionText("Cards per player"), "Tiles per player");
    assert.equal(english.optionText("14 cards"), "14 tiles");
    assert.equal(english.optionText("J, Q, K"), "J, Q, K");
    assert.equal(loadTexts("en", false).words("Play cards if you can, or end turn & draw"), "Play cards if you can, or end turn & draw");
    assert.equal(loadTexts("en", false).optionText("14 cards"), "14 cards");

    const hebrew = loadTexts("he", true);
    assert.equal(hebrew.words("You drew a card"), "שלפתם אבן");
    assert.equal(hebrew.serverMessageText("Draw a card first"), "קודם שלפו אבן");
    assert.equal(hebrew.serverMessageText("It is not your turn"), hebrew.table["It is not your turn"]);
    assert.equal(hebrew.optionText("14 cards"), "14 אבנים");
    assert.equal(loadTexts("he", false).words("You drew a card"), "שלפתם קלף");
});

test("every Rummy text that says card has its words for tiles in every language", () => {
    const server = path.join(__dirname, "..", "GamesLane.Server");
    const files = ["Games/Rummy/RummyRules.cs", "Games/Rummy/RummyGame.cs", "Games/Rummy/RummyGame.Turns.cs", "Sessions/RummySession.cs"];
    const code = [source, ...files.map((file) => fs.readFileSync(path.join(server, file), "utf8"))].join("\n").replace(/^\s*\/\/.*$/gm, "");
    const cards = { he: /קלפ|קלף/, es: /(?<!\p{L})cartas?(?!\p{L})/iu, fr: /(?<!\p{L})cartes?(?!\p{L})/iu, pt: /(?<!\p{L})cartas?(?!\p{L})/iu, "zh-CN": /纸牌|扑克/, "zh-TW": /紙牌|撲克/ };
    const literals = [...code.matchAll(/"((?:[^"\\\n]|\\.)*)"/g)].map((match) => match[1]);
    for (const [language, says] of Object.entries(cards)) {
        const { table, serverMessageText } = loadTexts(language, true);
        const texts = literals.filter((text) => table[text]);
        assert.ok(texts.length > 60, `${language}: ${texts.length} texts`);
        for (const text of texts) {
            assert.doesNotMatch(serverMessageText(text), says, `${language}: "${text}"`);
        }
        for (const key of Object.keys(table).filter((name) => name.startsWith("Tiles: "))) {
            assert.ok(table[key.slice("Tiles: ".length)], `${language}: "${key}" has its text with cards`);
            assert.doesNotMatch(table[key].replaceAll("{card}", ""), says, `${language}: "${key}"`);
        }
    }
});

test("a Rummy turn's cards are counted as 1 card or n cards", () => {
    const plays = loadFunction("plays");
    const say = (you, other) => `${you} | ${other}`;
    assert.equal(plays(say, { cards: 1 }, {}, "You played", "{name} played"), "You played 1 card | {name} played 1 card");
    assert.equal(plays(say, { cards: 3 }, {}, "You played", "{name} played", " and discarded {card}"),
        "You played {n} cards and discarded {card} | {name} played {n} cards and discarded {card}");
});

test("the cards a turn played stay marked until the next player does something", () => {
    const markedCards = loadFunction("markedCards");
    const lastPlayed = ["10♥#1", "J♥#1", "Q♥#1"];
    const marked = (changes) => markedCards({ phase: "Playing", changed: false, hasDrawn: false, played: [], lastPlayed,
        lastAction: { seat: 0, kind: "Played", cards: 3 }, ...changes }).join(" ");
    const all = lastPlayed.join(" ");

    assert.equal(marked({}), all);
    assert.equal(marked({ lastAction: { kind: "Discarded", cards: 3 } }), all);
    assert.equal(marked({ lastAction: { kind: "TimedOut", cards: 3 } }), all);
    assert.equal(marked({ phase: "RoundOver", hasDrawn: true }), all);

    // The next player changes the table (their own cards are marked), draws (Classic), or draws or passes to end the turn.
    assert.equal(marked({ changed: true, played: ["5♣#2"] }), "5♣#2");
    assert.equal(marked({ changed: true }), "");
    assert.equal(marked({ hasDrawn: true }), "");
    assert.equal(marked({ lastAction: { kind: "Drew", cards: 1 } }), "");
    assert.equal(marked({ lastAction: { kind: "Passed", cards: 0 } }), "");
    assert.equal(marked({ lastAction: { kind: "Discarded", cards: 0 } }), "");
    assert.equal(marked({ lastAction: null }), "");
});

test("the Rummy page is Tile Rummy or Classic Rummy by its address", () => {
    const start = source.indexOf("const RUMMY_TYPE =");
    const code = source.slice(start, source.indexOf("\n}\n", start) + 2);
    const load = (pathname) => {
        const name = { textContent: "Tile Rummy" };
        const art = { src: "images/games/tile-rummy.svg" };
        const document = { title: "Tile Rummy - GamesLane", querySelector: (selector) => (selector === ".session-name" ? name : art) };
        const type = vm.runInNewContext(`${code}\nRUMMY_TYPE`, {
            location: { pathname }, document, t: (text) => `t:${text}`,
            GAME_PAGES: { TileRummy: "/tile-rummy.html", ClassicRummy: "/classic-rummy.html" },
            GAME_TITLES: { TileRummy: "Tile Rummy", ClassicRummy: "Classic Rummy" },
        });
        return [type, document.title, name.textContent, art.src];
    };

    assert.deepEqual(load("/tile-rummy.html"), ["TileRummy", "Tile Rummy - GamesLane", "Tile Rummy", "images/games/tile-rummy.svg"]);
    assert.deepEqual(load("/classic-rummy.html"),
        ["ClassicRummy", "Classic Rummy - GamesLane", "t:Classic Rummy", "images/games/classic-rummy.svg"]);
});
