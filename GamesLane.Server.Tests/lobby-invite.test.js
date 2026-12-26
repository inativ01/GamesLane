"use strict";

const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const test = require("node:test");
const vm = require("node:vm");

const common = fs.readFileSync(path.join(__dirname, "..", "GamesLane.Server", "wwwroot", "common.js"), "utf8").replace(/\r\n/g, "\n");
const functionSource = (name) => {
    const start = common.indexOf(`function ${name}(`);
    assert.ok(start >= 0, name);
    return common.slice(start, common.indexOf("\n}\n", start) + 2);
};

// An element that keeps what the lobby does with it; appending moves an element, as in a page.
class FakeElement {
    constructor(tag) {
        Object.assign(this, { tag, className: "", childNodes: [], parent: null, hidden: false, listeners: {}, attributes: {} });
        const classes = this.classes = new Set();
        this.classList = { toggle: (name, on) => (on ? classes.add(name) : classes.delete(name)) };
    }
    append(...nodes) {
        for (const node of nodes) {
            if (node instanceof FakeElement) {
                if (node.parent) node.parent.childNodes = node.parent.childNodes.filter((child) => child !== node);
                node.parent = this;
            }
            this.childNodes.push(node);
        }
    }
    setAttribute(name, value) { this.attributes[name] = value; }
    addEventListener(type, listener) { this.listeners[type] = listener; }
}

function openLobby(navigator) {
    const [lobby, options, seats, start] = ["div", "button", "ul", "div"].map((tag) => new FakeElement(tag));
    lobby.append(options, seats, start);
    const opened = [];
    const context = {
        navigator, appPlugin: null, encodeURIComponent, t: (text) => text,
        // As in a page, an element that is not in it (its parent was taken out) is not found.
        $: (id) => (id === "session-lobby" ? lobby : id === "lobby-options" && options.parent === lobby ? options : null),
        document: { createElement: (tag) => new FakeElement(tag) },
        openInviteDialog: (...args) => opened.push(args),
        copyButton: (text, label) => Object.assign(new FakeElement("button"), { label, text }),
    };
    vm.runInNewContext(`${["el", "inviteLinkButton", "setUpLobby"].map(functionSource).join("\n")}
        this.show = setUpLobby("ABC123", "https://gameslane.example/join/ABC123");`, context);
    const [invite, players] = lobby.childNodes;
    const [, code, send] = invite.childNodes[1].childNodes;
    return { lobby, invite, players, code, send, options, seats, start, opened, show: context.show };
}

test("the lobby has the invite before the players, and the options under Start", () => {
    const { lobby, invite, players, code, options, seats, start, opened } = openLobby({ share: async () => {} });
    assert.deepEqual(lobby.childNodes, [invite, players]);
    assert.deepEqual(players.childNodes, [seats, start, options]);
    assert.equal(invite.childNodes[0].src, "/api/tv/qr?text=https%3A%2F%2Fgameslane.example%2Fjoin%2FABC123");
    code.listeners.click();
    assert.deepEqual(opened, [["ABC123", "https://gameslane.example/join/ABC123"]]);
});

test("Share is the main button until the game can start, and the invite shrinks once all the seats are taken", () => {
    const { lobby, invite, send, show } = openLobby({ share: async () => {} });
    show(false, false, false);
    assert.deepEqual([invite.hidden, send.classes.has("secondary"), lobby.classes.has("full")], [false, false, false]);
    show(false, true, false);
    assert.deepEqual([send.classes.has("secondary"), lobby.classes.has("full")], [true, false]);
    show(false, true, true);
    assert.equal(lobby.classes.has("full"), true);
    show(false, false, false);
    assert.deepEqual([send.classes.has("secondary"), lobby.classes.has("full")], [false, false]);
});

test("a public game's lobby has no invite, and Copy link takes Share's place where the device cannot share", () => {
    const { invite, send, show } = openLobby({});
    assert.equal(send.label, "Copy link");
    show(true, false, false);
    assert.equal(invite.hidden, true);
});
