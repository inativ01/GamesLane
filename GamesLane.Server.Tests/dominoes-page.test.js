"use strict";

const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const test = require("node:test");
const vm = require("node:vm");

const source = fs.readFileSync(path.join(__dirname, "..", "GamesLane.Server", "wwwroot", "dominoes.js"), "utf8").replace(/\r\n/g, "\n");

function loadFunction(name, globals) {
    const start = source.indexOf(`function ${name}(`);
    const end = source.indexOf("\n}\n", start);
    assert.ok(start >= 0 && end >= 0);
    const context = vm.createContext(globals);
    vm.runInContext(`${source.slice(start, end + 2)}\nthis.fn = ${name};`, context);
    return context;
}

test("a tile with one destination plays immediately; multiple destinations select and deselect it", () => {
    const sent = [];
    let refreshes = 0;
    const context = loadFunction("pickTile", {
        chosen: { seat: null, tile: null },
        send: (...args) => sent.push(args),
        dominoes: { refresh: () => refreshes++ },
    });
    const one = { seat: 0, moves: [{ tile: "1-2", target: 1 }] };
    context.fn(one, "1-2");
    assert.deepEqual(sent, [["PlayTile", 0, "1-2", 1]]);
    const multiple = { seat: 0, moves: [{ tile: "1-2", target: 0 }, { tile: "1-2", target: 1 }] };
    context.fn(multiple, "1-2");
    assert.equal(context.chosen.tile, "1-2");
    context.fn(multiple, "1-2");
    assert.equal(context.chosen.tile, null);
    assert.equal(refreshes, 2);
});

test("dragging to a highlighted tile chooses its nearest available side", () => {
    const buttonHandlers = {};
    const listeners = {};
    const sent = [];
    let refreshed = 0;
    const ghost = { classList: { add() {} }, style: {}, remove() {} };
    const face = {
        getBoundingClientRect: () => ({ left: 10, top: 20 }),
        cloneNode: () => ghost,
    };
    const slot = {
        dataset: { dominoTargets: "0,1" },
        getBoundingClientRect: () => ({ left: 0, right: 100, top: 0, bottom: 40 }),
        closest() { return this; },
    };
    const context = loadFunction("wireTileDrag", {
        chosen: { seat: null, tile: null },
        suppressClick: false,
        dominoes: { refresh: () => refreshed++ },
        document: { body: { append() {} }, elementFromPoint: () => slot },
        getComputedStyle: () => ({ fontSize: "16px" }),
        addEventListener: (name, handler) => { listeners[name] = handler; },
        removeEventListener: (name) => { delete listeners[name]; },
        setTimeout() {},
        send: (...args) => sent.push(args),
    });
    const button = { addEventListener: (name, handler) => { buttonHandlers[name] = handler; } };
    context.fn(button, face, { seat: 2 }, "1-2");
    buttonHandlers.pointerdown({ button: 0, isPrimary: true, pointerId: 7, clientX: 10, clientY: 20 });
    listeners.pointermove({ pointerId: 7, clientX: 30, clientY: 20, preventDefault() {} });
    assert.equal(context.chosen.tile, "1-2");
    listeners.pointerup({ pointerId: 7, clientX: 98, clientY: 20 });
    assert.deepEqual(sent, [["PlayTile", 2, "1-2", 1]]);
    assert.equal(refreshed, 1);
    assert.equal(context.suppressClick, true);
});

test("the board fitter keeps the board inside the available width and height", () => {
    let unit = 24;
    const board = {
        style: { setProperty: (_name, value) => { unit = parseFloat(value); } },
        getBoundingClientRect: () => ({ top: 100, bottom: 100 + unit * 10 }),
    };
    const screen = {
        hidden: false,
        style: { removeProperty() {} },
        getBoundingClientRect: () => ({ top: 50, bottom: 100 + unit * 10 + 140, height: 190 + unit * 10 }),
    };
    const elements = {
        "game-screen": screen,
        "dominoes-board": { firstElementChild: board, clientWidth: 300 },
        "dominoes-hands": { getBoundingClientRect: () => ({ bottom: 100 + unit * 10 + 140 }) },
    };
    const context = loadFunction("fitDominoesBoard", {
        $: (id) => elements[id],
        tvDisplay: false,
        currentGame: { board: { width: 20, height: 10 } },
        screenBottom: () => 600,
    });
    context.fn();
    assert.equal(unit, 15);
    assert.ok(unit * 20 <= 300);
    assert.ok(100 + unit * 10 + 140 <= 600);
});

test("a crowded TV scales the whole game instead of reducing the board to a sliver", () => {
    let unit = 24;
    const board = {
        style: { setProperty: (_name, value) => { unit = parseFloat(value); } },
        getBoundingClientRect: () => ({ top: 100, bottom: 100 + unit * 10 }),
    };
    const screen = {
        hidden: false,
        style: { removeProperty() {} },
        getBoundingClientRect: () => ({ top: 50, bottom: 100 + unit * 10 + 800, height: 850 + unit * 10 }),
    };
    const context = loadFunction("fitDominoesBoard", {
        $: (id) => ({ "game-screen": screen, "dominoes-board": { firstElementChild: board, clientWidth: 600 } })[id],
        tvDisplay: true,
        currentGame: { board: { width: 20, height: 10 } },
        screenBottom: () => 600,
    });
    context.fn();
    assert.equal(unit, 12);
    assert.ok(Number(screen.style.zoom) < 1);
});

test("the open-end counter appears only in All Fives and shows non-scoring sums", () => {
    const counter = {};
    const context = loadFunction("renderEndSum", {
        $: () => counter,
        t: (_key, values) => `Open ends: ${values.n}`,
    });
    context.fn({ style: "AllFives", openEndSum: 7 });
    assert.equal(counter.hidden, false);
    assert.equal(counter.textContent, "Open ends: 7");
    context.fn({ style: "Draw", openEndSum: 7 });
    assert.equal(counter.hidden, true);
});
