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

test("on a TV the trick-taking games' players table is a column at the start, a quarter of the width, beside the felt", () => {
    const styles = fs.readFileSync(path.join(__dirname, "..", "GamesLane.Server", "wwwroot", "styles.css"), "utf8");
    for (const game of ["hearts", "spades"]) {
        assert.match(styles, new RegExp(`html\\.tv-display main\\.${game} #game-screen:not\\(\\[hidden\\]\\)[^{]*\\{\\s*display: grid;\\s*grid-template-columns: 1fr 3fr;`));
        assert.match(styles, new RegExp(`html\\.tv-display main\\.${game} #game-screen > \\.rp-top[^{]*\\{\\s*grid-column: 2;`));
        assert.match(styles, new RegExp(`html\\.tv-display main\\.${game} #game-screen > \\.rp-table[^{]*\\{\\s*grid-column: 1;`));
    }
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

test("on a TV the code and its QR code are as large as on the Apple TV, and the Hearts and Spades felt reaches the screen's bottom", () => {
    const styles = fs.readFileSync(path.join(__dirname, "..", "GamesLane.Server", "wwwroot", "styles.css"), "utf8");
    assert.match(styles, /html\.tv-display \.code span,\s*html\.tv-display \.code strong\s*\{\s*font-size: 4rem;/);
    assert.match(styles, /html\.tv-display \.tv-code-qr\s*\{[^}]*width: 6.4rem;[^}]*height: 6.4rem;/);
    assert.match(styles, /html\.tv-display main\.hearts:has\(#game-screen:not\(\[hidden\]\)\),\s*html\.tv-display main\.spades:has\(#game-screen:not\(\[hidden\]\)\)\s*\{\s*padding-bottom: 0;/);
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

test("on a TV the Dominoes board's felt takes the height above the players' table", () => {
    const styles = fs.readFileSync(path.join(__dirname, "..", "GamesLane.Server", "wwwroot", "styles.css"), "utf8");
    const dominoes = fs.readFileSync(path.join(__dirname, "..", "GamesLane.Server", "wwwroot", "dominoes.js"), "utf8");
    assert.match(styles, /html\.tv-display main\.dominoes > #session,[^{]*html\.tv-display main\.dominoes \.rp-top\s*\{\s*display: flex;\s*flex: 1 1 0;/);
    assert.match(styles, /html\.tv-display main\.dominoes \.dominoes-board\s*\{\s*display: flex;\s*flex: 1 1 0;/);
    assert.match(dominoes, /const height = tvDisplay \? Math\.max\(1, \$\("dominoes-board"\)\.clientHeight - 16\)/);
});

test("on a TV a line of text takes the direction of its first letter, as on the Apple TV", () => {
    const styles = fs.readFileSync(path.join(__dirname, "..", "GamesLane.Server", "wwwroot", "styles.css"), "utf8");
    assert.match(styles, /html\.tv-display \.status,\s*html\.tv-display \.trick-message\s*\{\s*unicode-bidi: plaintext;/);
});
