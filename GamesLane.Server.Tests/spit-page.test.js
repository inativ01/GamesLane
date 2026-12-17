"use strict";

const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const test = require("node:test");
const vm = require("node:vm");

const source = fs.readFileSync(path.join(__dirname, "..", "GamesLane.Server", "wwwroot", "spit.js"), "utf8").replace(/\r\n/g, "\n");

function loadFunction(name, globals = {}) {
    const start = source.indexOf(`function ${name}(`);
    assert.notEqual(start, -1, `${name} is defined in spit.js`);
    const end = source.indexOf("\n}\n", start);
    assert.notEqual(end, -1, `${name} has a function body`);
    const context = { ...globals };
    vm.runInNewContext(`${source.slice(start, end + 2)}\nthis.testFunction = ${name};`, context);
    return context.testFunction;
}

test("the Spit table fitter sizes the table to the width inside its padding and the height down to the screen's bottom, or its TV panel's", () => {
    let fit = 1;
    const screen = { hidden: false };
    const table = {
        clientWidth: 300,
        padding: 16,
        style: {
            removeProperty() { fit = 1; },
            setProperty(_name, value) { fit = Number(value); },
        },
        children: [
            { get scrollWidth() { return 100 * fit; } },
            { get scrollWidth() { return 500 * fit; } },
        ],
        getBoundingClientRect() { return { bottom: 400 * fit }; },
        clientHeight: 800,
        get scrollHeight() { return 400 * fit; },
    };
    const widest = () => 500 * fit;
    const load = (tvDisplay) => loadFunction("fitSpitTable", {
        SPIT_MIN_FIT: 0.5,
        SPIT_MAX_FIT: 3,
        SPIT_BUTTON_ROOM: 72,
        scrollY: 0,
        screenBottom: () => 700,
        tvDisplay,
        $: (id) => id === "spit-table" ? table : screen,
        getComputedStyle: () => ({ paddingLeft: `${table.padding}px`, paddingRight: `${table.padding}px` }),
    });
    const fitSpitTable = load(false);

    fitSpitTable();
    assert.ok(widest() <= table.clientWidth - 2 * table.padding + 1);
    assert.ok(fit < 1, "rows too wide for the padding are shrunk");

    table.clientWidth = 2000;
    fitSpitTable();
    assert.ok(table.getBoundingClientRect().bottom <= 700 - 72, "a player's table leaves room for the Spit! button");
    assert.ok(fit > 1.5, "a wide, short screen is limited by its height, and the table grows to fill it");

    load(true)();
    assert.ok(table.scrollHeight <= table.clientHeight + 1);
    assert.ok(fit > 1.9, "a TV's table fills its panel");

    table.clientWidth = 5000;
    table.getBoundingClientRect = () => ({ bottom: 10 * fit });
    fitSpitTable();
    assert.equal(fit, 3, "the table does not grow past the maximum");
});

test("deal celebrations occur once for a new non-final win, not for blocked or final deals", () => {
    const state = { gameNumber: 7 };
    const celebrated = [];
    const seen = new Map();
    const view = {
        changed(name, value) {
            const now = JSON.stringify(value);
            const before = seen.has(name) ? seen.get(name) : now;
            seen.set(name, now);
            return before !== now;
        },
        isMe(seat) { return seat === 1; },
    };
    const noticeDealWin = loadFunction("noticeDealWin", {
        dealCelebration: null,
        celebrate: (currentState, key) => celebrated.push([currentState, key]),
    });
    const game = { phase: "Ready", winner: null, lastDeal: null };

    noticeDealWin(game, state, view);
    game.lastDeal = { deal: 2, firstOut: 1 };
    noticeDealWin(game, state, view);
    noticeDealWin(game, state, view);
    assert.deepEqual(celebrated.map(([, key]) => key), ["deal-2"]);

    game.lastDeal = { deal: 3, firstOut: null };
    noticeDealWin(game, state, view);
    game.phase = "Over";
    game.winner = 1;
    game.lastDeal = { deal: 4, firstOut: 1 };
    noticeDealWin(game, state, view);
    assert.deepEqual(celebrated.map(([, key]) => key), ["deal-2"]);
});

function dealWinHarness({ reducedMotion = false, mySeat = 1 } = {}) {
    const celebrated = [];
    const timers = [];
    const seen = new Map();
    let refreshes = 0;
    const view = {
        changed(name, value) {
            const now = JSON.stringify(value);
            const before = seen.has(name) ? seen.get(name) : now;
            seen.set(name, now);
            return before !== now;
        },
        isMe(seat) { return seat === mySeat; },
        refresh() { refreshes++; },
    };
    const notice = loadFunction("noticeDealWin", {
        dealCelebration: null,
        playerOf: (game, seat) => game.players.find((player) => player.seat === seat),
        celebrate: (_state, key) => celebrated.push(key),
        matchMedia: () => ({ matches: reducedMotion }),
        setTimeout: (callback, delay) => {
            const timer = { callback, delay, cancelled: false };
            timers.push(timer);
            return timer;
        },
        clearTimeout: (timer) => { timer.cancelled = true; },
    });
    return { notice, view, celebrated, timers, get refreshes() { return refreshes; } };
}

function choosingGame(stockCards = 0) {
    return {
        phase: "Choosing",
        deal: 1,
        chooser: 1,
        winner: null,
        lastDeal: null,
        players: [{ seat: 1, stock: [{ faceDown: 0, faceUp: Array(stockCards).fill("2C") }] }],
    };
}

test("the first player out celebrates before choosing, once, and can choose after the confetti", () => {
    const h = dealWinHarness();
    const state = { gameNumber: 7 };
    const game = choosingGame();
    game.phase = "Playing";
    assert.equal(h.notice(game, state, h.view), false);
    game.phase = "Choosing";
    assert.equal(h.notice(game, state, h.view), true);
    assert.deepEqual(h.celebrated, ["deal-1"]);
    assert.equal(h.timers[0].delay, 5200);
    assert.equal(h.notice(game, state, h.view), true);
    assert.equal(h.timers.length, 1);
    h.timers[0].callback();
    assert.equal(h.refreshes, 1);
    assert.equal(h.notice(game, state, h.view), false);
    game.phase = "Ready";
    game.lastDeal = { deal: 1, firstOut: 1 };
    assert.equal(h.notice(game, state, h.view), false);
    assert.deepEqual(h.celebrated, ["deal-1"]);
});

test("pile choice is not delayed for blocked deals, observers, reduced motion or a page opened during selection", () => {
    const state = { gameNumber: 7 };
    for (const [options, stockCards, opensDuringChoice] of [
        [{}, 1, false],
        [{ mySeat: 0 }, 0, false],
        [{ reducedMotion: true }, 0, false],
        [{}, 0, true],
    ]) {
        const h = dealWinHarness(options);
        const game = choosingGame(stockCards);
        if (!opensDuringChoice) {
            game.phase = "Playing";
            h.notice(game, state, h.view);
            game.phase = "Choosing";
        }
        assert.equal(h.notice(game, state, h.view), false);
        assert.equal(h.timers.length, 0);
        assert.deepEqual(h.celebrated, options.reducedMotion ? ["deal-1"] : []);
        if (opensDuringChoice) {
            game.phase = "Ready";
            game.lastDeal = { deal: 1, firstOut: 1 };
            assert.equal(h.notice(game, state, h.view), false);
            assert.deepEqual(h.celebrated, []);
        }
    }
});

test("a pending choice delay is cancelled when the game or chooser changes", () => {
    const h = dealWinHarness();
    const state = { gameNumber: 7 };
    const game = choosingGame();
    game.phase = "Playing";
    h.notice(game, state, h.view);
    game.phase = "Choosing";
    assert.equal(h.notice(game, state, h.view), true);
    game.phase = "Ready";
    game.lastDeal = { deal: 1, firstOut: 1 };
    assert.equal(h.notice(game, state, h.view), false);
    assert.equal(h.timers[0].cancelled, true);
    h.timers[0].callback();
    assert.equal(h.refreshes, 0);
    assert.deepEqual(h.celebrated, ["deal-1"]);
});

test("the chooser's status announces the win before asking for a pile", () => {
    const statusText = loadFunction("statusText", {
        t: (text) => text,
        about: (_state, _view, _seat, text) => text,
        playerName: () => "Player",
    });
    const game = choosingGame();
    const view = { isMe: (seat) => seat === 1 };
    assert.equal(statusText(game, {}, view, true), "🏆 You played all your stock cards first");
    assert.equal(statusText(game, {}, view, false), "👉 Take a centre pile");
});

test("centre piles cannot be chosen until the celebration finishes", () => {
    const calls = [];
    const centreElement = loadFunction("centreElement", {
        selected: null,
        cardElement: (card) => ({ card }),
        t: (text) => text,
        el: (tag, className, ...children) => ({
            tag, className, children, dataset: {},
            classList: { toggle() {} },
            addEventListener(_name, listener) { this.click = listener; },
        }),
        call: (...args) => { calls.push(args); return Promise.resolve(); },
        spit: { sessionId: "ABC" },
    });
    const game = { phase: "Choosing", chooser: 1, style: "Spit", onePile: null, piles: [{ top: "2C", count: 1 }, { top: "3C", count: 1 }] };
    const waiting = centreElement(game, false);
    assert.ok(waiting.children.every((button) => button.disabled));
    const ready = centreElement(game, true);
    assert.ok(ready.children.every((button) => !button.disabled));
    ready.children[0].click({ stopPropagation() {} });
    assert.deepEqual(calls, [["TakeSpitPile", "ABC", 1, 0]]);
});
