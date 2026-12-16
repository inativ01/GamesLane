"use strict";

const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const test = require("node:test");
const vm = require("node:vm");

const wwwroot = path.join(__dirname, "..", "GamesLane.Server", "wwwroot");
const source = fs.readFileSync(path.join(wwwroot, "speed.js"), "utf8").replace(/\r\n/g, "\n");
const race = fs.readFileSync(path.join(wwwroot, "race.js"), "utf8").replace(/\r\n/g, "\n");

function loadFunction(name, globals = {}) {
    const start = source.indexOf(`function ${name}(`);
    assert.notEqual(start, -1, `${name} is defined in speed.js`);
    const end = source.indexOf("\n}\n", start);
    assert.notEqual(end, -1, `${name} has a function body`);
    const context = { ...globals };
    vm.runInNewContext(`${source.slice(start, end + 2)}\nthis.testFunction = ${name};`, context);
    return context.testFunction;
}

// The rank rule of race.js, shared by Spit and Speed.
function raceFits() {
    const start = race.indexOf("const RANKS");
    const end = race.indexOf("\n\n", race.indexOf("const fits"));
    const context = {};
    vm.runInNewContext(`${race.slice(start, end)}\nthis.fits = fits;`, context);
    return context.fits;
}

const game = (phase, extra = {}) => ({
    phase,
    stuck: false,
    winner: null,
    piles: [{ top: "8♠", count: 1 }, { top: "A♠", count: 1 }],
    players: [{ seat: 0, called: false, hand: 5, draw: 15 }, { seat: 1, called: false, hand: 5, draw: 15 }],
    ...extra,
});

test("a card is one rank above or below, and the ace goes on the king or the two", () => {
    const fits = raceFits();
    assert.ok(fits("9♦", "8♠"));
    assert.ok(fits("7♦", "8♠"));
    assert.ok(fits("2♣", "A♠"));
    assert.ok(fits("K♣", "A♠"));
    assert.ok(!fits("8♦", "8♠"));
    assert.ok(!fits("K♣", "2♠"));
    assert.ok(!fits("5♣", null));
});

test("a card is sent only when it fits the pile it is put on while playing; otherwise it buzzes", () => {
    const sent = [];
    const sounds = [];
    const putCard = loadFunction("putCard", {
        fits: raceFits(),
        playQuietly: (source, pile) => sent.push([source.card, pile]),
        playGameSound: (name) => sounds.push(name),
    });
    const card = (text) => ({ seat: 0, card: text });

    assert.equal(putCard(game("Playing"), card("2♣"), 1), true);
    assert.equal(putCard(game("Playing"), card("2♣"), 0), false);
    assert.equal(putCard(game("Playing"), card("2♣"), null), false);
    assert.equal(putCard(game("Ready"), card("2♣"), 1), false);
    assert.deepEqual(sent, [["2♣", 1]]);
    assert.deepEqual(sounds, ["wrong", "wrong", "wrong"]);
});

test("the hand's cards can be tapped only while playing, and show as not playable before", () => {
    const element = (tag, className, ...children) => ({
        tag, className, children, dataset: {},
        classList: {
            names: new Set(),
            add(name) { this.names.add(name); },
            toggle(name, on) { if (on) this.names.add(name); else this.names.delete(name); },
        },
        addEventListener() {},
    });
    const handPanel = loadFunction("handPanel", {
        lifted: null,
        selected: { seat: 0, card: "3♣" },
        isSame: (a, b) => Boolean(a && b) && a.seat === b.seat && a.card === b.card,
        cardElement: (card) => element("span", "card", card),
        el: element,
        tapCard() {},
        draggable() {},
    });
    const hand = { seat: 0, cards: ["2♣", "3♣"] };

    const before = handPanel(game("Ready"), hand);
    const beforeCards = before.children[0].children.map((slot) => slot.children[0]);
    assert.ok(beforeCards.every((face) => face.tag === "span" && face.classList.names.has("unplayable")));

    const playing = handPanel(game("Playing"), hand);
    const buttons = playing.children[0].children.map((slot) => slot.children[0]);
    assert.deepEqual(buttons.map((b) => b.tag), ["button", "button"]);
    assert.deepEqual(buttons.map((b) => b.dataset.card), ["0:2♣", "0:3♣"]);
    assert.ok(buttons[1].children[0].classList.names.has("chosen"));
    assert.equal(playing.dataset.hand, "0");
});

test("the status asks the user to flip, waits for the other player, or names the winner", () => {
    const statusText = loadFunction("statusText", {
        t: (text, values = {}) => text.replace(/\{(\w+)\}/g, (_, key) => values[key]),
        about: (_state, view, seat, you, other) => (view.isMe(seat) ? you : other),
        playerName: (_state, seat) => `Player ${seat + 1}`,
    });
    const player = { isMe: (seat) => seat === 0, isPlayer: true };
    const observer = { isMe: () => false, isPlayer: false };

    assert.equal(statusText(game("Ready"), {}, player), "👉 Tap Flip! when you are ready");
    const waiting = game("Ready", { players: [{ seat: 0, called: true }, { seat: 1, called: false }] });
    assert.equal(statusText(waiting, {}, player), "⏳ Waiting for Player 2");
    assert.equal(statusText(game("Playing", { stuck: true }), {}, player), "👉 Nobody can play. Tap Flip!");
    assert.equal(statusText(game("Playing", { stuck: true }), {}, observer), "Nobody can play");
    assert.equal(statusText(game("Playing"), {}, observer), "⚡ Both players play at once");
    assert.equal(statusText(game("Over", { winner: 0 }), {}, player), "🏆 You win!");
});
