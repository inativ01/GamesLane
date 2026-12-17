"use strict";

const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const test = require("node:test");
const vm = require("node:vm");

const wwwroot = path.join(__dirname, "..", "GamesLane.Server", "wwwroot");
const source = fs.readFileSync(path.join(wwwroot, "spades.js"), "utf8").replace(/\r\n/g, "\n");

function loadFunction(name, globals = {}) {
    const start = source.indexOf(`function ${name}(`);
    assert.notEqual(start, -1, `${name} is defined in spades.js`);
    const end = source.indexOf("\n}\n", start);
    assert.notEqual(end, -1, `${name} has a function body`);
    const context = { ...globals };
    vm.runInNewContext(`${source.slice(start, end + 2)}\nthis.testFunction = ${name};`, context);
    return context.testFunction;
}

// el() and t() as in common.js and i18n.js, with elements as plain objects.
const el = (tag, className, ...content) => {
    const classes = new Set(className ? [className] : []);
    return { tag, content: content.flat().filter(Boolean), classes, classList: { toggle: (name, on) => (on ? classes.add(name) : classes.delete(name)) } };
};
const t = (text, values = {}) => text.replace(/\{(\w+)\}/g, (_, key) => String(values[key]));
const textOf = (node) => (typeof node === "string" ? node : node.content.map(textOf).join(" "));

const names = ["Ann", "Ben", "Cid", "Dot"];
const state = { seats: names.map((name) => ({ name })) };
const seatLabel = (s, seat) => el("span", "seat-label", names[seat]);
const TV_COMPASS = { 0: "South:", 1: "West:", 2: "North:", 3: "East:" };

function teamLines(game, team, bid) {
    const tvTeamItem = loadFunction("tvTeamItem", {
        el, t, seatLabel, playerOf: (g, seat) => g.players.find((p) => p.seat === seat), acting: (g) => [g.turn], TV_COMPASS,
    });
    const item = tvTeamItem(game, state, {}, team, bid);
    return { item, lines: item.content.map(textOf) };
}

const players = (overrides) => [0, 1, 2, 3].map((seat) => ({ seat, bid: 3, tricks: 2, ...overrides?.[seat] }));

test("spades on a TV: the top or left player first, each with its compass point; then the bid and points; then the tricks and bags", () => {
    const game = { phase: "Playing", turn: 1, players: players({ 1: { tricks: 4 } }) };
    const north = teamLines(game, { team: 0, seats: [0, 2], score: 60, bags: 1 }, "6");
    assert.equal(north.lines[0], "North: Cid");
    assert.equal(north.lines[1], "South: Ann");
    assert.equal(north.lines[2], "Bid: 6 Points: 60");
    assert.equal(north.lines[3], "Tricks: 4 Bags: 1");
    assert.equal(north.item.classes.has("turn"), false);
    const west = teamLines(game, { team: 1, seats: [3, 1], score: 120, bags: 2 }, "8");
    assert.equal(west.lines[0], "West: Ben");
    assert.equal(west.lines[1], "East: Dot");
    assert.equal(west.lines[2], "Bid: 8 Points: 120");
    assert.equal(west.lines[3], "Tricks: 6 Bags: 2");
    assert.equal(west.item.classes.has("turn"), true);
    assert.equal(west.item.classes.has("spades-team"), true);
});

test("spades on a TV: no tricks while bidding, and the team to act is the only one outlined", () => {
    const game = { phase: "Bidding", turn: 2, players: players() };
    const team = teamLines(game, { team: 0, seats: [0, 2], score: 0, bags: 0 }, "…");
    assert.equal(team.lines[3], "Bags: 0");
    assert.equal(team.item.classes.has("turn"), true);
    const other = teamLines({ ...game, turn: 1 }, { team: 0, seats: [0, 2], score: 0, bags: 0 }, "…");
    assert.equal(other.item.classes.has("turn"), false);
});
