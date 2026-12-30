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

test("everyone but a TV agrees to the terms of use once, before anything else", async () => {
    const stored = new Map();
    let shown = 0;
    let agree;
    const context = {
        tvDisplay: false,
        TERMS_KEY: "terms",
        TERMS_VERSION: "2",
        t: (text) => text,
        localStorage: { getItem: (key) => stored.get(key) ?? null, setItem: (key, value) => stored.set(key, value) },
        createDialog: () => ({
            classList: { add() {} },
            addEventListener() {},
            querySelector: () => ({ addEventListener: (_, handler) => { agree = handler; } }),
            showModal() { shown++; },
            remove() {},
        }),
    };
    vm.runInNewContext(`${functionSource("agreeToTerms")}\nthis.ask = agreeToTerms;`, context);

    let agreed = false;
    const waiting = context.ask().then(() => { agreed = true; });
    await Promise.resolve();
    assert.equal(shown, 1);
    assert.equal(agreed, false);
    agree();
    await waiting;
    await context.ask();
    assert.equal(shown, 1);

    // Those who agreed to an earlier version are asked again; a TV never is.
    stored.set("terms", "1");
    context.ask();
    assert.equal(shown, 2);
    context.tvDisplay = true;
    await context.ask();
    assert.equal(shown, 2);

    const start = common.indexOf("const accountReady = (async () => {");
    assert.match(common.slice(start, start + 120), /\{\n    await agreeToTerms\(\);/);
});

test("blocked players are shown without their name and picture, also in the notice and the requests to join", () => {
    const context = { blockedPlayers: new Set(["b"]), t: (text) => text };
    vm.runInNewContext(`${functionSource("hideBlocked", "    ")}\nthis.hide = hideBlocked;`, context);
    const state = context.hide({
        seats: [{ playerId: "a", name: "Ann", icon: "🦊" }, null, { playerId: "b", name: "Bob", icon: "🐼" }],
        game: { joinRequests: [{ playerId: "b", name: "Bob", icon: "🐼" }] },
        notice: "Bob left the game",
    });

    assert.equal(state.seats[0].name, "Ann");
    assert.deepEqual({ ...state.seats[2] }, { playerId: "b", name: "Blocked player", icon: "🚫" });
    assert.equal(state.game.joinRequests[0].name, "Blocked player");
    assert.equal(state.notice, "Blocked player left the game");
    assert.equal(context.hide({ seats: [null], game: null, notice: null }).notice, null);
});
