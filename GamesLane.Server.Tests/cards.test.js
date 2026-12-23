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
});

test("a TV draws the cards with the style and colors of the user it shows", () => {
    const tvSettings = (query) => loadFunction("userSettings", {
        tvDisplay: true,
        params: new URLSearchParams(query),
    }, commonSource)();
    assert.deepEqual({ ...tvSettings("display=tv&cards=Classic&colors=BlackRed") },
        { chat: false, sound: true, cards: "Classic", cardColors: "BlackRed" });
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
