"use strict";

const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const test = require("node:test");
const vm = require("node:vm");

const root = path.join(__dirname, "..", "GamesLane.Server");
const read = (...parts) => fs.readFileSync(path.join(root, ...parts), "utf8").replace(/\r\n/g, "\n");
const index = read("wwwroot", "index.html");

// The list of games as the page has it, with the keywords the migrations add.
const migrations = path.join(root, "Data", "Migrations");
const keywords = {};
for (const name of fs.readdirSync(migrations).sort()) {
    for (const [, rows] of read("Data", "Migrations", name).matchAll(/INSERT INTO "GameKeywords"([^;]*);/g)) {
        for (const [, type, keyword] of rows.matchAll(/\('(\w+)', '([^']+)'\)/g)) (keywords[type] ??= []).push(keyword);
    }
}
const tiles = [...index.matchAll(/data-create="(\w+)"[\s\S]*?game-title" data-i18n>([^<]+)<[\s\S]*?game-players" data-i18n>([^<]+)</g)]
    .map(([, type, title, players]) => ({ type, title, players }));

function search(language) {
    const context = vm.createContext({ window: {}, TRANSLATIONS: {} });
    if (language) vm.runInContext(read("wwwroot", "lang", `${language}.js`), context);
    vm.runInContext(`${read("wwwroot", "game-search.js")}
        Object.assign(globalThis, { searchWords, searchEntry, findGames, hasPhrase, togglePhrase });`, context);
    const t = (text) => context.TRANSLATIONS[language]?.[text] ?? text;
    const categories = { cards: t("Cards"), tiles: t("Tiles"), boards: t("Board"), dice: t("Dice") };
    const entries = tiles.map(({ type, title, players }) => context.searchEntry(type, [t(title), title],
        [...keywords[type], ...keywords[type].map((keyword) => categories[keyword] ?? "")], players));
    const playersWords = ["players", ...context.searchWords(t("2 players")).filter((word) => !/^\d+$/.test(word))];
    return { ...context, t, find: (text) => [...context.findGames(entries, text, playersWords)].sort() };
}

const { find, hasPhrase, togglePhrase } = search();

test("every game is in the list and nothing typed finds them all", () => {
    assert.ok(tiles.length >= 18);
    assert.equal(find("").length, tiles.length);
    assert.equal(find("  ").length, tiles.length);
});

test("every game has a keyword for its kind", () => {
    for (const { type } of tiles) {
        assert.ok(keywords[type]?.some((keyword) => ["cards", "tiles", "boards", "dice"].includes(keyword)), type);
    }
});

test("the beginning of a word finds a game, and not its middle", () => {
    assert.deepEqual(find("back"), ["Backgammon"]);
    assert.deepEqual(find("GAMMON"), []);
    assert.deepEqual(find("rummy"), ["ClassicRummy", "TileRummy"]);
});

test("every word typed must match", () => {
    assert.deepEqual(find("rum cla"), ["ClassicRummy"]);
    assert.deepEqual(find("board dice"), ["Backgammon"]);
    assert.deepEqual(find("board cards"), []);
});

test("hyphens and apostrophes do not matter", () => {
    for (const text of ["tic-tac-toe", "tic tac", "tictactoe", "toe"]) assert.deepEqual(find(text), ["TicTacToe"], text);
    for (const text of ["men's", "men’s", "mens", "nine men"]) assert.deepEqual(find(text), ["NineMensMorris"], text);
});

test("the kinds of games are found in the singular, in the plural and with the word games", () => {
    assert.equal(find("card").length, 11);
    assert.equal(find("tile").length, 8);
    for (const kind of ["card", "tile", "board"]) {
        assert.deepEqual(find(`${kind}s`), find(kind));
        assert.deepEqual(find(`${kind} games`), find(kind));
        assert.deepEqual(find(`${kind} gam`), find(kind));
    }
    assert.deepEqual(find("dice"), ["Backgammon", "FiveDice"]);
});

test("numbers find the games with that number in their name, or for that many players", () => {
    assert.deepEqual(find("5"), ["FiveDice"]);
    assert.deepEqual(find("five"), ["FiveDice"]);
    assert.deepEqual(find("12 players"), ["RichManPoorMan"]);
    assert.deepEqual(find("1 player"), ["FiveDice"]);
    assert.ok(find("2 players").includes("Canasta"));
    assert.ok(!find("3 players").includes("Canasta"));
    assert.ok(!find("2 players").includes("Hearts"));
    assert.deepEqual(find("2"), find("2 players"));
    assert.deepEqual(find("board 2 p"), find("board"));
});

test("games are found by other names", () => {
    assert.deepEqual(find("president"), ["RichManPoorMan"]);
    assert.deepEqual(find("shesh"), ["Backgammon"]);
    assert.deepEqual(find("crazy eights"), ["FinalCard"]);
});

test("games are found in the chosen language and in English", () => {
    const he = search("he");
    assert.deepEqual(he.find("שש"), ["Backgammon"]);
    assert.deepEqual(he.find("זאב"), ["WolfAndSheep"]);
    assert.deepEqual(he.find("כבשים"), ["WolfAndSheep"]);
    assert.deepEqual(he.find("קלף"), find("card"));
    assert.deepEqual(he.find("משחקי קלפים"), find("card"));
    assert.deepEqual(he.find("poker"), ["PokerHeist"]);
    assert.deepEqual(search("es").find("ultima"), ["FinalCard"]);
    assert.deepEqual(search("es").find("juegos de cartas"), find("card"));
    assert.deepEqual(search("fr").find("des"), find("dice"));
    assert.deepEqual(search("zh-CN").find("拉米"), ["ClassicRummy", "TileRummy"]);
    assert.deepEqual(search("zh-CN").find("棋盘游戏"), find("board"));
    assert.deepEqual(search("zh-TW").find("5顆"), ["FiveDice"]);
});

test("every suggested keyword finds the same games in every language", () => {
    const languages = fs.readdirSync(path.join(root, "wwwroot", "lang")).map((name) => name.replace(".js", ""));
    for (const language of languages) {
        const other = search(language);
        for (const text of ["Cards", "Tiles", "Board", "Dice", "2 players"]) {
            assert.deepEqual(other.find(other.t(text)), find(text), `${language}: ${text}`);
        }
    }
});

test("a suggested keyword is added to the text, completes an unfinished word, and is removed again", () => {
    assert.equal(togglePhrase("", "Cards"), "Cards ");
    assert.equal(togglePhrase("rummy", "Cards"), "rummy Cards ");
    assert.equal(togglePhrase("rummy ca", "Cards"), "rummy Cards ");
    assert.equal(togglePhrase("cards 2 players", "2 players"), "cards ");
    assert.equal(togglePhrase("cards ", "Cards"), "");
    assert.equal(hasPhrase("rummy CARDS", "Cards"), true);
    assert.equal(hasPhrase("2 cards", "2 players"), false);
});
