"use strict";

const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const test = require("node:test");
const vm = require("node:vm");

const wwwroot = path.join(__dirname, "..", "GamesLane.Server", "wwwroot");
const source = fs.readFileSync(path.join(wwwroot, "five-dice.js"), "utf8").replace(/\r\n/g, "\n");

// A small element, enough for the scorecard: its classes, text, children and data.
function el(tag, className, ...children) {
    const classes = new Set((className ?? "").split(" ").filter(Boolean));
    return {
        tag,
        classes,
        classList: {
            add: (name) => classes.add(name),
            toggle: (name, on) => (on ? classes.add(name) : classes.delete(name)),
        },
        dataset: {},
        children: children.filter((child) => child !== null && child !== undefined),
        append(...more) { this.children.push(...more); },
        replaceChildren(...all) { this.children = all; },
        addEventListener() {},
    };
}

const flat = (node) => [node, ...(node.children ?? []).flatMap(flat)];

// Seat 0 plays: Ones used with 3, Twos used with 0, 12 possible in Fours, 0 possible in Fives, and nothing possible in the rest.
const filled = (values) => Array.from({ length: 13 }, (_, i) => values[i] ?? null);
const player = (seat, scores) => ({ seat, scores: filled(scores), upperTotal: 0, upperBonus: 0, fiveDiceBonus: 0, total: 0 });
const game = {
    turn: 0,
    isOver: false,
    winners: [],
    possibleScores: filled({ 3: 12, 4: 0 }),
    players: [player(0, { 0: 3, 1: 0 }), player(1, { 3: 8 })],
};

// Draws the scorecard with both players, as on a TV, and returns a function that finds a seat's box.
function drawCard({ canAct = false, rolling = false } = {}) {
    const tables = { "yz-upper": el("table"), "yz-lower": el("table") };
    const boxes = source.slice(source.indexOf("const BOXES"), source.indexOf("const boxName"));
    const start = source.indexOf("function renderCard(");
    const end = source.indexOf("\n}\n", start);
    assert.notEqual(start, -1, "renderCard is defined in five-dice.js");
    const context = { el, $: (id) => tables[id], t: (text) => text, seatLabel: () => el("span"), seatName: () => "", scoreBox() {} };
    vm.runInNewContext(`${boxes}\n${source.slice(start, end + 2)}\nthis.renderCard = renderCard;`, context);
    context.renderCard(game, {}, {}, canAct, rolling, game.players);
    const cells = Object.values(tables).flatMap(flat).filter((node) => node.tag === "td" && node.dataset.box);
    return (seat, box) => cells.find((cell) => cell.dataset.seat === String(seat) && cell.dataset.box === box);
}

test("a used box is marked in every player's column, also with a score of 0", () => {
    for (const options of [{}, { canAct: true }, { rolling: true }]) {
        const cell = drawCard(options);
        for (const [seat, box, score] of [[0, "Ones", "3"], [0, "Twos", "0"], [1, "Fours", "8"]]) {
            assert.ok(cell(seat, box).classes.has("used"), `seat ${seat}, ${box}`);
            assert.equal(cell(seat, box).textContent, score);
        }
    }
});

test("a watcher sees the possible scores as outlined previews, not as used boxes or buttons", () => {
    const cell = drawCard();
    for (const [box, score, zero] of [["Fours", "12", false], ["Fives", "0", true]]) {
        const [option] = cell(0, box).children;
        assert.ok(!cell(0, box).classes.has("used"), box);
        assert.equal(option.tag, "span");
        assert.ok(option.classes.has("preview"));
        assert.equal(option.classes.has("zero"), zero);
        assert.equal(option.children[0], score);
    }
});

test("the player to play taps the possible scores, which are not used boxes either", () => {
    const cell = drawCard({ canAct: true });
    for (const box of ["Fours", "Fives"]) {
        assert.ok(!cell(0, box).classes.has("used"), box);
        assert.equal(cell(0, box).children[0].tag, "button");
        assert.ok(!cell(0, box).children[0].classes.has("preview"));
    }
});

test("an open box with nothing to show stays blank, as do the possible scores while the dice roll", () => {
    const blank = (cell) => cell.children.length === 0 && cell.textContent === undefined && !cell.classes.has("used");
    assert.ok(blank(drawCard()(0, "Sixes")));
    assert.ok(blank(drawCard()(1, "Ones")));
    assert.ok(blank(drawCard({ rolling: true })(0, "Fours")));
});
