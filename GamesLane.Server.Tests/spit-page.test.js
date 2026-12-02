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

test("the Spit table fitter sizes the table to the width inside its padding and the height down to the screen's bottom", () => {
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
            { getBoundingClientRect: () => ({ width: 100 * fit }) },
            { getBoundingClientRect: () => ({ width: 500 * fit }) },
        ],
        getBoundingClientRect() { return { bottom: 400 * fit }; },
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
    assert.ok(table.getBoundingClientRect().bottom <= 700);
    assert.ok(fit > 1.7, "a TV's table reaches the screen's bottom");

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
