"use strict";

const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const test = require("node:test");
const vm = require("node:vm");

const commonSource = fs.readFileSync(path.join(__dirname, "..", "GamesLane.Server", "wwwroot", "common.js"), "utf8").replace(/\r\n/g, "\n");

function loadFunction(name, globals = {}, code = commonSource) {
    const start = code.indexOf(`function ${name}(`);
    assert.notEqual(start, -1, `${name} is defined in common.js`);
    const end = code.indexOf("\n}\n", start);
    assert.notEqual(end, -1, `${name} has a function body`);
    const context = { ...globals };
    vm.runInNewContext(`${code.slice(start, end + 2)}\nthis.testFunction = ${name};`, context);
    return context.testFunction;
}

test("Byron Knoll cards and jokers have assets for both color schemes", () => {
    const bkCardImagePath = loadFunction("bkCardImagePath", {}, commonSource);
    const suits = ["♣", "♦", "♥", "♠"];
    const ranks = ["2", "3", "4", "5", "6", "7", "8", "9", "10", "J", "Q", "K", "A"];

    for (const colors of ["Four", "BlackRed"]) {
        for (const face of [...suits.flatMap((suit) => ranks.map((rank) => `${rank}${suit}`)), "JOKER"]) {
            const assetPath = bkCardImagePath(face, colors);
            assert.ok(fs.existsSync(path.join(__dirname, "..", "GamesLane.Server", "wwwroot", ...assetPath.split("/").slice(1))),
                `${assetPath} exists`);
        }
    }
    assert.notEqual(bkCardImagePath("JOKER", "Four"), bkCardImagePath("JOKER", "BlackRed"));
    assert.throws(() => bkCardImagePath("1♠", "Four"), /Unknown card face/);
});

// The code of common.js between two texts, run with `globals`; returns the value of `result`.
function runPart(from, to, result, globals = {}) {
    const start = commonSource.indexOf(from);
    assert.notEqual(start, -1, `${from} is in common.js`);
    return vm.runInNewContext(`${commonSource.slice(start, commonSource.indexOf(to, start))}\n${result}`, { ...globals });
}

const gameCardsTable = () => runPart("const GAME_CARDS = {", "\n\nconst help", "GAME_CARDS");
const loadGameCards = (settings, page = null) => loadFunction("gameCards",
    { GAME_CARDS: gameCardsTable(), PAGE_GAME: page, userSettings: () => settings });

test("a game shows the cards chosen in it, then the preferred ones, then its default ones", () => {
    const cards = (settings, game) => loadGameCards(settings, game)();
    assert.equal(cards({ cards: "Default", gameCards: {} }, "TileRummy"), "Tiles");
    assert.equal(cards({ cards: "Default", gameCards: {} }, "Yaniv"), "New");
    assert.equal(cards({ cards: "Classic", gameCards: {} }, "TileRummy"), "Classic");
    assert.equal(cards({ cards: "Classic", gameCards: { TileRummy: "Tiles" } }, "TileRummy"), "Tiles");
    assert.equal(cards({ cards: "Classic", gameCards: { TileRummy: "Tiles" } }, "Yaniv"), "Classic");
    // Games without tiles keep their default cards, and Final Card always has its own.
    for (const game of ["PokerHeist", "Canasta", "Spit"]) {
        assert.equal(cards({ cards: "Tiles", gameCards: {} }, game), "New");
        assert.equal(cards({ cards: "Classic", gameCards: { [game]: "Tiles" } }, game), "Classic");
    }
    assert.equal(cards({ cards: "Classic", gameCards: {} }, "FinalCard"), "New");
    // Settings saved before the choice existed, and a TV's, have no gameCards.
    assert.equal(cards({ cards: "Tiles" }, "Hearts"), "Tiles");
});

// saveSettings of a page whose settings are `settings`, and what it sent and stored.
function loadSaveSettings(settings, signedIn = true) {
    const result = { account: signedIn ? { settings } : null };
    const save = runPart("async function saveSettings(", "\n\n// The current user", "saveSettings", {
        account: result.account,
        userSettings: () => result.account?.settings ?? result.stored ?? settings,
        authFetch: async (url, { body }) => { result.sent = JSON.parse(body); return { ok: true }; },
        localStorage: { setItem: (key, text) => { result.stored = JSON.parse(text); } },
        SETTINGS_KEY: "settings", SETTINGS_EVENT: "settingschange", dispatchEvent: () => {}, Event: class {},
    });
    return { save, result };
}

test("saving settings sends only those that change", async () => {
    const settings = { chat: true, sound: true, cards: "New", cardColors: "Four", gameCards: { Yaniv: "Tiles" } };
    const { save, result } = loadSaveSettings(settings);
    await save({ chat: false });
    assert.deepEqual({ ...result.sent }, { chat: false });
    await save({ gameCards: { Hearts: "Classic" } });
    assert.deepEqual(result.sent, { gameCards: { Hearts: "Classic" } });
    assert.equal(result.account.settings.chat, false);
    assert.deepEqual({ ...result.account.settings.gameCards }, { Yaniv: "Tiles", Hearts: "Classic" });
    await save({ gameCards: { Yaniv: "" } });
    assert.deepEqual(result.sent.gameCards, { Yaniv: "" });
    assert.deepEqual({ ...result.account.settings.gameCards }, { Hearts: "Classic" });

    // A guest's are all kept in the browser.
    const guest = loadSaveSettings(settings, false);
    await guest.save({ sound: false });
    assert.deepEqual(guest.result.stored, { ...settings, sound: false });
});

test("Poker Heist's revealed hands are drawn in the user's cards", () => {
    const code = fs.readFileSync(path.join(__dirname, "..", "GamesLane.Server", "wwwroot", "poker-heist.js"), "utf8").replace(/\r\n/g, "\n");
    const drawn = [];
    loadFunction("revealedHand", {
        handName: () => ({}), hasMuscle: () => false, chipElement: () => ({}), seatLabel: () => ({}), el: () => ({}),
        cardElement: (...args) => drawn.push(args),
    }, code)({ chips: [[], [], [], [1]] }, {}, {}, { seat: 0, inOrder: true, cards: ["9♥", "K♠"] });
    assert.deepEqual(drawn, [["9♥"], ["K♠"]]);
});

test("the pages and the server have the same cards for each game", () => {
    const server = fs.readFileSync(path.join(__dirname, "..", "GamesLane.Server", "Users", "CardPreferences.cs"), "utf8");
    const rows = [...server.matchAll(/\[GameType\.(\w+)\] = (CardsOnly|CardsOrTiles)( with \{ Default = UserSettings\.TileCards \})?/g)];
    const expected = Object.fromEntries(rows.map(([, game, styles, tiles]) => [game,
        { standard: tiles ? "Tiles" : "New", styles: styles === "CardsOnly" ? ["New", "Classic"] : ["New", "Classic", "Tiles"] }]));
    assert.equal(rows.length, 10);
    assert.deepEqual(JSON.parse(JSON.stringify(gameCardsTable())), expected);
});

test("a tile shows its rank over its suit, a joker the logo, and without a card its back", () => {
    const el = (tag, className, text) => ({ classes: className.split(" "), text, children: [], attributes: {},
        get classList() { return { add: (name) => this.classes.push(name), toggle: (name, on) => on && this.classes.push(name) }; },
        append(...children) { this.children.push(...children); },
        setAttribute(name, value) { this.attributes[name] = value; } });
    const tileElement = loadFunction("tileElement", { el, t: (text) => text, suitShape: (suit) => suit, SUIT_CLASSES: { "♥": "hearts" } });
    const tile = tileElement("K♥", "13");
    assert.deepEqual([tile.children[0].text, tile.children[1], tile.attributes["aria-label"]], ["13", "♥", "13♥"]);
    assert.ok(tile.classes.includes("card-tile") && tile.classes.includes("hearts"));
    assert.equal(tile.classes.includes("two-color"), false);
    assert.ok(tileElement("K♥", "K", "BlackRed").classes.includes("two-color"));
    assert.equal(tileElement("JOKER", "").attributes["aria-label"], "Joker");
    assert.ok(tileElement().classes.includes("empty"));
});

test("shared cards render the selected style and color scheme", () => {
    const makeElement = (tag, className, ...children) => {
        const classes = new Set(className ? className.split(" ") : []);
        return {
            tag, children, classes,
            classList: {
                add: (name) => classes.add(name),
                toggle: (name, enabled) => enabled ? classes.add(name) : classes.delete(name),
            },
            append(...items) { this.children.push(...items); },
            setAttribute() {},
        };
    };
    const render = loadFunction("cardElement", {
        el: makeElement,
        t: (text) => text,
        bkCardImagePath: loadFunction("bkCardImagePath", {}, commonSource),
        SUIT_CLASSES: { "♣": "clubs" },
        tileRank: (card) => card.slice(0, -1),
        tileElement: (text, rank, colors) => `tile ${text} ${rank} ${colors}`,
        RANK_LABELS: {},
        cardFace: () => ({}),
        suitShape: () => ({}),
    }, commonSource);

    const classic = render("Q♣", "Classic", "Four");
    assert.ok(classic.classes.has("bk-card"));
    assert.equal(classic.children[0].src, "/images/cards/bk/queen_of_clubs_four.png");
    assert.equal(classic.children[0].alt, "");
    const joker = render("JOKER", "Classic", "BlackRed");
    assert.equal(joker.children[0].src, "/images/cards/bk/black_joker.svg");
    const gamesLane = render("7♣", "New", "BlackRed");
    assert.ok(gamesLane.classes.has("two-color"));
    assert.ok(gamesLane.classes.has("clubs"));
    assert.equal(render("7♣", "New", "Four").classes.has("two-color"), false);
    assert.equal(render("Q♣", "Tiles", "Four"), "tile Q♣ Q Four");
    assert.equal(render("Q♣", "Tiles", "Four", "12"), "tile Q♣ 12 Four");
});

test("guest settings preserve a selected color scheme and default to four colors", () => {
    let stored = null;
    const settings = loadFunction("userSettings", {
        tvDisplay: false,
        account: null,
        SETTINGS_KEY: "settings",
        localStorage: { getItem: () => stored },
    }, commonSource);
    assert.equal(settings().cardColors, "Four");
    stored = JSON.stringify({ cards: "Classic", cardColors: "BlackRed" });
    assert.equal(settings().cardColors, "BlackRed");
    assert.equal(settings().cards, "Classic");

    // GamesLane cards saved before they could be told from each game's default ones count as the default.
    const cards = (saved) => {
        stored = saved && JSON.stringify(saved);
        return settings().cards;
    };
    assert.equal(cards(null), "Default");
    assert.equal(cards({ cards: "New" }), "Default");
    assert.equal(cards({ cards: "New", gameCards: {} }), "New");
    assert.equal(cards({ cards: "Tiles", gameCards: {} }), "Tiles");
});

test("a TV draws the cards with the style and colors of the user it shows", () => {
    const tvSettings = (query) => loadFunction("userSettings", {
        tvDisplay: true,
        params: new URLSearchParams(query),
    }, commonSource)();
    assert.deepEqual({ ...tvSettings("display=tv&cards=Classic&colors=BlackRed") },
        { chat: false, sound: true, cards: "Classic", cardColors: "BlackRed" });
    assert.equal(tvSettings("display=tv&cards=Tiles").cards, "Tiles");
    assert.deepEqual({ ...tvSettings("display=tv") }, { chat: false, sound: true, cards: "New", cardColors: "Four" });
    assert.deepEqual({ ...tvSettings("display=tv&cards=Other&colors=Other") }, { chat: false, sound: true, cards: "New", cardColors: "Four" });

    const tvSource = fs.readFileSync(path.join(__dirname, "..", "GamesLane.Server", "wwwroot", "tv.js"), "utf8").replace(/\r\n/g, "\n");
    const gamePageUrl = loadFunction("gamePageUrl", { URLSearchParams, TV_GAME_PAGES: { ClassicRummy: "/classic-rummy.html" } }, tvSource);
    const viewer = { gameType: "ClassicRummy", cards: "Classic", cardColors: "BlackRed" };
    assert.equal(gamePageUrl(viewer, "ABC123", "he"), "/classic-rummy.html?session=ABC123&display=tv&lang=he&cards=Classic&colors=BlackRed");
    assert.equal(gamePageUrl({ gameType: "ClassicRummy" }, "ABC123", "en"), "/classic-rummy.html?session=ABC123&display=tv&lang=en&cards=New&colors=Four");
});

test("the cards a player drew are starred, identical cards as many times as they were drawn", () => {
    const drawnMarker = loadFunction("drawnMarker");
    const isDrawn = drawnMarker(["R7", "B2"]);

    assert.deepEqual(["B2", "R7", "R7", "G1"].map(isDrawn), [true, true, false, false]);
    assert.deepEqual(["R7"].map(drawnMarker(undefined)), [false]);
});

test("the lobby's options list ends with the user's own cards, also in a game without options", () => {
    const el = (tag, className, ...children) => ({ tag, children });
    const lines = (options, ...more) => loadFunction("optionsList", { el, t: (text) => text, optionLines: () => options })({}, ...more)[1]
        ?.children.map((item) => item.children[0]);
    assert.deepEqual([...lines(["Jokers: 2"], "Your cards: Tiles")], ["Jokers: 2", "Your cards: Tiles"]);
    assert.deepEqual([...lines(["Jokers: 2"])], ["Jokers: 2"]);
    assert.deepEqual([...lines([], "Your cards: Tiles")], ["Your cards: Tiles"]);
    assert.equal(lines([]), undefined);
});

test("the user's cards say when they are the profile's preference or the game's default", () => {
    const GAME_CARDS = { TileRummy: { standard: "Tiles", styles: ["New", "Classic", "Tiles"] }, Spit: { standard: "New", styles: ["New", "Classic"] } };
    const gameCards = loadFunction("gameCards", { GAME_CARDS });
    const text = loadFunction("gameCardsText", { GAME_CARDS, gameCards, cardStyleName: (style) => style,
        t: (words, values) => words.replace("{cards}", values.cards) });
    assert.equal(text("TileRummy", { cards: "Default", gameCards: {} }), "Tiles (game default)");
    assert.equal(text("TileRummy", { cards: "New", gameCards: {} }), "New (profile preference)");
    assert.equal(text("TileRummy", { cards: "New", gameCards: { TileRummy: "Tiles" } }), "Tiles");
    assert.equal(text("Spit", { cards: "Tiles", gameCards: {} }), "New (game default)");
});
