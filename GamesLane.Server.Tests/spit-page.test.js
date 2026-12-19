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

function dealWinHarness({ reducedMotion = false, mySeat = 1 } = {}) {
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
        DEAL_WIN_MS: 2300,
        playerOf: (game, seat) => game.players.find((player) => player.seat === seat),
        matchMedia: () => ({ matches: reducedMotion }),
        setTimeout: (callback, delay) => {
            const timer = { callback, delay, cancelled: false };
            timers.push(timer);
            return timer;
        },
        clearTimeout: (timer) => { timer.cancelled = true; },
    });
    return { notice, view, timers, get refreshes() { return refreshes; } };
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

test("the first player out sees their win before choosing, once, and can choose after its banner", () => {
    const h = dealWinHarness();
    const state = { gameNumber: 7 };
    const game = choosingGame();
    game.phase = "Playing";
    assert.equal(h.notice(game, state, h.view), false);
    game.phase = "Choosing";
    assert.equal(h.notice(game, state, h.view), true);
    assert.equal(h.timers[0].delay, 2300);
    assert.equal(h.notice(game, state, h.view), true);
    assert.equal(h.timers.length, 1);
    h.timers[0].callback();
    assert.equal(h.refreshes, 1);
    assert.equal(h.notice(game, state, h.view), false);
    game.phase = "Ready";
    game.lastDeal = { deal: 1, firstOut: 1 };
    assert.equal(h.notice(game, state, h.view), false);
    assert.equal(h.timers.length, 1);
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
        if (opensDuringChoice) {
            game.phase = "Ready";
            game.lastDeal = { deal: 1, firstOut: 1 };
            assert.equal(h.notice(game, state, h.view), false);
            assert.equal(h.timers.length, 0);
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

const element = (tag, className, ...children) => ({
    tag, className, children, dataset: {},
    style: { values: {}, setProperty(name, value) { this.values[name] = value; } },
    classList: { toggle() {} },
    addEventListener(_name, listener) { this.click = listener; },
});

test("centre piles cannot be chosen until the celebration finishes", () => {
    const calls = [];
    const centreElement = loadFunction("centreElement", {
        selected: null,
        cardElement: (card) => ({ card, style: {} }),
        t: (text) => text,
        el: element,
        call: (...args) => { calls.push(args); return Promise.resolve(); },
        spit: { sessionId: "ABC" },
    });
    const game = {
        phase: "Choosing", chooser: 1, slap: false, claims: [null, null], onePile: null,
        piles: [{ top: "2C", count: 1 }, { top: "3C", count: 1 }],
    };
    const waiting = centreElement(game, {}, {}, false);
    assert.ok(waiting.children.every((button) => button.disabled));
    const ready = centreElement(game, {}, {}, true);
    assert.ok(ready.children.every((button) => !button.disabled));
    ready.children[0].click({ stopPropagation() {} });
    assert.deepEqual(calls, [["TakeSpitPile", "ABC", 1, 0]]);
});

test("in a slap the piles show their thickness and not their count, and a pile taken shows the icon of its player and cannot be tapped", () => {
    const slaps = [];
    const game = {
        phase: "Choosing", slap: true, chooser: null, claims: [null, 1], onePile: null,
        players: [{ seat: 0 }, { seat: 1 }],
        piles: [{ top: "2C", count: 7 }, { top: "3C", count: 90 }],
    };
    const globals = {
        selected: null,
        cardElement: (card) => ({ card, style: {} }),
        t: (text) => text,
        el: element,
        iconElement: (icon, className) => ({ icon, className }),
        playerOf: (g, seat) => g.players.find((p) => p.seat === seat),
        slapSeat: loadFunction("slapSeat", { playerOf: (g, seat) => g.players.find((p) => p.seat === seat) }),
        thickPile: loadFunction("thickPile", { el: element }),
        slapPile: (...args) => slaps.push(args),
    };
    const centreElement = loadFunction("centreElement", globals);
    const state = { seats: [{ icon: "🦊" }, { icon: "🐼" }] };

    const piles = centreElement(game, state, { mySeats: [0] }, false).children;
    const [free, taken] = piles;
    assert.equal(free.disabled, false);
    assert.equal(taken.disabled, true);
    assert.deepEqual(taken.children[0].children[0], { icon: "🐼", className: "icon spit-claim-icon" });
    assert.equal(free.children.length, 1, "no count under a pile");
    assert.equal(free.children[0].style.values["--thick"], "7");
    assert.equal(taken.children[1].style.values["--thick"], "52");

    free.click({ stopPropagation() {} });
    assert.deepEqual(slaps, [[0, 0, free]]);

    const watching = centreElement(game, state, { mySeats: [1] }, false).children;
    assert.ok(watching.every((button) => button.disabled), "a player who has taken a pile cannot tap another");
    const observing = centreElement(game, state, { mySeats: [] }, false).children;
    assert.ok(observing.every((button) => button.disabled));
});

test("a slap asks the user to tap a pile until they have taken one", () => {
    const statusText = loadFunction("statusText", {
        t: (text) => text,
        about: (_state, _view, _seat, text) => text,
        playerName: () => "Player",
        slapSeat: loadFunction("slapSeat", { playerOf: (g, seat) => g.players.find((p) => p.seat === seat) }),
    });
    const game = { phase: "Choosing", slap: true, claims: [null, null], players: [{ seat: 0 }, { seat: 1 }] };
    assert.equal(statusText(game, {}, { mySeats: [0], isMe: (s) => s === 0 }), "👉 Tap a centre pile");
    game.claims = [0, null];
    assert.equal(statusText(game, {}, { mySeats: [0], isMe: (s) => s === 0 }), "⏳ Taking the piles…");
    assert.equal(statusText(game, {}, { mySeats: [], isMe: () => false }), "⏳ Taking the piles…");
});

test("a pile tapped an instant too late shows Too slow! and the buzz, any other refusal shows nothing", async () => {
    const notes = [];
    const sounds = [];
    let failure = new Error("HubException: That pile is taken");
    const slapPile = loadFunction("slapPile", {
        ready: Promise.resolve(),
        connection: { invoke: () => Promise.reject(failure) },
        spit: { sessionId: "ABC" },
        errorText: (err) => err.message.replace("HubException: ", ""),
        t: (text) => text,
        playGameSound: (name) => sounds.push(name),
        tooSlow: (rect) => notes.push(rect),
    });
    const button = { getBoundingClientRect: () => ({ left: 1 }) };
    slapPile(0, 1, button);
    await new Promise((resolve) => setTimeout(resolve, 0));
    assert.deepEqual([notes, sounds], [[{ left: 1 }], ["wrong"]]);

    failure = new Error("HubException: You have taken a pile");
    slapPile(0, 1, button);
    await new Promise((resolve) => setTimeout(resolve, 0));
    assert.deepEqual([notes.length, sounds.length], [1, 1]);
});

test("a stock card moves onto the same rank only when the game allows it", () => {
    const canMove = loadFunction("canMove", {
        playerOf: (g, seat) => g.players.find((p) => p.seat === seat),
        sameRank: (a, b) => a.slice(0, -1) === b.slice(0, -1),
    });
    const stock = [{ faceUp: [], faceDown: 0 }, { faceUp: ["5♦"], faceDown: 0 }];
    const game = (sameRankMoves) => ({ phase: "Playing", sameRankMoves, players: [{ seat: 0, stock }] });
    const source = { seat: 0, card: "5♣", from: 2 };
    assert.equal(canMove(game(false), source, 0, 0), true, "an empty place");
    assert.equal(canMove(game(false), source, 0, 1), false);
    assert.equal(canMove(game(true), source, 0, 1), true);
});
