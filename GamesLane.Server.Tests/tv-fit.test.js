"use strict";

const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const test = require("node:test");
const vm = require("node:vm");

const source = fs.readFileSync(path.join(__dirname, "..", "GamesLane.Server", "wwwroot", "common.js"), "utf8").replace(/\r\n/g, "\n");

function functionSource(name) {
    const start = source.indexOf(`function ${name}(`);
    assert.notEqual(start, -1, `${name} is defined in common.js`);
    const end = source.indexOf("\n}\n", start);
    assert.notEqual(end, -1, `${name} has a function body`);
    return source.slice(start, end + 2);
}

// A screen `screen` high showing `other` of masthead and a main as high as the game needs times its zoom.
function fit(screen, other, natural) {
    const main = {
        style: { zoom: "" },
        getBoundingClientRect: () => ({ height: natural * (Number(main.style.zoom) || 1) }),
    };
    const frames = [];
    const context = {
        document: {
            querySelector: () => main,
            documentElement: { get scrollHeight() { return other + natural * (Number(main.style.zoom) || 1); } },
        },
        innerHeight: screen,
        ResizeObserver: class { observe() {} },
        addEventListener() {},
        requestAnimationFrame: (callback) => frames.push(callback),
    };
    vm.runInNewContext(`${functionSource("fitToTvScreen")}\nfitToTvScreen();`, context);
    return Number(main.style.zoom || 1);
}

test("a game that fits the TV's screen is not zoomed", () => {
    assert.equal(fit(540, 100, 400), 1);
    assert.equal(fit(540, 100, 440), 1);
});

test("a game taller than the TV's screen is zoomed out until all of it fits", () => {
    assert.ok(Math.abs(fit(540, 100, 600) - 440 / 600) < 1e-9);
    assert.ok(Math.abs(fit(540, 280, 1000) - 260 / 1000) < 0.31 - 0.26 + 1e-9, "never below the smallest zoom");
});

class FakeElement {
    constructor(tag) {
        this.tag = tag;
        this.className = "";
        this.childNodes = [];
        this.parent = null;
    }

    append(...nodes) {
        for (const node of nodes) {
            if (typeof node !== "string") {
                node.parent?.childNodes.splice(node.parent.childNodes.indexOf(node), 1);
                node.parent = this;
            }
            this.childNodes.push(node);
        }
    }
}

test("the TV's lobby has the game's picture and name over the players and the invite", () => {
    const lobby = new FakeElement("div");
    const heading = new FakeElement("div");
    const seats = new FakeElement("ul");
    lobby.append(heading, seats);
    const bar = {
        querySelector: (selector) => (selector === ".session-art" ? { src: "images/games/backgammon.svg" } : { textContent: "Backgammon" }),
    };
    const invite = new FakeElement("div");
    const context = {
        $: () => lobby,
        document: { querySelector: () => bar, createElement: (tag) => new FakeElement(tag) },
    };
    vm.runInNewContext(`${functionSource("el")}\n${functionSource("setUpTvLobby")}\nsetUpTvLobby(invite);`, { ...context, invite });
    const [title, row] = lobby.childNodes;
    assert.equal(title.className, "tv-lobby-title");
    assert.equal(title.childNodes[0].src, "images/games/backgammon.svg");
    assert.equal(title.childNodes[1].childNodes[0], "Backgammon");
    assert.equal(row.className, "tv-lobby-row");
    const [players, shownInvite] = row.childNodes;
    assert.equal(players.className, "tv-lobby-players");
    assert.deepEqual(players.childNodes, [heading, seats]);
    assert.equal(shownInvite, invite);
    assert.equal(lobby.childNodes.length, 2);
});

const wwwroot = path.join(__dirname, "..", "GamesLane.Server", "wwwroot");
const read = (file) => fs.readFileSync(path.join(wwwroot, file), "utf8").replace(/\r\n/g, "\n");

test("on a TV the players and the game are two panels of felt, a quarter and the rest, down to the screen's bottom", () => {
    const styles = read("styles.css");
    assert.match(styles, /html\.tv-display main:has\(#game-screen\.tv-panels:not\(\[hidden\]\)\)\s*\{[^}]*flex: 1 1 0;/);
    assert.match(styles, /html\.tv-display #game-screen\.tv-panels:not\(\[hidden\]\)\s*\{[^}]*grid-template-columns: minmax\(0, 1fr\) minmax\(0, 3fr\);/);
    assert.match(styles, /html\.tv-display #game-screen\.tv-panels > :is\(\.tv-players, \.tv-board\)\s*\{[^}]*background: radial-gradient/);
    for (const page of ["hearts", "spades", "rummy", "dominoes", "rich-man-poor-man", "five-dice"]) {
        assert.match(read(`${page}.js`), /if \(tvDisplay\) setUpTvPanels\(/, page);
    }
    for (const page of ["tictactoe", "backgammon", "wolf-and-sheep", "nine-mens-morris"]) {
        assert.match(read(`${page}.js`), /if \(tvDisplay\) setUpTvScorePanels\(/, page);
    }
    for (const page of ["final-card", "spit", "yaniv"]) {
        assert.match(read(`${page}.js`), /if \(tvDisplay\) setUpTvPillPanel\(/, page);
    }
});

// The panels of a screen whose bubbles need `lines` times the font size and whose game needs `natural` pixels, both in
// `height` pixels.
function panels(height, lines, natural) {
    const properties = {};
    const players = {
        clientHeight: height,
        classList: { add() {} },
        style: { setProperty: (name, value) => properties[name] = value },
        querySelectorAll: () => [],
        get scrollHeight() { return lines * parseFloat(properties["--tv-bubble"]); },
    };
    const game = { style: { zoom: "" } };
    const board = {
        clientHeight: height,
        classList: { add() {} },
        children: [game],
        get scrollHeight() { return natural * (Number(game.style.zoom) || 1); },
    };
    const observers = [];
    class Observer {
        constructor(callback) { this.callback = callback; observers.push(this); }
        observe() {}
    }
    const context = {
        $: () => ({ classList: { add() {} } }),
        MutationObserver: Observer,
        ResizeObserver: Observer,
        requestAnimationFrame: (callback) => callback(),
        players,
        board,
    };
    const limits = source.match(/const TV_BUBBLE_\w+ = \d+;/g).join("\n");
    vm.runInNewContext(`${limits}\n${functionSource("setUpTvPanels")}\nsetUpTvPanels(players, board);`, context);
    observers.forEach((observer) => observer.callback());
    return { bubble: parseFloat(properties["--tv-bubble"]), zoom: Number(game.style.zoom || 1) };
}

test("a TV's bubbles are as large as fit their panel, up to a limit", () => {
    assert.equal(panels(400, 8, 100).bubble, 20);
    assert.equal(panels(400, 32, 100).bubble, 12.5);
});

test("on a TV the title of the players' panel keeps the Apple TV's size, whatever the bubbles' size", () => {
    assert.match(read("styles.css"), /\.tv-players :is\(\.rp-table-head, \.score-facts, \.tv-title\)\s*\{[^}]*font-size: 17px;/);
});

test("on a TV the Mancala stores' counts are larger and bolder than the pits'", () => {
    assert.match(read("styles.css"), /html\.tv-display \.mancala-store-cell \.mancala-count\s*\{\s*font-size: 1\.75rem;\s*font-weight: 900;/);
});

test("what a TV's game panel cannot hold shrinks until it can", () => {
    assert.equal(panels(400, 8, 400).zoom, 1);
    const { zoom } = panels(400, 8, 500);
    assert.ok(zoom <= 0.8 + 1e-9 && zoom > 0.7, String(zoom));
});

test("on a TV the names above the left and right players' cards are centered over them", () => {
    const styles = fs.readFileSync(path.join(__dirname, "..", "GamesLane.Server", "wwwroot", "styles.css"), "utf8");
    assert.match(styles, /html\.tv-display \.trick-table\.names-above \.trick-place:is\(\.trick-left, \.trick-right\) \.trick-player\s*\{[^}]*left: 50%;[^}]*transform: translateX\(-50%\);/);
});

test("on a TV the game's name and code are lighter, and the QR code has no padding of its own", () => {
    const styles = fs.readFileSync(path.join(__dirname, "..", "GamesLane.Server", "wwwroot", "styles.css"), "utf8");
    assert.match(styles, /html\.tv-display \.session-name\s*\{[^}]*font-weight: 750;/);
    assert.match(styles, /html\.tv-display \.session-name\s*\{\s*font-size: 4rem;/);
    assert.match(styles, /html\.tv-display \.code strong\s*\{\s*font-weight: 650;/);
    assert.match(styles, /html\.tv-display \.tv-code-qr\s*\{[^}]*padding: 0;/);
});

test("a TV's lobby has no buttons: its seats have no actions and an empty seat has no plus sign", () => {
    assert.match(source, /function seatActions\(state, seat\) \{\s*if \(tvDisplay\) return \[\];/);
    assert.match(source, /iconElement\(info \? info\.icon : tvDisplay \? "" : "\+", "seat-avatar"\)/);
});

test("on a TV the code and its QR code are as large as on the Apple TV", () => {
    const styles = read("styles.css");
    assert.match(styles, /html\.tv-display \.code span,\s*html\.tv-display \.code strong\s*\{\s*font-size: 4rem;/);
    assert.match(styles, /html\.tv-display \.tv-code-qr\s*\{[^}]*width: 6.4rem;[^}]*height: 6.4rem;/);
});

test("the web TV lays the game's page out 960 pixels wide and scales it to the window", () => {
    const tv = fs.readFileSync(path.join(__dirname, "..", "GamesLane.Server", "wwwroot", "tv.js"), "utf8");
    assert.match(tv, /const TV_PAGE_WIDTH = 960;/);
    assert.match(tv, /scale = window\.innerWidth \/ TV_PAGE_WIDTH/);
    assert.match(tv, /frame\.style\.transform = `scale\(\$\{scale\}\)`/);
});

test("on a TV an empty seat in the lobby is as white as a taken one", () => {
    const styles = fs.readFileSync(path.join(__dirname, "..", "GamesLane.Server", "wwwroot", "styles.css"), "utf8");
    assert.match(styles, /html\.tv-display \.tv-lobby-players \.seat\.empty\s*\{\s*background: var\(--surface\);/);
});

test("on a TV the Dominoes board takes the height its panel has left", () => {
    assert.match(read("styles.css"), /html\.tv-display main\.dominoes \.dominoes-board\s*\{\s*display: flex;\s*flex: 1 1 0;/);
    assert.match(read("dominoes.js"), /const height = tvDisplay \? Math\.max\(1, \$\("dominoes-board"\)\.clientHeight - 16\)/);
});

test("on a TV a line of text takes the direction of its first letter, as on the Apple TV", () => {
    const styles = fs.readFileSync(path.join(__dirname, "..", "GamesLane.Server", "wwwroot", "styles.css"), "utf8");
    assert.match(styles, /html\.tv-display \.status,\s*html\.tv-display \.trick-message\s*\{\s*unicode-bidi: plaintext;/);
});
