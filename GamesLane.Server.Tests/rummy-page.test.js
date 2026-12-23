"use strict";

const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const test = require("node:test");
const vm = require("node:vm");

const source = fs.readFileSync(path.join(__dirname, "..", "GamesLane.Server", "wwwroot", "rummy.js"), "utf8").replace(/\r\n/g, "\n");

function loadFunction(name) {
    const start = source.indexOf(`function ${name}(`);
    assert.notEqual(start, -1, `${name} is defined in rummy.js`);
    const end = source.indexOf("\n}\n", start);
    const context = {};
    vm.runInNewContext(`${source.slice(start, end + 2)}\nthis.testFunction = ${name};`, context);
    return context.testFunction;
}

test("a Rummy turn's cards are counted as 1 card or n cards", () => {
    const plays = loadFunction("plays");
    const say = (you, other) => `${you} | ${other}`;
    assert.equal(plays(say, { cards: 1 }, {}, "You played", "{name} played"), "You played 1 card | {name} played 1 card");
    assert.equal(plays(say, { cards: 3 }, {}, "You played", "{name} played", " and discarded {card}"),
        "You played {n} cards and discarded {card} | {name} played {n} cards and discarded {card}");
});

test("the cards a turn played stay marked until the next player does something", () => {
    const markedCards = loadFunction("markedCards");
    const lastPlayed = ["10♥#1", "J♥#1", "Q♥#1"];
    const marked = (changes) => markedCards({ phase: "Playing", changed: false, hasDrawn: false, played: [], lastPlayed,
        lastAction: { seat: 0, kind: "Played", cards: 3 }, ...changes }).join(" ");
    const all = lastPlayed.join(" ");

    assert.equal(marked({}), all);
    assert.equal(marked({ lastAction: { kind: "Discarded", cards: 3 } }), all);
    assert.equal(marked({ lastAction: { kind: "TimedOut", cards: 3 } }), all);
    assert.equal(marked({ phase: "RoundOver", hasDrawn: true }), all);

    // The next player changes the table (their own cards are marked), draws (Classic), or draws or passes to end the turn.
    assert.equal(marked({ changed: true, played: ["5♣#2"] }), "5♣#2");
    assert.equal(marked({ changed: true }), "");
    assert.equal(marked({ hasDrawn: true }), "");
    assert.equal(marked({ lastAction: { kind: "Drew", cards: 1 } }), "");
    assert.equal(marked({ lastAction: { kind: "Passed", cards: 0 } }), "");
    assert.equal(marked({ lastAction: { kind: "Discarded", cards: 0 } }), "");
    assert.equal(marked({ lastAction: null }), "");
});
