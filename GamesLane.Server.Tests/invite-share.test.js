"use strict";

const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const test = require("node:test");
const vm = require("node:vm");

const source = fs.readFileSync(path.join(__dirname, "..", "GamesLane.Server", "wwwroot", "common.js"), "utf8").replace(/\r\n/g, "\n");
const functionSource = (name) => {
    const start = source.indexOf(`function ${name}(`);
    assert.ok(start >= 0, name);
    return source.slice(start, source.indexOf("\n}\n", start) + 2);
};
const inviteSource = ["openInviteDialog", "inviteLinkButton"].map(functionSource).join("\n");

const JOIN_URL = "https://gameslane.example/join/ABC123";
const INVITE = { title: "Join my GamesLane game", url: JOIN_URL };

// Opens the invite dialog and returns its Share… or Copy link button.
function inviteButton({ appPlugin = null, navigator = {} }) {
    let button = null;
    const element = (label) => ({ label, listeners: {}, addEventListener(type, listener) { this.listeners[type] = listener; } });
    const dialog = {
        ...element("dialog"),
        classList: { add() {} },
        querySelector: (selector) => selector === ".actions" ? { prepend: (added) => { button = added; } } : {},
        showModal() {},
    };
    vm.runInNewContext(`${inviteSource}\nopenInviteDialog("ABC123", ${JSON.stringify(JOIN_URL)});`, {
        appPlugin, navigator, t: (text) => text, createDialog: () => dialog,
        el: (tag, className, text) => element(text), copyButton: (text, label) => element(label),
    });
    return button;
}

// A share function that keeps what it was given.
function shareRecorder() {
    const shared = [];
    return { shared, share: async (data) => { shared.push({ ...data }); } };
}

test("the invite dialog shares through the app when the app can share", () => {
    const app = shareRecorder();
    const browser = shareRecorder();
    const button = inviteButton({ appPlugin: app, navigator: browser });
    assert.equal(button.label, "Share…");
    button.listeners.click();
    assert.deepEqual(app.shared, [INVITE]);
    assert.deepEqual(browser.shared, []);
});

test("the invite dialog shares through the browser on the website and in an app without share", () => {
    for (const appPlugin of [null, {}]) {
        const browser = shareRecorder();
        const button = inviteButton({ appPlugin, navigator: browser });
        assert.equal(button.label, "Share…");
        button.listeners.click();
        assert.deepEqual(browser.shared, [INVITE]);
    }
});

test("the invite dialog offers Copy link where nothing can share", () => {
    for (const appPlugin of [null, {}]) {
        assert.equal(inviteButton({ appPlugin }).label, "Copy link");
    }
});
