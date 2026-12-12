"use strict";

const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const test = require("node:test");
const vm = require("node:vm");

const source = fs.readFileSync(path.join(__dirname, "..", "GamesLane.Server", "wwwroot", "canasta.js"), "utf8").replace(/\r\n/g, "\n");

function loadFunction(name, globals = {}) {
    const start = source.indexOf(`function ${name}(`);
    assert.notEqual(start, -1, `${name} is defined in canasta.js`);
    const end = source.indexOf("\n}\n", start);
    assert.notEqual(end, -1, `${name} has a function body`);
    const context = { ...globals };
    vm.runInNewContext(`${source.slice(start, end + 2)}\nthis.testFunction = ${name};`, context);
    return context.testFunction;
}

function loadDrawState() {
    const definitions = ["newlyDrawnCards", "updateDrawnCards"].map((name) => {
        const start = source.indexOf(`function ${name}(`);
        const end = source.indexOf("\n}\n", start);
        assert.ok(start >= 0 && end >= 0);
        return source.slice(start, end + 2);
    }).join("\n");
    const context = vm.createContext({
        canastaActionKey: null,
        handCardSnapshots: new Map(),
        drawnCards: new Set(),
    });
    vm.runInContext(`${definitions}\nthis.updateDrawnCards = updateDrawnCards;`, context);
    return context;
}

test("the Canasta Joker uses a jester illustration and a vertical word label", () => {
    const element = { children: [], replaceChildren(...children) { this.children = children; } };
    const svgElement = (tag, attributes, ...children) => ({ tag, attributes, children });
    const canastaJesterElement = loadFunction("canastaJesterElement", { svgElement });
    const canastaCardElement = loadFunction("canastaCardElement", {
        canastaCardFace: (card) => card.split("#")[0],
        cardElement: (face, style) => {
            assert.equal(face, "JOKER");
            assert.equal(style, "Classic");
            return element;
        },
        canastaJesterElement,
        el: (tag, className, text) => ({ tag, className, text }),
    });

    canastaCardElement("JOKER#2");

    const [jester, label] = element.children;
    assert.equal(jester.tag, "svg");
    assert.equal(jester.attributes.class, "canasta-jester");
    assert.equal(jester.attributes.viewBox, "0 0 100 120");
    assert.ok(jester.children.some(({ tag }) => tag === "ellipse"));
    assert.ok(jester.children.every(({ tag }) => tag !== "rect"));
    assert.equal(label.className, "canasta-joker-word");
    assert.equal(label.text, "JOKER");
});

test("Canasta standard cards use the bundled artwork", () => {
    const canastaCardImagePath = loadFunction("canastaCardImagePath");
    const suits = ["♣", "♦", "♥", "♠"];
    const ranks = ["2", "3", "4", "5", "6", "7", "8", "9", "10", "J", "Q", "K", "A"];

    for (const suit of suits) {
        for (const rank of ranks) {
            const assetPath = canastaCardImagePath(`${rank}${suit}`);
            assert.ok(fs.existsSync(path.join(__dirname, "..", "GamesLane.Server", "wwwroot", ...assetPath.split("/").slice(1))),
                `${assetPath} exists`);
        }
    }

    assert.throws(() => canastaCardImagePath("JOKER"), /Unknown Canasta card face/);

    const element = { children: [], replaceChildren(...children) { this.children = children; } };
    const canastaCardElement = loadFunction("canastaCardElement", {
        canastaCardFace: (card) => card.split("#")[0],
        cardElement: (face, style) => {
            assert.equal(face, "Q♦");
            assert.equal(style, "Classic");
            return element;
        },
        canastaCardImagePath,
        el: (tag, className) => ({ tag, className }),
    });

    canastaCardElement("Q♦#2");

    assert.deepEqual(element.children, [{
        tag: "img",
        className: "canasta-card-art",
        src: "/images/cards/canasta/queen_of_diamonds.png",
        alt: "",
        draggable: false,
    }]);
});

test("a stock draw highlights each card added to the hand", () => {
    const newlyDrawnCards = loadFunction("newlyDrawnCards");
    const added = Array.from(newlyDrawnCards(
        { kind: "Drew" },
        new Set(["7♥#1", "7♥#2"]),
        ["7♥#1", "7♥#2", "A♣#1", "JOKER#2"],
    ));

    assert.deepEqual(added, ["A♣#1", "JOKER#2"]);
});

test("the highlight waits for the private hand update after a public draw action", () => {
    const context = loadDrawState();
    const state = { gameNumber: 1 };
    const previousCards = ["7♥#1"];
    const view = { private: { hands: [{ seat: 0, cards: previousCards }] } };

    context.updateDrawnCards(
        { roundNumber: 1, actions: 3, lastAction: { seat: 0, kind: "Discarded" } },
        state,
        view,
    );
    const draw = { roundNumber: 1, actions: 4, lastAction: { seat: 0, kind: "Drew" } };
    context.updateDrawnCards(draw, state, view);
    assert.deepEqual(Array.from(context.drawnCards), []);

    view.private.hands[0].cards = ["7♥#1", "A♣#1", "JOKER#2"];
    context.updateDrawnCards(draw, state, view);
    assert.deepEqual(Array.from(context.drawnCards), ["A♣#1", "JOKER#2"]);
});

test("a red three replacement is highlighted, but unrelated hand additions are not", () => {
    const newlyDrawnCards = loadFunction("newlyDrawnCards");
    const previous = new Set(["3♥#1", "9♠#1"]);

    assert.deepEqual(
        Array.from(newlyDrawnCards({ kind: "PlayedRedThree" }, previous, ["9♠#1", "Q♦#1"])),
        ["Q♦#1"],
    );
    assert.deepEqual(
        Array.from(newlyDrawnCards({ kind: "TookDiscard" }, previous, ["9♠#1", "Q♦#1"])),
        [],
    );
});
