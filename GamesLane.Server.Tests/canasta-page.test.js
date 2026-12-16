"use strict";

const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const test = require("node:test");
const vm = require("node:vm");

const source = fs.readFileSync(path.join(__dirname, "..", "GamesLane.Server", "wwwroot", "canasta.js"), "utf8").replace(/\r\n/g, "\n");
const commonSource = fs.readFileSync(path.join(__dirname, "..", "GamesLane.Server", "wwwroot", "common.js"), "utf8").replace(/\r\n/g, "\n");
const finalCardSource = fs.readFileSync(path.join(__dirname, "..", "GamesLane.Server", "wwwroot", "final-card.js"), "utf8").replace(/\r\n/g, "\n");

function loadFunction(name, globals = {}, code = source) {
    const start = code.indexOf(`function ${name}(`);
    assert.notEqual(start, -1, `${name} is defined in canasta.js`);
    const end = code.indexOf("\n}\n", start);
    assert.notEqual(end, -1, `${name} has a function body`);
    const context = { ...globals };
    vm.runInNewContext(`${code.slice(start, end + 2)}\nthis.testFunction = ${name};`, context);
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

function loadCanastaInteraction(call = () => Promise.resolve()) {
    const nodes = new Map();
    const element = (tag, className, ...children) => ({
        tag, className, children, hidden: false, disabled: false, _value: "", selected: false,
        get value() { return this._value; },
        set value(value) { this._value = value; },
        append(child) {
            this.children.push(child);
            if (this.tag === "select" && !this.selected) {
                this._value = child.value;
                this.selected = true;
            }
        },
        replaceChildren(...items) {
            this.children = [];
            this._value = "";
            this.selected = false;
            for (const item of items) this.append(item);
        },
    });
    const $ = (id) => {
        if (!nodes.has(id)) nodes.set(id, element(id === "canasta-rank" ? "select" : "div", ""));
        return nodes.get(id);
    };
    const context = vm.createContext({
        $, el: element, t: (text) => text, call, canasta: { sessionId: "test", refresh() {} },
        ResizeObserver: class { observe() {} },
        addFitter() {},
        matchMedia: () => ({ matches: false, addEventListener() {} }),
    });
    const end = source.indexOf('const canasta = startSessionPage(');
    assert.notEqual(end, -1);
    vm.runInContext(`${source.slice(0, end)}
        this.interaction = {
            toggle: toggleCanastaCardSelection,
            sync: syncCanastaSelection,
            render: renderCanastaActions,
            chosen: canastaChosenWildRanks,
            send: sendCanasta,
            select(seat, cards) { selectedSeat = seat; selectedCards = new Set(cards); selectionVersion++; },
            state(game, view) { currentGame = game; currentView = view; },
            selected() { return [...selectedCards]; },
        };`, context);
    return { ...context.interaction, $ };
}

test("selecting multiple natural ranks retains both groups, while wild cards are individual", () => {
    const ui = loadCanastaInteraction();
    const hand = { seat: 0, cards: ["A♦#1", "A♥#1", "K♣#1", "K♠#1", "2♣#1", "JOKER#1"] };
    const game = { turn: 0 };
    const view = { private: { hands: [hand] } };
    ui.state(game, view);

    ui.toggle(hand, "A♦#1");
    ui.toggle(hand, "2♣#1");
    assert.deepEqual(Array.from(ui.selected()), ["A♦#1", "A♥#1", "2♣#1"]);
    ui.toggle(hand, "K♣#1");
    assert.deepEqual(Array.from(ui.selected()), ["A♦#1", "A♥#1", "2♣#1", "K♣#1", "K♠#1"]);
    ui.toggle(hand, "JOKER#1");
    assert.deepEqual(Array.from(ui.selected()), ["A♦#1", "A♥#1", "2♣#1", "K♣#1", "K♠#1", "JOKER#1"]);
});

test("red threes are selected and locked on the active turn", () => {
    const ui = loadCanastaInteraction();
    const hand = { seat: 0, cards: ["3♦#1", "3♥#1", "A♣#1"], canPlayRedThree: true };
    const game = { turn: 0 };
    const view = { private: { hands: [hand] } };
    ui.state(game, view);
    ui.select(0, ["A♣#1"]);
    ui.sync(game, view);
    assert.deepEqual(Array.from(ui.selected()), ["3♦#1", "3♥#1"]);
    ui.toggle(hand, "3♦#1");
    ui.toggle(hand, "A♣#1");
    assert.deepEqual(Array.from(ui.selected()), ["3♦#1", "3♥#1"]);
    hand.cards = ["A♣#1", "K♣#1"];
    hand.canPlayRedThree = false;
    ui.sync(game, view);
    assert.deepEqual(Array.from(ui.selected()), []);
});

test("while taking the discard pile its top card stays selected, and Undo replaces Discard", () => {
    const ui = loadCanastaInteraction();
    const hand = { seat: 0, cards: ["7♣#1", "7♦#1", "7♥#1", "K♣#1"], canMeld: true, canDiscard: false,
        canUndoTakingDiscard: true, takingDiscardCard: "7♣#1", faceDownCards: 5 };
    const game = { turn: 0, teams: [{ seats: [0, 2], melds: [] }, { seats: [1, 3], melds: [] }] };
    const view = { private: { hands: [hand] } };
    ui.state(game, view);

    ui.sync(game, view);
    assert.deepEqual(Array.from(ui.selected()), ["7♣#1"]);
    ui.toggle(hand, "7♣#1");
    assert.deepEqual(Array.from(ui.selected()), ["7♣#1"]);
    ui.toggle(hand, "7♦#1");
    assert.deepEqual(Array.from(ui.selected()).sort(), ["7♣#1", "7♦#1", "7♥#1"].sort());

    ui.render(game, view);
    assert.equal(ui.$("canasta-undo-take").hidden, false);
    assert.equal(ui.$("canasta-meld").hidden, false);
    ui.select(0, ["K♣#1"]);
    ui.render(game, view);
    assert.equal(ui.$("canasta-discard-card").hidden, true);

    hand.canUndoTakingDiscard = false;
    hand.takingDiscardCard = null;
    hand.canDiscard = true;
    ui.render(game, view);
    assert.equal(ui.$("canasta-undo-take").hidden, true);
    assert.equal(ui.$("canasta-discard-card").hidden, false);
});

test("while taking the discard pile the hand can be picked and the rest of the pile waits face down at its end", () => {
    const $ = handNodes();
    const renderHands = loadFunction("renderHands", {
        $, el: layoutElement, t: (text) => text, tvDisplay: false, canastaCardSort: (cards) => cards,
        selectedSeat: 0, selectedCards: new Set(["7♣#1"]), drawnCards: new Set(),
        renderCard: (card, selected, drawn, enabled) => ({ card, selected, enabled }), layoutCanastaCards: () => {},
        cardElement: () => "back",
    });

    renderHands({ turn: 0, phase: "Playing" }, { private: { hands: [{ seat: 0, cards: ["7♣#1", "K♣#1"], canMeld: true,
        takingDiscardCard: "7♣#1", faceDownCards: 2 }] } });

    const slots = $("canasta-hands").children[0].children[0]._slots;
    assert.deepEqual(JSON.parse(JSON.stringify(slots.slice(0, 2).map((slot) => slot.firstElementChild))), [
        { card: "7♣#1", selected: true, enabled: true },
        { card: "K♣#1", selected: false, enabled: true },
    ]);
    assert.deepEqual(JSON.parse(JSON.stringify(slots.slice(2).map((slot) => [slot.firstElementChild.className, slot.firstElementChild.children[0]]))), [
        ["canasta-card canasta-face-down", "back"],
        ["canasta-card canasta-face-down", "back"],
    ]);
});

test("meld and discard actions reflect cards and the team's existing melds", () => {
    const ui = loadCanastaInteraction();
    const hand = { seat: 0, canMeld: true, canDiscard: true };
    const view = { private: { hands: [hand] } };
    const game = { turn: 0, teams: [{ seats: [0, 2], melds: [] }, { seats: [1, 3], melds: [{ rank: 7, cards: ["7♣#1", "7♥#1", "7♠#1"] }] }] };

    ui.select(0, ["A♦#1", "A♥#1", "A♠#1"]);
    ui.render(game, view);
    assert.equal(ui.$("canasta-meld").hidden, false);
    assert.equal(ui.$("canasta-rank").hidden, true);
    assert.equal(ui.$("canasta-discard-card").hidden, true);

    ui.select(0, ["JOKER#1"]);
    ui.render(game, view);
    assert.equal(ui.$("canasta-meld").hidden, true);
    assert.equal(ui.$("canasta-rank").hidden, true);
    assert.equal(ui.$("canasta-no-meld").hidden, false);
    assert.equal(ui.$("canasta-discard-card").hidden, false);

    game.teams[0].melds = [
        { rank: 14, cards: ["A♣#1", "A♦#1", "A♥#1"] },
        { rank: 13, cards: ["K♣#1", "K♦#1", "K♥#1"] },
    ];
    ui.render(game, view);
    assert.equal(ui.$("canasta-rank").hidden, false);
    assert.deepEqual(ui.$("canasta-rank").children.map((option) => option.value), ["", "13", "14"]);
    assert.equal(ui.$("canasta-meld").disabled, true);
    ui.$("canasta-rank").value = "14";
    ui.render(game, view);
    assert.equal(ui.$("canasta-meld").hidden, false);
    assert.equal(ui.$("canasta-meld").disabled, false);

    game.teams[0].melds[0].cards.push("2♣#1", "2♦#1", "JOKER#2");
    ui.render(game, view);
    assert.equal(ui.$("canasta-rank").hidden, true);
    assert.equal(ui.$("canasta-meld").hidden, false);

    ui.select(0, ["A♦#1", "2♣#2"]);
    ui.render(game, view);
    assert.equal(ui.$("canasta-rank").hidden, true);
    assert.equal(ui.$("canasta-meld").hidden, false);
});

test("wildcard destinations include only ranks that make every selected group valid", () => {
    const ui = loadCanastaInteraction();
    const hand = { seat: 0, canMeld: true, canDiscard: true };
    const view = { private: { hands: [hand] } };
    const game = { turn: 0, teams: [{ seats: [0], melds: [] }] };
    const jacks = ["J♣#1", "J♦#1", "J♠#1"];
    const sixes = ["6♣#1", "6♦#1", "6♠#1"];

    ui.select(0, [...jacks, ...sixes]);
    ui.render(game, view);
    assert.equal(ui.$("canasta-meld").hidden, false);
    assert.equal(ui.$("canasta-rank").hidden, true);

    ui.select(0, [...jacks, ...sixes, "2♣#1"]);
    ui.render(game, view);
    assert.equal(ui.$("canasta-rank").hidden, false);
    assert.deepEqual(ui.$("canasta-rank").children.map((option) => option.value), ["", "6", "11"]);
    assert.equal(ui.$("canasta-meld").disabled, true);

    ui.select(0, [...jacks, ...sixes.slice(0, 2), "2♣#1"]);
    ui.render(game, view);
    assert.equal(ui.$("canasta-rank").hidden, true);
    assert.equal(ui.$("canasta-meld").hidden, false);

    game.teams[0].melds = [{ rank: 8, cards: ["8♣#1", "8♦#1", "8♥#1"] }];
    ui.select(0, [...jacks, ...sixes, "2♣#1"]);
    ui.render(game, view);
    assert.deepEqual(ui.$("canasta-rank").children.map((option) => option.value), ["", "6", "8", "11"]);
});

test("in Modern American wild cards are shared between melds only in a first meld", () => {
    const ui = loadCanastaInteraction();
    const hand = { seat: 0, canMeld: true };
    const view = { private: { hands: [hand] } };
    const team = { seats: [0, 2], hasMelded: false, melds: [] };
    const game = { turn: 0, variant: "ModernAmerican", teams: [team] };
    ui.state(game, view);

    ui.select(0, ["8♣#1", "8♦#1", "2♣#1", "9♣#1", "9♦#1", "JOKER#1"]);
    ui.render(game, view);
    assert.equal(ui.$("canasta-wilds").hidden, false);
    assert.deepEqual(ui.$("canasta-wilds").children[0].children[1].children.map((option) => option.value), ["", "8", "9"]);

    team.hasMelded = true;
    team.melds = [{ rank: 10, cards: ["10♣#1", "10♦#1", "10♥#1"] }];
    ui.render(game, view);
    assert.equal(ui.$("canasta-wilds").hidden, true);
});

test("two wild cards that can only go to one meld need no choice", () => {
    const ui = loadCanastaInteraction();
    const hand = { seat: 0, canMeld: true };
    const view = { private: { hands: [hand] } };
    const game = { turn: 0, teams: [{ seats: [0], melds: [] }] };

    ui.select(0, ["J♣#1", "J♦#1", "JOKER#1", "JOKER#2"]);
    ui.render(game, view);

    assert.equal(ui.$("canasta-wilds").hidden, true);
    assert.equal(ui.$("canasta-rank").hidden, true);
    assert.equal(ui.$("canasta-meld").hidden, false);
    assert.equal(ui.$("canasta-meld").disabled, false);
    assert.deepEqual(Array.from(ui.chosen(["J♣#1", "J♦#1", "JOKER#1", "JOKER#2"], game.teams[0])), [11, 11]);
});

test("wild cards that can be shared between melds are each given a meld", () => {
    const ui = loadCanastaInteraction();
    const hand = { seat: 0, canMeld: true };
    const view = { private: { hands: [hand] } };
    const game = { turn: 0, teams: [{ seats: [0], melds: [] }] };
    const cards = ["6♣#1", "6♦#1", "JOKER#1", "K♣#1", "K♦#1", "2♦#1"];

    ui.select(0, cards);
    ui.render(game, view);

    const choices = ui.$("canasta-wilds");
    assert.equal(choices.hidden, false);
    assert.equal(ui.$("canasta-rank").hidden, true);
    assert.deepEqual(choices.children.map((choice) => choice.children[0]), ["{card} counted as", "{card} counted as"]);
    assert.deepEqual(choices.children[0].children[1].children.map((option) => option.value), ["", "6", "13"]);
    assert.equal(ui.$("canasta-meld").hidden, false);
    assert.equal(ui.$("canasta-meld").disabled, true);

    choices.children[0].children[1].value = "13";
    choices.children[1].children[1].value = "6";
    ui.render(game, view);
    assert.equal(ui.$("canasta-meld").disabled, false);
    assert.equal(ui.$("canasta-wilds").children[0].children[1].value, "13");
    assert.deepEqual(Array.from(ui.chosen(cards, game.teams[0])), [13, 6]);

    game.teams[0].melds = [{ rank: 8, cards: ["8♣#1", "8♦#1", "8♥#1", "2♣#1", "JOKER#2"] }];
    ui.select(0, ["J♣#1", "J♦#1", "J♠#1", "6♣#1", "6♦#1", "6♠#1", "2♣#2", "JOKER#1"]);
    ui.render(game, view);
    assert.equal(ui.$("canasta-rank").hidden, true);
    assert.deepEqual(ui.$("canasta-wilds").children[0].children[1].children.map((option) => option.value), ["", "6", "8", "11"]);
});

test("failed actions preserve selection and successful actions do not erase newer choices", async () => {
    const requests = [];
    const ui = loadCanastaInteraction(() => new Promise((resolve, reject) => requests.push({ resolve, reject })));
    const hand = { seat: 0, cards: ["A♣#1", "A♥#1", "K♣#1"] };
    ui.state({ turn: 0 }, { private: { hands: [hand] } });
    ui.select(0, ["A♣#1", "A♥#1"]);
    ui.send("MeldCanastaCards", 0);
    requests.shift().reject(new Error("rejected"));
    await new Promise(setImmediate);
    assert.deepEqual(Array.from(ui.selected()), ["A♣#1", "A♥#1"]);

    ui.send("MeldCanastaCards", 0);
    ui.toggle(hand, "K♣#1");
    requests.shift().resolve();
    await new Promise(setImmediate);
    assert.deepEqual(Array.from(ui.selected()), ["A♣#1", "A♥#1", "K♣#1"]);
    ui.send("DiscardCanastaCard", 0);
    requests.shift().resolve();
    await new Promise(setImmediate);
    assert.deepEqual(Array.from(ui.selected()), []);
});

test("Byron Knoll cards and jokers have assets for both color schemes", () => {
    const bkCardImagePath = loadFunction("bkCardImagePath", {}, commonSource);
    const suits = ["♣", "♦", "♥", "♠"];
    const ranks = ["2", "3", "4", "5", "6", "7", "8", "9", "10", "J", "Q", "K", "A"];

    for (const colors of ["Four", "BlackRed"]) {
        for (const face of [...suits.flatMap((suit) => ranks.map((rank) => `${rank}${suit}`)), "JOKER"]) {
            const assetPath = bkCardImagePath(face, colors);
            assert.ok(fs.existsSync(path.join(__dirname, "..", "GamesLane.Server", "wwwroot", ...assetPath.split("/").slice(1))),
                `${assetPath} exists`);
        }
    }
    assert.notEqual(bkCardImagePath("JOKER", "Four"), bkCardImagePath("JOKER", "BlackRed"));
    assert.throws(() => bkCardImagePath("1♠", "Four"), /Unknown card face/);
});

test("shared cards render the selected style and color scheme", () => {
    const makeElement = (tag, className, ...children) => {
        const classes = new Set(className ? className.split(" ") : []);
        return {
            tag, children, classes,
            classList: {
                add: (name) => classes.add(name),
                toggle: (name, enabled) => enabled ? classes.add(name) : classes.delete(name),
            },
            append(...items) { this.children.push(...items); },
            setAttribute() {},
        };
    };
    const render = loadFunction("cardElement", {
        el: makeElement,
        t: (text) => text,
        bkCardImagePath: loadFunction("bkCardImagePath", {}, commonSource),
        SUIT_CLASSES: { "♣": "clubs" },
        RANK_LABELS: {},
        cardFace: () => ({}),
        suitShape: () => ({}),
    }, commonSource);

    const classic = render("Q♣", "Classic", "Four");
    assert.ok(classic.classes.has("bk-card"));
    assert.equal(classic.children[0].src, "/images/cards/bk/queen_of_clubs_four.png");
    assert.equal(classic.children[0].alt, "");
    const joker = render("JOKER", "Classic", "BlackRed");
    assert.equal(joker.children[0].src, "/images/cards/bk/black_joker.svg");
    const gamesLane = render("7♣", "New", "BlackRed");
    assert.ok(gamesLane.classes.has("two-color"));
    assert.ok(gamesLane.classes.has("clubs"));
    assert.equal(render("7♣", "New", "Four").classes.has("two-color"), false);
});

test("guest settings preserve a selected color scheme and default to four colors", () => {
    let stored = null;
    const settings = loadFunction("userSettings", {
        tvDisplay: false,
        account: null,
        SETTINGS_KEY: "settings",
        localStorage: { getItem: () => stored },
    }, commonSource);
    assert.equal(settings().cardColors, "Four");
    stored = JSON.stringify({ cards: "Classic", cardColors: "BlackRed" });
    assert.equal(settings().cardColors, "BlackRed");
    assert.equal(settings().cards, "Classic");
});

test("Canasta respects the selected style but forces black and red", () => {
    for (const style of ["New", "Classic"]) {
        const calls = [];
        const render = loadFunction("canastaCardElement", {
            canastaCardFace: (card) => card.split("#")[0],
            userSettings: () => ({ cards: style, cardColors: "Four" }),
            cardElement: (...args) => { calls.push(args); return {}; },
        });
        render("JOKER#2");
        render("Q♦#1");
        assert.deepEqual(calls, [["JOKER", style, "BlackRed"], ["Q♦", style, "BlackRed"]]);
    }
});

const layoutElement = (tag, className, ...children) => ({
    tag, className, children, dataset: {}, style: {},
    get firstElementChild() { return this.children[0]; },
    append(...items) { this.children.push(...items); },
    replaceChildren(...items) { this.children = items; },
});

// The hand's page elements: the hands, the area around them and the turn's buttons.
function handNodes() {
    const nodes = new Map();
    return (id) => {
        if (!nodes.has(id)) nodes.set(id, layoutElement("div", id));
        return nodes.get(id);
    };
}

test("Canasta hands put each card in a slot and lay the hand out", () => {
    const $ = handNodes();
    const root = $("canasta-hands");
    const laidOut = [];
    const renderHands = loadFunction("renderHands", {
        $,
        el: layoutElement,
        t: (text) => text,
        tvDisplay: false,
        canastaCardSort: (cards) => cards,
        selectedSeat: 0,
        selectedCards: new Set(["7♣#1"]),
        drawnCards: new Set(["A♥#1"]),
        renderCard: (card, selected, drawn, enabled) => ({ card, selected, drawn, enabled }),
        layoutCanastaCards: (cards) => laidOut.push(cards),
    });

    renderHands({ turn: 0, phase: "Playing" }, { private: { hands: [{ seat: 0, cards: ["7♣#1", "A♥#1"], canDiscard: true }] } });

    const panel = root.children[0];
    assert.deepEqual(panel.className.split(" "), ["my-hand", "rp-hand", "canasta-hand", "my-turn"]);
    const cards = panel.children[0];
    assert.ok(cards.className.split(" ").includes("canasta-cards"));
    assert.equal(laidOut.length, 1);
    assert.equal(laidOut[0], cards);
    assert.deepEqual([...cards._slots].map((slot) => slot.className), ["rp-slot", "rp-slot"]);
    assert.deepEqual([...cards._slots].map((slot) => ({ ...slot.firstElementChild })), [
        { card: "7♣#1", selected: true, drawn: false, enabled: true },
        { card: "A♥#1", selected: false, drawn: true, enabled: true },
    ]);
});

test("the hand can be tapped only after drawing, or at the start of a turn with red threes to replace", () => {
    const enabledFor = (hand) => {
        const $ = handNodes();
        const root = $("canasta-hands");
        const renderHands = loadFunction("renderHands", {
            $, el: layoutElement, t: (text) => text, tvDisplay: false, canastaCardSort: (cards) => cards,
            selectedSeat: null, selectedCards: new Set(), drawnCards: new Set(),
            renderCard: (card, selected, drawn, enabled) => ({ enabled }), layoutCanastaCards: () => {},
        });
        renderHands({ turn: 0 }, { private: { hands: [{ seat: 0, cards: ["7♣#1"], ...hand }] } });
        return root.children[0].children[0]._slots[0].firstElementChild.enabled;
    };

    assert.equal(enabledFor({ canDraw: true }), false);
    assert.equal(enabledFor({}), false);
    assert.equal(enabledFor({ canDiscard: true, canMeld: true }), true);
    assert.equal(enabledFor({ canPlayRedThree: true }), true);
});

test("the turn's buttons go in the panel of the seat to play, and each panel is titled only with several seats", () => {
    const $ = handNodes();
    const renderHands = loadFunction("renderHands", {
        $, el: layoutElement, t: (text, values) => `${text} ${values?.n ?? ""}`.trim(), tvDisplay: false,
        canastaCardSort: (cards) => cards, selectedSeat: null, selectedCards: new Set(), drawnCards: new Set(),
        renderCard: () => ({}), layoutCanastaCards: () => {},
    });

    renderHands({ turn: 2, phase: "Playing" }, { private: { hands: [{ seat: 0, cards: [] }, { seat: 2, cards: [] }] } });

    const [first, second] = $("canasta-hands").children;
    assert.equal(first.children[0].children[0], "Seat {n} 1");
    assert.ok(!first.children.includes($("canasta-hand-controls")));
    assert.equal(second.children.at(-1), $("canasta-hand-controls"));
    assert.ok(second.className.includes("my-turn") && !first.className.includes("my-turn"));
    assert.equal($("canasta-hand-area").hidden, false);
});

test("A TV hides the hand area and draws no hand, not even a private note", () => {
    const nodes = new Map();
    const $ = (id) => {
        if (!nodes.has(id)) nodes.set(id, layoutElement("div", ""));
        return nodes.get(id);
    };
    const renderHands = loadFunction("renderHands", {
        $, el: layoutElement, t: (text) => text, tvDisplay: true, canastaCardSort: (cards) => cards,
    });

    renderHands({ turn: 0 }, { private: null });

    assert.equal($("canasta-hand-area").hidden, true);
    assert.equal($("canasta-hands").children.length, 0);
});

test("on the player's turn, cards that cannot be picked yet are greyed and solid; on other turns they look as usual", () => {
    const element = () => ({
        attributes: {}, children: [], classes: new Set(),
        classList: { toggle(name, on) { on ? this.owner.classes.add(name) : this.owner.classes.delete(name); } },
        setAttribute(name, value) { this.attributes[name] = value; },
        append(child) { this.children.push(child); },
        addEventListener() {},
    });
    const make = () => { const item = element(); item.classList.owner = item; return item; };
    const renderCard = loadFunction("renderCard", {
        document: { createElement: make },
        t: (text) => text,
        canastaCardFace: (card) => card,
        canastaCardElement: make,
    });
    const face = (enabled, myTurn) => renderCard("7♣#1", false, false, enabled, myTurn, () => {}).children[0];

    assert.equal(renderCard("7♣#1", false, false, false, true, () => {}).disabled, true);
    assert.ok(face(false, true).classes.has("unplayable"));
    assert.ok(!face(false, false).classes.has("unplayable"));
    assert.ok(!face(true, true).classes.has("unplayable"));
});

test("after a round, the top table shows a line per team with its players, how it went out, the winners and the points", () => {
    const nodes = handNodes();
    let rows = null;
    const globals = {
        $: nodes,
        t: (text, values) => (values ? `${text} ${JSON.stringify(values)}` : text),
        seatLabel: (state, seat) => `seat ${seat}`,
        trickResult: (items) => { rows = JSON.parse(JSON.stringify(items)); return []; },
        CANASTA_SPECIAL_HANDS: { Straight: "Straight" },
        tvDisplay: false,
        canastaShownResult: loadFunction("canastaShownResult"),
    };
    globals.canastaResultRow = loadFunction("canastaResultRow", globals);
    const renderResult = loadFunction("renderResult", globals);
    const teams = [{ team: 0, seats: [0, 2] }, { team: 1, seats: [1, 3] }];
    const result = { round: 3, outSeat: 2, concealed: true, specialHand: null, points: [900, -150], scores: [5100, 2200] };

    renderResult({ phase: "GameOver", roundNumber: 3, teams, winners: [0, 2], lastResult: result }, {}, {});

    assert.equal(nodes("canasta-result").hidden, false);
    assert.deepEqual(rows.map((row) => row.who), [["seat 0", "seat 2"], ["seat 1", "seat 3"]]);
    assert.deepEqual(rows[0].tags.map(([text]) => text), ["Concealed out: 200 bonus points", "🏆 Winner"]);
    assert.deepEqual(rows[1].tags, []);
    assert.deepEqual(rows.map((row) => row.points), ['+900 · {n} points {"n":5100}', '-150 · {n} points {"n":2200}']);

    renderResult({ phase: "Playing", roundNumber: 4, teams, winners: [], lastResult: result }, {}, {});
    assert.equal(nodes("canasta-result").hidden, true);
});

function renderBottomTable(game, tvDisplay = false) {
    let table = null;
    const nodes = new Map();
    const turns = [];
    const withClassList = (tag, className, ...children) => {
        const item = layoutElement(tag, className, ...children);
        item.classList = { toggle: (name, on) => { if (on) turns.push(children[0]); } };
        return item;
    };
    const context = vm.createContext({
        el: withClassList,
        t: (text, values) => (values ? `${text} ${JSON.stringify(values)}` : text),
        seatLabel: (state, seat) => `seat ${seat}`,
        renderTrickTable: (view, key, ids, head, list) => { table = { head, list }; },
        canastaCardElement: (card) => `card ${card}`,
        canastaIsModern: () => false,
        rankName: (rank) => `rank ${rank}`,
        canastaCardFace: (card) => card.split("#")[0],
        canastaCardIsWild: (card) => /^(JOKER|2)/.test(card),
        TABLE_SHOWN_KEY: "canasta.tableShown",
        TABLE_IDS: {},
        tvDisplay,
        $: (id) => nodes.get(id) ?? nodes.set(id, { replaceChildren(...items) { this.children = items; } }).get(id),
        trickResult: (rows) => rows.map((row) => ({ result: row })),
        CANASTA_SPECIAL_HANDS: {},
    });
    const names = ["renderPlayers", "canastaMeldOrder", "canastaTopCard", "canastaMeldElement", "canastaShownResult", "canastaResultRow"];
    const definitions = names.map((name) => {
        const start = source.indexOf(`function ${name}(`);
        return source.slice(start, source.indexOf("\n}\n", start) + 2);
    });
    vm.runInContext(`${definitions.join("\n")}\nthis.render = renderPlayers;`, context);
    context.render(game, {}, {});
    return { ...table, turns, tvHead: nodes.get("canasta-tv-head").children };
}

test("the bottom table has a box per team: its players with their cards, the player to play outlined, its score, then its melds", () => {
    const table = renderBottomTable({
        players: 4, roundNumber: 2, target: 5000, phase: "Playing", turn: 1,
        playersState: [0, 1, 2, 3].map((seat) => ({ seat, team: seat % 2, cardCount: 11 + seat })),
        teams: [
            { team: 0, seats: [0, 2], score: 700, redThrees: [], melds: [] },
            { team: 1, seats: [1, 3], score: 120, redThrees: [],
                melds: [{ rank: 7, cards: ["7♥#1", "7♠#1", "7♣#1"], isCanasta: false, isNatural: true }] },
        ],
    });

    assert.equal(table.head, 'Round {n} {"n":2} · To {n} points {"n":5000}');
    assert.equal(table.list.length, 2);
    const [head, melds] = table.list[1].children;
    const [tag, first, second, score] = head.children;
    assert.equal(tag.children[0], 'Team {n} {"n":2}');
    assert.deepEqual(first.children[0], "seat 1");
    assert.equal(first.children[1].children[0], "🂠 12");
    assert.deepEqual(second.children[0], "seat 3");
    assert.equal(second.children[1].children[0], "🂠 14");
    assert.equal(score.children[0], '{points} points {"points":120}');
    assert.deepEqual(melds.children[0].children[0].children, ["card 7♥#1", "card 7♠#1", "card 7♣#1"]);
    assert.equal(melds.children[0].children[1].children[0], "×3");
    assert.deepEqual(table.turns, ["seat 1"]);
    assert.equal(table.list[0].children[1].children[0].children[0], "No melds yet");
});

test("a team's red 3's are shown as cards before its melds, and two players have no team tag", () => {
    const table = renderBottomTable({
        players: 2, roundNumber: 1, target: 5000, phase: "Playing", turn: 0,
        playersState: [{ seat: 0, team: 0, cardCount: 15 }, { seat: 1, team: 1, cardCount: 15 }],
        teams: [
            { team: 0, seats: [0], score: 0, redThrees: ["3♦#1", "3♥#2"], melds: [] },
            { team: 1, seats: [1], score: 0, redThrees: [], melds: [] },
        ],
    });

    const [head, melds] = table.list[0].children;
    assert.equal(head.children[0].children[0], "seat 0");
    assert.equal(melds.children.length, 1);
    const [label, cards] = melds.children[0].children;
    assert.equal(label.children[0], "Red 3's");
    assert.deepEqual(cards.children, ["card 3♦#1", "card 3♥#2"]);
    assert.equal(table.list[1].children[1].children[0].children[0], "No melds yet");
});

test("complete canastas come first, highlighted, as one card on a pile, then the other melds from most cards to fewest", () => {
    const sevens = ["7♣#1", "7♥#1", "7♠#1", "7♦#1", "7♣#2", "7♥#2", "7♠#2"];
    const table = renderBottomTable({
        players: 2, roundNumber: 1, target: 5000, phase: "Playing", turn: 0,
        playersState: [{ seat: 0, team: 0, cardCount: 5 }, { seat: 1, team: 1, cardCount: 9 }],
        teams: [
            { team: 0, seats: [0], score: 0, redThrees: ["3♦#1"], melds: [
                { rank: 9, cards: ["9♣#1", "9♥#1", "9♠#1"], isCanasta: false, isNatural: true },
                { rank: 8, cards: ["8♣#1", "8♠#1", "8♦#1", "2♣#1", "8♣#2"], isCanasta: false, isNatural: false },
                { rank: 7, cards: sevens, isCanasta: true, isNatural: true },
                { rank: 13, cards: ["K♣#1", "K♠#1", "JOKER#1", "K♥#1", "K♣#2", "K♠#2", "K♦#1"], isCanasta: true, isNatural: false },
                { rank: 3, cards: ["3♣#1", "3♠#1", "3♣#2"], isCanasta: false, isNatural: true },
            ] },
            { team: 1, seats: [1], score: 0, redThrees: [], melds: [] },
        ],
    });

    const items = table.list[0].children[1].children;
    assert.equal(items[0].children[0].children[0], "Red 3's");
    const [natural, mixed, eights, nines, threes] = items.slice(1);
    assert.equal(natural.className, "canasta-meld canasta-complete");
    assert.equal(natural.children[0].className, "canasta-meld-cards canasta-stack");
    assert.deepEqual(natural.children[0].children, ["card 7♥#1"]);
    assert.equal(natural.children.length, 2);
    assert.equal(natural.children[1].children[0], "×7");
    assert.deepEqual(mixed.children[0].children, ["card K♣#1"]);
    assert.equal(mixed.className, "canasta-meld canasta-complete");
    assert.equal(eights.className, "canasta-meld");
    assert.equal(eights.children[1].children[0], "×5");
    assert.equal(nines.children[1].children[0], "×3");
    assert.equal(threes.children[0].children[0], "Black 3's");
    assert.equal(threes.children[2].children[0], "×3");
});

function fitMelds(tv, fitsUpTo, widthFitsUpTo = Infinity) {
    const properties = new Map();
    const size = () => parseFloat(properties.get("--canasta-meld-card") ?? "12");
    const column = (fitsUpToHere) => ({
        clientHeight: 800, clientWidth: 600,
        get scrollHeight() { return size() <= fitsUpToHere ? 800 : 900; },
        get scrollWidth() { return size() <= widthFitsUpTo ? 600 : 700; },
    });
    const columns = [column(Infinity), column(fitsUpTo)];
    const teams = {
        querySelectorAll: () => columns,
        style: { setProperty: (name, value) => properties.set(name, value), removeProperty: (name) => properties.delete(name) },
    };
    const fit = loadFunction("fitCanastaMelds", {
        $: (id) => (id === "canasta-teams" ? teams : { hidden: false }),
        document: { querySelector: () => ({}) },
        getComputedStyle: () => ({ fontSize: "40px" }),
        tvDisplay: tv,
    });
    fit();
    return properties.get("--canasta-meld-card");
}

test("on a TV the melds' cards are as large as lets each team's column fit them, but no larger than the piles' cards", () => {
    assert.equal(fitMelds(false, 100), undefined);
    assert.equal(fitMelds(true, 100), "40px");
    const size = parseFloat(fitMelds(true, 25));
    assert.ok(size <= 25 && size > 24, `${size}`);
    const narrow = parseFloat(fitMelds(true, 100, 18));
    assert.ok(narrow <= 18 && narrow > 17, `${narrow}`);
});

// A card face for the pile tests: its text, and the classes it is given.
function face(text) {
    const classes = new Set();
    return { text, classes, classList: { toggle: (name, on) => (on ? classes.add(name) : classes.delete(name)) } };
}

function loadPiles(hand, game, selected = []) {
    const piles = layoutElement("div", "");
    const sent = [];
    const button = (tag, className, ...children) => ({
        ...layoutElement(tag, className, ...children),
        attributes: {},
        listeners: [],
        classList: { toggle() {} },
        setAttribute(name, value) { this.attributes[name] = value; },
        addEventListener(type, listener) { this.listeners.push(listener); },
    });
    const renderPiles = loadFunction("renderPiles", {
        $: () => piles,
        el: button,
        t: (text, values) => (values ? `${text} ${JSON.stringify(values)}` : text),
        handToAct: () => hand,
        canastaActionPending: false,
        cardElement: () => face("back"),
        canastaCardElement: face,
        drawCard: () => sent.push("draw"),
        takeDiscard: () => sent.push("take"),
        sendCanasta: (method, seat, card) => sent.push(`${method} ${seat} ${card}`),
        selectedSeat: selected.length ? hand?.seat : null,
        selectedCards: new Set(selected),
    });
    renderPiles(game, {});
    return { piles: piles.children, sent };
}

test("the top table shows the stock and the discard pile with their counts, both tappable at the start of the turn", () => {
    const { piles, sent } = loadPiles({ seat: 0, canDraw: true, canTakeDiscard: false },
        { deck: 40, discard: "7♣#1", discardCount: 3, discardFrozen: true });

    assert.equal(piles.length, 2);
    assert.deepEqual(piles.map((pile) => pile.children[0].text), ["back", "7♣#1"]);
    assert.ok(!piles[1].children[0].classes.has("faded"));
    assert.deepEqual(piles.map((pile) => pile.children[1].children[0]), ['{n} cards {"n":40}', '{n} cards {"n":3}']);
    assert.equal(piles[1].children[2].children[0], "Frozen");
    assert.deepEqual(piles.map((pile) => pile.disabled), [false, false]);
    for (const pile of piles) pile.listeners[0]();
    assert.deepEqual(sent, ["draw", "take"]);
});

test("the piles cannot be tapped once the player has drawn", () => {
    const { piles } = loadPiles({ seat: 0, canDraw: false, canMeld: true, canDiscard: true },
        { deck: 40, discard: null, discardCount: 0, discardFrozen: false });

    assert.deepEqual(piles.map((pile) => pile.disabled), [true, true]);
    assert.equal(piles[1].children.length, 2);
});

test("while a player takes the discard pile it shows only its rest face down, faded, and neither pile can be tapped", () => {
    const { piles } = loadPiles({ seat: 0, canDraw: false, canMeld: true, canUndoTakingDiscard: true },
        { deck: 40, discard: null, discardCount: 3, discardFrozen: false, takingDiscardSeat: 0 });

    assert.deepEqual(piles.map((pile) => pile.disabled), [true, true]);
    assert.equal(piles[1].children[0].text, "back");
    assert.ok(piles[1].children[0].classes.has("faded"));
    assert.equal(piles[1].children[1].children[0], '{n} cards {"n":3}');
});

test("while a player takes a discard pile of one card, the pile is empty", () => {
    const { piles } = loadPiles({ seat: 0, canDraw: false, canMeld: true, canUndoTakingDiscard: true },
        { deck: 40, discard: null, discardCount: 0, discardFrozen: false, takingDiscardSeat: 0 });

    assert.equal(piles[1].children[0].className, "card yaniv-no-card");
    assert.equal(piles[1].children[1].children[0], '{n} cards {"n":0}');
});

test("a player who must take the discard pile can tap only that pile", () => {
    const { piles } = loadPiles({ seat: 0, canDraw: false, canTakeDiscard: true },
        { deck: 40, discard: "7♣#1", discardCount: 1, discardFrozen: false });

    assert.deepEqual(piles.map((pile) => pile.disabled), [true, false]);
});

test("tapping the discard pile asks the server even when it cannot be taken, so the server's message shows", () => {
    const sent = [];
    const takeDiscard = loadFunction("takeDiscard", { sendCanasta: (...args) => sent.push(args) });

    takeDiscard({ seat: 1, canDraw: true, canTakeDiscard: false });
    takeDiscard({ seat: 1, canDraw: false, canTakeDiscard: false });

    assert.deepEqual(sent, [["TakeCanastaDiscard", 1]]);
});

// A hand of `count` cards 100 pixels wide with 30-pixel corners, laid out in a panel `width` pixels wide.
function layOutHand(count, width) {
    const layout = loadFunction("layoutCanastaCards", {
        el: layoutElement,
        getComputedStyle: () => ({ paddingLeft: "0", paddingRight: "0" }),
        canastaCornerWidth: () => 30,
    });
    const cards = layoutElement("div", "canasta-cards");
    cards.clientWidth = width;
    cards._slots = Array.from({ length: count }, () => layoutElement("span", "rp-slot", { offsetWidth: 100 }));
    layout(cards);
    return cards.children.map((row) => row.children.map((slot) => slot.style.flex));
}

test("a Canasta hand overlaps its cards in one row down to their corners", () => {
    assert.deepEqual(layOutHand(3, 500), [["0 0 62px", "0 0 62px", "none"]]);
    assert.deepEqual(layOutHand(11, 440), [[...Array(10).fill("0 0 34px"), "none"]]);
});

test("a Canasta hand takes more rows only when its corners cannot fit in one", () => {
    const rows = layOutHand(12, 440);
    assert.deepEqual(rows.map((row) => row.length), [6, 6]);
    assert.deepEqual(rows[0], [...Array(5).fill("0 0 62px"), "none"]);
});

test("Final Card forces GamesLane cards and four colors", () => {
    const calls = [];
    const render = loadFunction("finalCard", {
        parseCard: () => ({ color: "Red", value: "7" }),
        COLOR_SUITS: { R: "♥" },
        cardName: () => "Red 7",
        cardElement: (...args) => { calls.push(args); return { setAttribute() {} }; },
    }, finalCardSource);
    render("R7");
    assert.deepEqual(calls, [["7♥", "New", "Four"]]);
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

test("a red three replacement and the discard pile once shown are highlighted, but other hand additions are not", () => {
    const newlyDrawnCards = loadFunction("newlyDrawnCards");
    const previous = new Set(["3♥#1", "9♠#1"]);

    assert.deepEqual(
        Array.from(newlyDrawnCards({ kind: "PlayedRedThree" }, previous, ["9♠#1", "Q♦#1"])),
        ["Q♦#1"],
    );
    assert.deepEqual(
        Array.from(newlyDrawnCards({ kind: "PlayedRedThree" }, previous, ["9♠#1", "Q♦#1", "K♣#1"])),
        ["Q♦#1", "K♣#1"],
    );
    assert.deepEqual(
        Array.from(newlyDrawnCards({ kind: "TookDiscard" }, previous, ["9♠#1", "Q♦#1"])),
        ["Q♦#1"],
    );
    assert.deepEqual(
        Array.from(newlyDrawnCards({ kind: "TakingDiscard" }, previous, ["9♠#1", "Q♦#1"])),
        [],
    );
});

test("the round's result is shown between rounds, in the top table, or on a TV in each team's column", () => {
    const shownResult = loadFunction("canastaShownResult");
    const result = { round: 2, outSeat: 0, concealed: true, points: [300, -40], scores: [1200, 500] };
    assert.equal(shownResult({ phase: "Playing", roundNumber: 2, lastResult: result }), null);
    assert.equal(shownResult({ phase: "RoundOver", roundNumber: 3, lastResult: result }), null);
    assert.equal(shownResult({ phase: "RoundOver", roundNumber: 2, lastResult: result }), result);

    const game = { phase: "RoundOver", roundNumber: 2, lastResult: result, winners: [],
        teams: [{ team: 0, seats: [0, 2] }, { team: 1, seats: [1, 3] }] };
    const row = loadFunction("canastaResultRow", {
        canastaShownResult: shownResult, seatLabel: (state, seat) => `seat ${seat}`, t: (text, values) =>
            text.replace(/\{(\w+)\}/g, (_, key) => values[key]), CANASTA_SPECIAL_HANDS: {},
    });
    assert.deepEqual(JSON.parse(JSON.stringify(row(game, {}, {}, game.teams[0]))), {
        who: ["seat 0", "seat 2"], tags: [["Concealed out: 200 bonus points", "finished"]], points: "+300 · 1200 points",
    });
    assert.equal(row(game, {}, {}, game.teams[1]).points, "-40 · 500 points");

    const nodes = new Map();
    const $ = (id) => nodes.get(id) ?? nodes.set(id, { hidden: false, children: [], replaceChildren(...items) { this.children = items; } }).get(id);
    for (const tvDisplay of [false, true]) {
        const render = loadFunction("renderResult", {
            tvDisplay, $, canastaShownResult: shownResult, canastaResultRow: row, trickResult: (rows) => rows,
        });
        render(game, {}, {});
        assert.equal($("canasta-result").hidden, tvDisplay);
        assert.equal($("canasta-result").children.length, tvDisplay ? 0 : 2);
    }
});

test("on a TV, the round and the target are above the piles, and each team's column has its result under its players", () => {
    const result = { round: 2, outSeat: 1, concealed: false, points: [-60, 450], scores: [640, 570] };
    const game = {
        players: 2, roundNumber: 2, target: 5000, phase: "RoundOver", turn: 1, winners: [], lastResult: result,
        playersState: [{ seat: 0, team: 0, cardCount: 3 }, { seat: 1, team: 1, cardCount: 0 }],
        teams: [{ team: 0, seats: [0], score: 640, redThrees: [], melds: [] }, { team: 1, seats: [1], score: 570, redThrees: [], melds: [] }],
    };
    const tv = renderBottomTable(game, true);
    assert.deepEqual(JSON.parse(JSON.stringify(tv.tvHead.map((line) => line.children[0]))), ['Round {n} {"n":2}', 'To {n} points {"n":5000}']);
    const [, line] = tv.list[1].children;
    assert.equal(line.className, "trick-result");
    assert.equal(line.children[0].result.who.length, 0);
    assert.equal(line.children[0].result.points, '+450 · {n} points {"n":570}');

    const page = renderBottomTable(game);
    assert.equal(page.list[1].children[1].className, "canasta-melds");
});

test("with one card selected after drawing, tapping the discard pile discards it", () => {
    const hand = { seat: 2, canDraw: false, canTakeDiscard: false, canDiscard: true };
    const game = { deck: 40, discard: "7♣#1", discardCount: 3, discardFrozen: false };
    const one = loadPiles(hand, game, ["K♠#1"]);
    assert.equal(one.piles[1].disabled, false);
    assert.equal(one.piles[1].title, "Discard selected card");
    one.piles[1].listeners[0]();
    assert.deepEqual(one.sent, ["DiscardCanastaCard 2 K♠#1"]);

    assert.equal(loadPiles(hand, game, ["K♠#1", "K♣#1"]).piles[1].disabled, true);
    assert.equal(loadPiles(hand, game).piles[1].disabled, true);
    assert.equal(loadPiles({ ...hand, canDiscard: false }, game, ["K♠#1"]).piles[1].disabled, true);
});
