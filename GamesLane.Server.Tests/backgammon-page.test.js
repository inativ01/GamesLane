"use strict";

const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const test = require("node:test");
const vm = require("node:vm");

const wwwroot = path.join(__dirname, "..", "GamesLane.Server", "wwwroot");
const read = (file) => fs.readFileSync(path.join(wwwroot, file), "utf8").replace(/\r\n/g, "\n");
const source = read("backgammon.js");
const common = read("common.js");

function functionSource(text, name) {
    const start = text.indexOf(`function ${name}(`);
    assert.notEqual(start, -1, `${name} is defined`);
    const end = text.indexOf("\n}\n", start);
    assert.notEqual(end, -1, `${name} has a function body`);
    return (text.slice(0, start).endsWith("async ") ? "async " : "") + text.slice(start, end + 2);
}

const moves = (...pairs) => pairs.map(([from, to]) => ({ from, to }));

// The page's moving functions, with a board element that records the moves sent. The server answers when `answer` is called.
function page(game, { fastPlay = false, smallerFirst = false } = {}) {
    const listeners = {};
    const sent = [];
    const context = {
        R: 25, OFF: 0, BAR: 25, performance, Math,
        selected: null, lifted: null, dropped: null, lastDragEnd: -Infinity, smallerFirst, moving: false, heldTaps: [],
        current: { game, canMove: true },
        userSettings: () => ({ fastPlay }),
        backgammon: { sessionId: "ABCDEF", refresh() {} },
        reducedMotion: () => true,
        checkerPlace: () => ({ x: 0, y: 0, unit: 1 }),
        checker() {},
        svg: () => ({ style: {}, removed: false, remove() { this.removed = true; } }),
        $: () => ({ setPointerCapture() {} }),
        document: { body: { append() {} }, elementFromPoint: () => context.under },
        addEventListener: (name, listener) => { listeners[name] = listener; },
        removeEventListener: (name) => { delete listeners[name]; },
        call: (method, id, seat, from, to) => {
            sent.push([method, seat, from, to]);
            return new Promise((resolve, reject) => { context.answer = { resolve, reject }; });
        },
    };
    const sendMove = source.match(/^const sendMove = .*$/m)[0];
    vm.runInNewContext([sendMove, ...["fastDice", "fastMove", "sendTapped", "pick", "startDrag", "returnChecker"].map((name) => functionSource(source, name))]
        .join("\n"), context);
    const point = (p) => ({ closest: () => (p === null ? null : { dataset: { target: String(p) } }) });
    return {
        context, sent,
        drag(from, to, end = "pointerup") {
            context.startDrag({ button: 0, isPrimary: true, pointerId: 1, clientX: 0, clientY: 0, target: point(from) });
            listeners.pointermove?.({ pointerId: 1, clientX: 50, clientY: 50 });
            context.under = point(to);
            listeners[end]?.({ type: end, pointerId: 1, clientX: 50, clientY: 50 });
        },
    };
}

const game = { turn: 0, diceLeft: [1, 3], legalMoves: moves([8, 7], [6, 5], [8, 5], [24, 21], [8, 4]) };

test("without fast play, a tap marks the places of a checker that has several, and moves one that has a single place", async () => {
    const { context, sent } = page(game);
    context.pick(8);
    assert.deepEqual([context.selected, sent], [8, []]);
    context.pick(4);
    assert.deepEqual([context.selected, sent], [null, [["MoveChecker", 0, 8, 4]]]);
    context.answer.resolve();
    await new Promise(setImmediate);
    context.pick(24);
    assert.deepEqual(sent[1], ["MoveChecker", 0, 24, 21]);
});

test("with fast play, a tap moves by the larger die, or by the smaller after switching the dice", () => {
    const larger = page(game, { fastPlay: true });
    larger.context.pick(8);
    assert.deepEqual(larger.sent, [["MoveChecker", 0, 8, 5]]);

    const smaller = page(game, { fastPlay: true, smallerFirst: true });
    smaller.context.pick(8);
    assert.deepEqual(smaller.sent, [["MoveChecker", 0, 8, 7]]);
});

test("with fast play, the other die is used when the first cannot move the checker, one die at a time", () => {
    const blocked = page({ turn: 0, diceLeft: [6, 2], legalMoves: moves([13, 11], [13, 5]) }, { fastPlay: true });
    blocked.context.pick(13);
    assert.deepEqual(blocked.sent, [["MoveChecker", 0, 13, 11]]);

    const doubles = page({ turn: 1, diceLeft: [2, 2, 2, 2], legalMoves: moves([13, 11], [13, 9], [13, 7]) }, { fastPlay: true });
    doubles.context.pick(13);
    assert.deepEqual(doubles.sent, [["MoveChecker", 1, 13, 11]]);
});

test("quick taps wait for the server's answer, and then move by the dice left", async () => {
    const { context, sent } = page({ turn: 0, diceLeft: [6, 4], legalMoves: moves([24, 18], [24, 20], [13, 7], [13, 9]) }, { fastPlay: true });
    context.pick(24);
    context.pick(13);
    assert.deepEqual(sent, [["MoveChecker", 0, 24, 18]]);

    context.current = { game: { turn: 0, diceLeft: [4], legalMoves: moves([24, 20], [13, 9]) }, canMove: true };
    context.answer.resolve();
    await new Promise(setImmediate);
    assert.deepEqual(sent.slice(1), [["MoveChecker", 0, 13, 9]]);
});

test("with doubles, every quick tap moves a checker, one after the other", async () => {
    const { context, sent } = page({ turn: 0, diceLeft: [2, 2, 2, 2], legalMoves: moves([13, 11], [13, 9]) }, { fastPlay: true });
    for (let i = 0; i < 4; i++) context.pick(13);
    for (let i = 1; i <= 4; i++) {
        assert.equal(sent.length, i);
        context.answer.resolve();
        await new Promise(setImmediate);
    }
    assert.equal(sent.length, 4);
});

test("quick taps after a move the server refuses are dropped", async () => {
    const { context, sent } = page(game, { fastPlay: true });
    context.pick(8);
    context.pick(24);
    context.answer.reject(new Error("refused"));
    await new Promise(setImmediate);
    assert.equal(sent.length, 1);
    context.pick(24);
    assert.equal(sent.length, 2);
});

test("with fast play, a checker is borne off by a die higher than its point", () => {
    const { context, sent } = page({ turn: 0, diceLeft: [5, 1], legalMoves: moves([3, 2], [3, 0]) }, { fastPlay: true });
    context.pick(3);
    assert.deepEqual(sent, [["MoveChecker", 0, 3, 0]]);
});

test("a dragged checker moves exactly where it is dropped, with fast play too", () => {
    for (const fastPlay of [false, true]) {
        const { context, sent, drag } = page(game, { fastPlay });
        drag(8, 4);
        assert.deepEqual(sent, [["MoveChecker", 0, 8, 4]]);
        assert.equal(context.dropped.to, 4);
        // Nothing else moves until the server answers.
        context.pick(6);
        assert.equal(sent.length, 1);
    }
});

test("a checker dropped where it cannot go, or whose drag is cancelled, goes back", () => {
    for (const [to, end] of [[12, "pointerup"], [null, "pointerup"], [5, "pointercancel"]]) {
        const { context, sent, drag } = page(game);
        drag(8, to, end);
        assert.deepEqual(sent, []);
        assert.deepEqual([context.selected, context.lifted, context.dropped], [null, null, null]);
    }
});

test("a checker goes back when the server refuses the move", async () => {
    const { context, drag } = page(game);
    drag(8, 5);
    const { ghost } = context.dropped;
    context.answer.reject(new Error("refused"));
    await new Promise(setImmediate);
    assert.ok(ghost.removed);
    assert.deepEqual([context.lifted, context.dropped], [null, null]);
});

test("a checker that cannot move is not dragged", () => {
    const { context, sent, drag } = page(game);
    drag(13, 10);
    assert.deepEqual([sent, context.lifted], [[], null]);
});

test("a guest's fast play is off until turned on, and is kept in the browser", () => {
    const settings = (saved) => {
        const context = {
            tvDisplay: false, account: null, SETTINGS_KEY: "settings",
            localStorage: { getItem: () => (saved ? JSON.stringify(saved) : null) },
        };
        vm.runInNewContext(functionSource(common, "userSettings"), context);
        return context.userSettings();
    };
    assert.equal(settings(null).fastPlay, false);
    assert.equal(settings({ chat: false }).fastPlay, false);
    assert.equal(settings({ fastPlay: true }).fastPlay, true);
});
