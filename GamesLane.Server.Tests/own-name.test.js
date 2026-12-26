"use strict";

const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const test = require("node:test");
const vm = require("node:vm");

const common = fs.readFileSync(path.join(__dirname, "..", "GamesLane.Server", "wwwroot", "common.js"), "utf8").replace(/\r\n/g, "\n");
const functionSource = (name, indent = "") => {
    const start = common.indexOf(`${indent}function ${name}(`);
    assert.ok(start >= 0, name);
    return common.slice(start, common.indexOf(`\n${indent}}\n`, start) + indent.length + 2);
};

class FakeElement {
    constructor(tag) {
        Object.assign(this, { tag, className: "", textContent: "", childNodes: [] });
        const classes = this.classes = new Set();
        this.classList = { add: (name) => classes.add(name) };
    }
    append(...nodes) { this.childNodes.push(...nodes.filter((node) => node !== "")); }
    replaceChildren(...nodes) { this.childNodes = nodes; }
}

const el = (tag, className, ...content) => {
    const element = new FakeElement(tag);
    element.className = className ?? "";
    element.append(...content);
    return element;
};
const document = { createElement: (tag) => new FakeElement(tag) };
const t = (text, values = {}) => text.replace(/\{(\w+)\}/g, (_, key) => values[key]);

test("the user's own name is marked, with (you) only for screen readers", () => {
    const context = { document, el, t, iconElement: (icon) => el("span", "icon", icon), reconnectingSpinner: () => el("span", "seat-spinner") };
    vm.runInNewContext(`${["seatName", "youText", "seatLabel"].map((name) => functionSource(name)).join("\n")}
        this.label = seatLabel;`, context);
    const state = { seats: [{ name: "Dana", icon: "🦊", status: "Present" }, { name: "Rob", icon: "🐼", status: "Present" }, null] };
    const label = (seat, mySeats) => context.label(state, seat, { isMe: (s) => mySeats.includes(s) });

    const mine = label(0, [0]);
    assert.ok(mine.classes.has("mine"));
    assert.deepEqual(mine.childNodes.map((node) => node.className), ["icon", "seat-label-name", "screen-reader-only"]);
    assert.deepEqual([...mine.childNodes[1].childNodes], ["Dana"]);
    assert.deepEqual([...mine.childNodes[2].childNodes], [" (you)"]);

    for (const other of [label(1, [0]), label(2, [0])]) {
        assert.ok(!other.classes.has("mine"));
        assert.ok(other.childNodes.every((node) => node.className !== "screen-reader-only"));
    }
});

test("the session bar says Watching to a user without a seat, and nothing to a player", () => {
    const info = new FakeElement("span");
    const context = { el, t, info, view: { isPlayer: true, mySeats: [0] }, playerCount: {}, observerCount: {}, fitSessionInfo() {}, $: () => info };
    vm.runInNewContext(`${functionSource("updateSessionInfo", "    ")}; this.update = updateSessionInfo;`, context);
    const state = { seats: [{ name: "Dana" }, null], observerCount: 1 };
    context.update(state);
    assert.equal(info.childNodes.length, 0);
    context.view.isPlayer = false;
    context.update(state);
    assert.deepEqual([...info.childNodes[0].childNodes], ["👁 Watching"]);
});
