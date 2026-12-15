"use strict";

const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const test = require("node:test");
const vm = require("node:vm");

const source = fs.readFileSync(path.join(__dirname, "..", "GamesLane.Server", "wwwroot", "dominoes.js"), "utf8").replace(/\r\n/g, "\n");
const styles = fs.readFileSync(path.join(__dirname, "..", "GamesLane.Server", "wwwroot", "styles.css"), "utf8").replace(/\r\n/g, "\n");
const targetSide = vm.runInNewContext(`${source.match(/const targetSide = .+;/)[0]}\ntargetSide`);
const layoutSource = fs.readFileSync(path.join(__dirname, "..", "GamesLane.Server", "wwwroot", "dominoes-layout.js"), "utf8");
const layoutContext = vm.createContext({});
vm.runInContext(layoutSource, layoutContext);

test("the Dominoes turn hand does not pulse an orange panel outline", () => {
    const rule = styles.match(/main\.dominoes\s+\.my-hand\.my-turn\s*\{([^}]+)\}/);
    assert.ok(rule);
    assert.match(rule[1], /box-shadow:\s*var\(--shadow\)\s*;/);
    assert.match(rule[1], /animation:\s*none\s*;/);
});

test("hovering a Dominoes tile button does not apply the global hover fill", () => {
    const rule = styles.match(/button\.domino-button:not\(:disabled\):hover\s*\{([^}]+)\}/);
    assert.ok(rule);
    assert.match(rule[1], /background:\s*none\s*;/);
});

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
        targetSide,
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

    slot.dataset.dominoRotated = "true";
    buttonHandlers.pointerdown({ button: 0, isPrimary: true, pointerId: 8, clientX: 10, clientY: 20 });
    listeners.pointermove({ pointerId: 8, clientX: 30, clientY: 20, preventDefault() {} });
    listeners.pointerup({ pointerId: 8, clientX: 50, clientY: 1 });
    assert.deepEqual(sent[1], ["PlayTile", 2, "1-2", 0]);
});

test("rotated target buttons point to the displayed sides and send the original targets", () => {
    const sent = [];
    const nodes = [];
    const element = (tag, cls, ...children) => {
        const node = {
            tag, cls, children, dataset: {}, attributes: {}, handlers: {},
            style: { setProperty() {} }, classList: { toggle() {} },
            setAttribute(name, value) { this.attributes[name] = value; },
            addEventListener(name, handler) { this.handlers[name] = handler; },
            append(child) { this.children.push(child); },
        };
        nodes.push(node);
        return node;
    };
    const container = { replaceChildren(child) { this.child = child; } };
    const context = loadFunction("renderBoard", {
        el: element, $: () => container, handToPlay: () => ({ seat: 2 }), chosenTargets: () => [0, 1],
        dominoTile: () => element("span", "domino"), targetSide,
        targetNames: ["Left end", "Right end", "North end", "South end"], targetArrows: ["◀", "▶", "▲", "▼"],
        chosen: { tile: "1-2" }, t: (text) => text, slidePlaced() {}, send: (...args) => sent.push(args),
    });
    context.fn({}, {}, {}, { width: 2, height: 4, rotated: true,
        tiles: [{ tile: "1-1", x: 0, y: 0, rotation: 0, targets: [0, 1] }] });
    const buttons = nodes.filter((node) => node.tag === "button");
    assert.deepEqual(buttons.map((button) => [button.cls, button.children[0], button.attributes["aria-label"]]), [
        ["domino-place domino-place-2", "▲", "North end"], ["domino-place domino-place-3", "▼", "South end"],
    ]);
    buttons[0].handlers.click();
    buttons[1].handlers.click();
    assert.deepEqual(sent, [["PlayTile", 2, "1-2", 0], ["PlayTile", 2, "1-2", 1]]);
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
        currentLayout: { width: 20, height: 10 },
        layoutDominoes: () => ({ width: 20, height: 10 }),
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
        $: (id) => ({ "game-screen": screen, "dominoes-board": { firstElementChild: board, clientWidth: 600, clientHeight: 100 } })[id],
        tvDisplay: true,
        currentGame: { board: { width: 20, height: 10 } },
        currentLayout: { width: 20, height: 10 },
        layoutDominoes: () => ({ width: 20, height: 10 }),
        screenBottom: () => 600,
    });
    context.fn();
    assert.equal(unit, 12);
    assert.ok(Number(screen.style.zoom) < 1);
});

test("resizing recalculates the board for the available space", () => {
    let width = 300;
    const seen = [];
    const board = {
        style: { setProperty() {} },
        getBoundingClientRect: () => ({ top: 100, bottom: 200 }),
    };
    const container = { firstElementChild: board, get clientWidth() { return width; } };
    const screen = { hidden: false, style: { removeProperty() {} } };
    const context = loadFunction("fitDominoesBoard", {
        $: (id) => ({ "game-screen": screen, "dominoes-board": container,
            "dominoes-hands": { getBoundingClientRect: () => ({ bottom: 250 }) } })[id],
        tvDisplay: false, currentGame: { line: [], spinner: null, north: [], south: [] },
        currentState: {}, currentView: {}, currentLayout: null,
        layoutDominoes: (_line, _spinner, _north, _south, w, h) => {
            seen.push([w, h]);
            return { width: w, height: 10, tiles: [] };
        },
        renderBoard() {},
        screenBottom: () => 600,
    });
    context.fn();
    width = 600;
    context.fn();
    assert.deepEqual(seen, [[300, 442], [600, 442]]);
    assert.equal(context.currentLayout.width, 600);
});

test("the layout fits its screen and joins folded corners flush without unrelated contacts", () => {
    const line = Array.from({ length: 40 }, (_, i) => `${i}-${i + 1}`);
    const wide = layoutContext.layoutDominoes(line, null, [], [], 1200, 400);
    const tall = layoutContext.layoutDominoes(line, null, [], [], 400, 1200);
    assert.ok(wide.width / wide.height > tall.width / tall.height);
    assert.ok(Math.min(1200 / wide.width, 400 / wide.height) > Math.min(1200 / tall.width, 400 / tall.height));
    assert.ok(Math.min(400 / tall.width, 1200 / tall.height) > Math.min(400 / wide.width, 1200 / wide.height));
    for (const board of [wide, tall]) {
        assert.equal(board.tiles.length, line.length);
        const edges = new Set();
        let index = 1;
        for (const length of [20, 19]) {
            let previous = 0;
            for (let i = 0; i < length; i++) {
                edges.add(`${previous},${index}`);
                previous = index++;
            }
        }
        const rect = (tile) => ({
            left: tile.x, top: tile.y, right: tile.x + (tile.rotation % 180 ? 2 : 4),
            bottom: tile.y + (tile.rotation % 180 ? 4 : 2),
        });
        let corners = 0;
        for (let i = 0; i < board.tiles.length; i++) {
            const a = rect(board.tiles[i]);
            assert.ok(a.left >= 0 && a.top >= 0 && a.right <= board.width && a.bottom <= board.height);
            for (let j = i + 1; j < board.tiles.length; j++) {
                const b = rect(board.tiles[j]);
                const x = Math.min(a.right, b.right) - Math.max(a.left, b.left);
                const y = Math.min(a.bottom, b.bottom) - Math.max(a.top, b.top);
                if (edges.has(`${i},${j}`)) {
                    assert.ok(x === 0 && y === 2 || y === 0 && x === 2, `tiles ${i} and ${j} must connect flush`);
                    if (board.tiles[i].rotation % 180 !== board.tiles[j].rotation % 180) corners++;
                } else {
                    assert.ok(x < 0 || y < 0 || x === 0 && y === 0, `unrelated tiles ${i} and ${j} touch`);
                }
            }
        }
        assert.ok(corners >= 2);
    }
});

test("a short spinner board rotates in portrait to make tiles substantially larger", () => {
    const line = ["5-0", "0-6", "6-6", "6-3", "3-4", "4-4", "4-5", "5-2"];
    const north = ["4-1", "1-3"];
    const wide = layoutContext.layoutDominoes(line, 4, north, [], 1200, 400);
    const tall = layoutContext.layoutDominoes(line, 4, north, [], 300, 500);
    assert.equal(wide.rotated, false);
    assert.equal(tall.rotated, true);
    assert.ok(tall.height > tall.width);
    const tallUnit = Math.min(300 / tall.width, 500 / tall.height);
    const unrotatedUnit = Math.min(300 / wide.width, 500 / wide.height);
    assert.ok(tallUnit >= 1.5 * unrotatedUnit);
    assert.equal(tall.tiles.length, line.length + north.length);
    assert.deepEqual(Array.from(tall.tiles.flatMap((tile) => tile.targets)).sort(), [0, 1, 2, 3]);
});

test("spinner arms and doubles remain connected on a client layout", () => {
    const line = ["0-1", "1-1", "1-2", "2-2", "2-3", "3-4", "4-4", "4-5", "5-6", "6-6", "6-7", "7-8", "8-9"];
    const north = ["2-5", "5-5", "5-7", "7-7", "7-9"];
    const south = ["2-6", "6-8", "8-8", "8-0"];
    for (const [width, height] of [[600, 400], [300, 900]]) {
        check(layoutContext.layoutDominoes(line, 2, north, south, width, height));
    }

    function check(board) {
        assert.equal(board.tiles.length, 22);
        assert.deepEqual(Array.from(board.tiles.flatMap((tile) => tile.targets)).sort(), [0, 1, 2, 3]);
        const edges = new Set();
        let index = 1;
        for (const length of [3, 9, 5, 4]) {
            let previous = 0;
            for (let i = 0; i < length; i++) {
                edges.add(`${previous},${index}`);
                previous = index++;
            }
        }
        const rect = (tile) => ({
            left: tile.x, top: tile.y, right: tile.x + (tile.rotation % 180 ? 2 : 4),
            bottom: tile.y + (tile.rotation % 180 ? 4 : 2),
        });
        for (let i = 0; i < board.tiles.length; i++) {
            const a = rect(board.tiles[i]);
            for (let j = i + 1; j < board.tiles.length; j++) {
                const b = rect(board.tiles[j]);
                const x = Math.min(a.right, b.right) - Math.max(a.left, b.left);
                const y = Math.min(a.bottom, b.bottom) - Math.max(a.top, b.top);
                if (!edges.has(`${i},${j}`)) {
                    assert.ok(x < 0 || y < 0 || x === 0 && y === 0, `unrelated tiles ${i} and ${j} touch`);
                    continue;
                }
                assert.ok(x === 0 && y > 0 || y === 0 && x > 0, `tiles ${i} and ${j} must connect`);
                for (const [tile, self, other] of [[board.tiles[i], a, b], [board.tiles[j], b, a]]) {
                    const [left, right] = tile.tile.split("-");
                    if (left !== right) continue;
                    if (tile.rotation % 180 && x === 0) {
                        assert.equal((self.top + self.bottom) / 2, (other.top + other.bottom) / 2, `tiles ${i} and ${j}`);
                    } else if (!(tile.rotation % 180) && y === 0) {
                        assert.equal((self.left + self.right) / 2, (other.left + other.right) / 2, `tiles ${i} and ${j}`);
                    }
                }
            }
        }
    }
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
