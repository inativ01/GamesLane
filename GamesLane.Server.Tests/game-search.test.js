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

const languages = fs.readdirSync(path.join(root, "wwwroot", "lang")).map((name) => name.replace(".js", ""));

// The page loads every language, whichever is chosen.
function search() {
    const context = vm.createContext({});
    context.window = context;
    for (const language of languages) vm.runInContext(read("wwwroot", "lang", `${language}.js`), context);
    vm.runInContext(`${read("wwwroot", "game-search.js")}
        Object.assign(globalThis, { searchWords, searchEntry, inEveryLanguage, findGames, hasPhrase, togglePhrase });`, context);
    const every = context.inEveryLanguage;
    const categories = { cards: "Cards", tiles: "Tiles", boards: "Board", dice: "Dice" };
    const entries = tiles.map(({ type, title, players }) => context.searchEntry(type, every(title),
        [...keywords[type], ...keywords[type].flatMap((keyword) => every(categories[keyword] ?? ""))], players));
    return { ...context, find: (text) => [...context.findGames(entries, text)].sort() };
}

const { find, hasPhrase, togglePhrase, TRANSLATIONS } = search();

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
    }
    // "gam" also begins Backgammon's Portuguese name, Gamão.
    assert.deepEqual(find("card gam"), find("card"));
    assert.deepEqual(find("board gam"), ["Backgammon"]);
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

test("the usual Chinese ways to write a number of players are understood", () => {
    for (const count of [2, 3, 12]) {
        for (const players of ["人", " 人", "个人", "個人", "个玩家", " 個玩家", "名玩家", "位玩家", "人游戏"]) {
            assert.deepEqual(find(`${count}${players}`), find(`${count} players`), `${count}${players}`);
        }
    }
});

test("games are found by other names", () => {
    assert.deepEqual(find("president"), ["RichManPoorMan"]);
    assert.deepEqual(find("shesh"), ["Backgammon"]);
    assert.deepEqual(find("crazy eights"), ["FinalCard"]);
});

test("games are found in every language, whichever is chosen", () => {
    assert.deepEqual(find("רמי"), ["ClassicRummy", "TileRummy"]);
    assert.deepEqual(find("שש"), ["Backgammon"]);
    assert.deepEqual(find("זאב"), ["WolfAndSheep"]);
    assert.deepEqual(find("כבשים"), ["WolfAndSheep"]);
    assert.deepEqual(find("קלף"), find("card"));
    assert.deepEqual(find("משחקי קלפים"), find("card"));
    assert.deepEqual(find("ultima"), ["FinalCard"]);
    assert.deepEqual(find("juegos de cartas"), find("card"));
    assert.deepEqual(find("拉米"), ["ClassicRummy", "TileRummy"]);
    assert.deepEqual(find("棋盘游戏"), find("board"));
    assert.deepEqual(find("5顆"), ["FiveDice"]);
});

test("every game is found by its full name in every language", () => {
    for (const { type, title } of tiles) {
        for (const language of languages) {
            const name = TRANSLATIONS[language][title];
            assert.ok(find(name).includes(type), `${language}: ${name}`);
        }
    }
});

test("every suggested keyword finds the same games in every language", () => {
    for (const language of languages) {
        for (const text of ["Cards", "Tiles", "Board", "Dice", "2 players"]) {
            assert.deepEqual(find(TRANSLATIONS[language][text]), find(text), `${language}: ${text}`);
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

// The page's search with a list of one game, Backgammon, and the given answers to the requests for the keywords.
function pageSearch(answers) {
    const home = read("wwwroot", "home.js");
    const element = (textContent = "") => ({
        textContent, children: [], listeners: {},
        get firstChild() { return this.children[0]; },
        hasChildNodes() { return this.children.length > 0; },
        replaceChildren(...children) { this.children = children; },
        append(...children) { this.children.push(...children); },
        setAttribute() {},
        addEventListener(name, listener) { this.listeners[name] = listener; },
    });
    const elements = { "search-text": Object.assign(element(), { value: "" }), "search-keywords": element(), "search-none": element() };
    const item = { firstChild: { dataset: { create: "Backgammon" }, querySelector: () => ({ dataset: { i18n: "2 players" } }) } };
    const requests = [];
    const context = vm.createContext({
        TRANSLATIONS: {}, GAME_TITLES: { Backgammon: "Backgammon" }, gameItems: [item], accountReady: Promise.resolve(),
        $: (id) => elements[id], el: (tag, className, text) => element(text), t: (text) => text,
        authFetch: (url) => {
            requests.push(url);
            return answers.shift()();
        },
    });
    const from = home.indexOf("const SEARCH_CATEGORIES");
    const to = home.indexOf("function showSearch(");
    const input = home.match(/searchText\.addEventListener\("input", [\s\S]*?\n\}\);/)[0];
    assert.ok(from >= 0 && to > from);
    vm.runInContext(`${read("wwwroot", "game-search.js")}\n${home.slice(from, to)}\n${input}`, context);
    return {
        item, requests, load: context.loadGameKeywords,
        type: (text) => {
            elements["search-text"].value = text;
            elements["search-text"].listeners.input();
        },
        message: () => elements["search-none"].firstChild?.textContent,
    };
}

const settled = () => new Promise(setImmediate);
const keywordsAnswer = () => Promise.resolve({ ok: true, json: async () => ({ Backgammon: ["dice"] }) });

test("no game is said to be missing until the keywords have arrived", async () => {
    let answer;
    const page = pageSearch([() => new Promise((resolve) => { answer = resolve; })]);
    page.type("dice");
    await settled();
    page.type("dice");
    assert.equal(page.message(), "Loading…");
    assert.equal(page.requests.length, 1);
    answer(await keywordsAnswer());
    await settled();
    assert.equal(page.item.hidden, false);
    assert.equal(page.message(), undefined);
    page.type("chess");
    assert.equal(page.message(), "No games match your search");
    assert.equal(page.requests.length, 1);
});

test("keywords that could not be read are asked for again at the next letter", async () => {
    const page = pageSearch([() => Promise.reject(new Error("offline")), async () => ({ ok: false }), keywordsAnswer]);
    page.load();
    await settled();
    page.type("dic");
    await settled();
    assert.equal(page.message(), "Could not reach the server. Check your connection and try again");
    page.type("dice");
    await settled();
    assert.equal(page.requests.length, 3);
    assert.equal(page.item.hidden, false);
    assert.equal(page.message(), undefined);
});
