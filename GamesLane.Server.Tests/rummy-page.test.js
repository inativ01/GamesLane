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

test("Rummy shows a playing card, or with tiles its number over its suit", () => {
    const start = source.indexOf("const RANKS =");
    const constants = source.slice(start, source.indexOf("\n", start));
    const names = source.slice(source.indexOf("const faceOf ="), source.indexOf("const isClassic ="));
    const at = source.indexOf("function pieceElement(");
    const code = source.slice(at, source.indexOf("\n}\n", at) + 2);
    const el = (tag, className, text) => ({ classes: className.split(" "), text, children: [], attributes: {},
        get classList() { return { add: (name) => this.classes.push(name) }; },
        append(...children) { this.children.push(...children); },
        setAttribute(name, value) { this.attributes[name] = value; } });
    const load = (tiles) => vm.runInNewContext(`let currentGame = { tiles: ${tiles} };\n${constants}\n${names}\n${code}\npieceElement`, {
        el, t: (text) => text, cardElement: (face) => `card ${face}`, suitShape: (suit) => suit, SUIT_CLASSES: { "♥": "hearts", "♠": "spades" },
    });

    assert.equal(load(false)("K♥"), "card K♥");
    const piece = load(true);
    for (const [face, number] of [["A♥", "1"], ["10♥", "10"], ["J♥", "11"], ["Q♥", "12"], ["K♥", "13"]]) {
        const tile = piece(face);
        assert.deepEqual([tile.children[0].text, tile.children[1], tile.attributes["aria-label"]], [number, "♥", `${number}♥`]);
        assert.ok(tile.classes.includes("hearts"));
    }
    assert.equal(piece("JOKER").attributes["aria-label"], "Joker");
    assert.ok(piece().classes.includes("empty"));
});

test("a Rummy turn's cards are counted as 1 card or n cards", () => {
    const plays = loadFunction("plays");
    const say = (you, other) => `${you} | ${other}`;
    assert.equal(plays(say, { cards: 1 }, {}, "You played", "{name} played"), "You played 1 card | {name} played 1 card");
    assert.equal(plays(say, { cards: 3 }, {}, "You played", "{name} played", " and discarded {card}"),
        "You played {n} cards and discarded {card} | {name} played {n} cards and discarded {card}");
});
