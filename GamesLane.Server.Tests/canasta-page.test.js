"use strict";

const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const test = require("node:test");
const vm = require("node:vm");

const source = fs.readFileSync(path.join(__dirname, "..", "GamesLane.Server", "wwwroot", "canasta.js"), "utf8").replace(/\r\n/g, "\n");
const commonSource = fs.readFileSync(path.join(__dirname, "..", "GamesLane.Server", "wwwroot", "common.js"), "utf8").replace(/\r\n/g, "\n");
const finalCardSource = fs.readFileSync(path.join(__dirname, "..", "GamesLane.Server", "wwwroot", "final-card.js"), "utf8").replace(/\r\n/g, "\n");

function loadFunction(name, globals = {}, code = source) {
    const start = code.indexOf(`function ${name}(`);
    assert.notEqual(start, -1, `${name} is defined in canasta.js`);
    const end = code.indexOf("\n}\n", start);
    assert.notEqual(end, -1, `${name} has a function body`);
    const context = { ...globals };
    vm.runInNewContext(`${code.slice(start, end + 2)}\nthis.testFunction = ${name};`, context);
    return context.testFunction;
}

function loadDrawState() {
    const definitions = ["newlyDrawnCards", "updateDrawnCards"].map((name) => {
        const start = source.indexOf(`function ${name}(`);
        const end = source.indexOf("\n}\n", start);
        assert.ok(start >= 0 && end >= 0);
        return source.slice(start, end + 2);
    }).join("\n");
    const context = vm.createContext({
        canastaActionKey: null,
        handCardSnapshots: new Map(),
        drawnCards: new Set(),
    });
    vm.runInContext(`${definitions}\nthis.updateDrawnCards = updateDrawnCards;`, context);
    return context;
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

test("Canasta respects the selected style but forces black and red", () => {
    for (const style of ["New", "Classic"]) {
        const calls = [];
        const render = loadFunction("canastaCardElement", {
            canastaCardFace: (card) => card.split("#")[0],
            userSettings: () => ({ cards: style, cardColors: "Four" }),
            cardElement: (...args) => { calls.push(args); return {}; },
        });
        render("JOKER#2");
        render("Q♦#1");
        assert.deepEqual(calls, [["JOKER", style, "BlackRed"], ["Q♦", style, "BlackRed"]]);
    }
});

test("Canasta hands use the shared overlapping card layout", () => {
    const element = (tag, className, ...children) => ({
        tag, className, children, dataset: {}, scrollLeft: 0,
        append(...items) { this.children.push(...items); },
        replaceChildren(...items) { this.children = items; },
        querySelectorAll(selector) {
            return this.children.filter((child) => child.className.split(" ").includes(selector.slice(1)));
        },
        querySelector(selector) { return this.querySelectorAll(selector)[0]; },
    });
    const root = element("div", "");
    const renderHands = loadFunction("renderHands", {
        $: () => root,
        el: element,
        t: (text) => text,
        canastaCardSort: (cards) => cards,
        selectedSeat: 0,
        selectedCards: new Set(["7♣#1"]),
        drawnCards: new Set(["A♥#1"]),
        renderCard: (card, selected, drawn) => ({ card, selected, drawn }),
    });

    renderHands({ turn: 0 }, { private: { hands: [{ seat: 0, cards: ["7♣#1", "A♥#1"] }] } });

    const hand = root.children[0];
    const cards = hand.children[1];
    assert.ok(cards.className.split(" ").includes("rp-cards"));
    assert.deepEqual(cards.children.map((slot) => slot.className), ["rp-slot", "rp-slot"]);
    assert.deepEqual(cards.children.map((slot) => slot.children[0]), [
        { card: "7♣#1", selected: true, drawn: false },
        { card: "A♥#1", selected: false, drawn: true },
    ]);
    cards.scrollLeft = 150;
    renderHands({ turn: 0 }, { private: { hands: [{ seat: 0, cards: ["7♣#1", "A♥#1"] }] } });
    assert.equal(root.children[0].children[1].scrollLeft, 150);
});

test("Final Card forces GamesLane cards and four colors", () => {
    const calls = [];
    const render = loadFunction("finalCard", {
        parseCard: () => ({ color: "Red", value: "7" }),
        COLOR_SUITS: { R: "♥" },
        cardName: () => "Red 7",
        cardElement: (...args) => { calls.push(args); return { setAttribute() {} }; },
    }, finalCardSource);
    render("R7");
    assert.deepEqual(calls, [["7♥", "New", "Four"]]);
});

test("a stock draw highlights each card added to the hand", () => {
    const newlyDrawnCards = loadFunction("newlyDrawnCards");
    const added = Array.from(newlyDrawnCards(
        { kind: "Drew" },
        new Set(["7♥#1", "7♥#2"]),
        ["7♥#1", "7♥#2", "A♣#1", "JOKER#2"],
    ));

    assert.deepEqual(added, ["A♣#1", "JOKER#2"]);
});

test("the highlight waits for the private hand update after a public draw action", () => {
    const context = loadDrawState();
    const state = { gameNumber: 1 };
    const previousCards = ["7♥#1"];
    const view = { private: { hands: [{ seat: 0, cards: previousCards }] } };

    context.updateDrawnCards(
        { roundNumber: 1, actions: 3, lastAction: { seat: 0, kind: "Discarded" } },
        state,
        view,
    );
    const draw = { roundNumber: 1, actions: 4, lastAction: { seat: 0, kind: "Drew" } };
    context.updateDrawnCards(draw, state, view);
    assert.deepEqual(Array.from(context.drawnCards), []);

    view.private.hands[0].cards = ["7♥#1", "A♣#1", "JOKER#2"];
    context.updateDrawnCards(draw, state, view);
    assert.deepEqual(Array.from(context.drawnCards), ["A♣#1", "JOKER#2"]);
});

test("a red three replacement is highlighted, but unrelated hand additions are not", () => {
    const newlyDrawnCards = loadFunction("newlyDrawnCards");
    const previous = new Set(["3♥#1", "9♠#1"]);

    assert.deepEqual(
        Array.from(newlyDrawnCards({ kind: "PlayedRedThree" }, previous, ["9♠#1", "Q♦#1"])),
        ["Q♦#1"],
    );
    assert.deepEqual(
        Array.from(newlyDrawnCards({ kind: "TookDiscard" }, previous, ["9♠#1", "Q♦#1"])),
        [],
    );
});
