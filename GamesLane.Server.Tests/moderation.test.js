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
        noticePlayerId: "b",
    });

    assert.equal(state.seats[0].name, "Ann");
    assert.deepEqual({ ...state.seats[2] }, { playerId: "b", name: "Blocked player", icon: "🚫" });
    assert.equal(state.game.joinRequests[0].name, "Blocked player");
    assert.equal(state.notice, "Blocked player left the game");
    assert.equal(context.hide({ seats: [null], game: null, notice: null }).notice, null);

    // The player who left has no seat any more; another's notice stays as it is.
    assert.equal(context.hide({ seats: [null], game: null, notice: "Bob left the game", noticePlayerId: "b" }).notice, "Blocked player left the game");
    assert.equal(context.hide({ seats: [null], game: null, notice: "Bobby left the game", noticePlayerId: "c" }).notice, "Bobby left the game");
});

test("a message that arrives while the game is entered stays in the chat, unless it is removed or its sender blocked", () => {
    const start = common.indexOf("        entering() {");
    const end = common.indexOf("\n    };\n}\n", start);
    const context = {
        messages: new Map(), arrived: new Map(), toast: {}, document: {}, render() {}, isOpen: () => true, markSeen() {}, updateBadge() {},
        fromOthers: () => true, notify() {}, chime() {},
    };
    vm.runInNewContext(`this.chat = {\n${common.slice(start, end)}\n};`, context);
    const { chat, messages } = context;
    const message = (number, playerId = "a") => ({ number, playerId });
    const numbers = () => [...messages.keys()];

    chat.entering();
    chat.receive(message(2));
    chat.receive(message(3, "b"));
    chat.receive(message(4));
    chat.remove([4]);
    chat.load([message(1)], new Set(["b"]));
    assert.deepEqual(numbers(), [1, 2]);

    // Entering again shows what the server has: message 2 was removed while the page was disconnected.
    chat.entering();
    chat.load([message(1)], new Set());
    assert.deepEqual(numbers(), [1]);
});

test("the terms of use and the end of access show on the admin pages, whose content is hidden until the user is known", () => {
    const styles = fs.readFileSync(path.join(__dirname, "..", "GamesLane.Server", "wwwroot", "styles.css"), "utf8");
    assert.match(styles, /html\.admin-only-page \.terms-dialog \{\s*visibility: visible;/);
    for (const name of ["agreeToTerms", "showBanned"]) {
        assert.match(functionSource(name), /classList\.add\("terms-dialog"\)/);
    }
});

test("the profile's link to the admin page tells how many reports are open", () => {
    const line = common.split("\n").find((text) => text.includes('class="profile-admin"')).trim();
    const links = (account) => vm.runInNewContext(`\`${line}\``, { account });

    assert.match(links({ isAdmin: true, openReports: 2 }), />Admin page \(2 open reports\)<\/a>/);
    assert.match(links({ isAdmin: true, openReports: 0 }), />Admin page<\/a>/);
    assert.equal(links({ isAdmin: false }), "");
});

test("the admin page folds the open reports, the closed ones and the banned users, each with its count", async () => {
    const read = (name) => fs.readFileSync(path.join(__dirname, "..", "GamesLane.Server", "wwwroot", name), "utf8").replace(/\r\n/g, "\n");
    const html = read("admin.html");
    assert.equal(html.match(/<details class="admin-fold">/g).length, 3);

    const script = read("admin.js");
    const elements = {};
    const answers = { "/api/admin/reports": [{ id: 1 }, { id: 2, resolution: "Banned" }, { id: 3, resolution: "Dismissed" }], "/api/admin/bans": [{ id: 4 }] };
    const context = {
        $: (id) => {
            assert.ok(html.includes(`id="${id}"`), id);
            return elements[id] ??= { replaceChildren(...items) { this.items = items; } };
        },
        authFetch: async (url) => ({ ok: true, json: async () => answers[url] }), reportItem: (item) => item.id, banItem: (ban) => ban.id,
    };
    const source = script.slice(script.indexOf("function fillFold("), script.indexOf('$("admin-days").addEventListener'));
    await vm.runInNewContext(`${source}\nloadReports();`, context);

    assert.deepEqual(["open-reports", "closed-reports", "bans"].map((id) => [elements[`${id}-title`].textContent, elements[id].items]),
        [["Open reports (1)", [1]], ["Closed reports (2)", [2, 3]], ["Banned users (1)", [4]]]);
});

test("a refused chat message stays with its error in the chat, until the user changes it", async () => {
    const start = common.indexOf('    input.addEventListener("input", () => { error.textContent');
    const end = common.indexOf("\n    });\n", common.indexOf('form.addEventListener("submit"', start)) + 9;
    const handlers = {};
    const listen = { addEventListener: (type, handler) => { handlers[type] = handler; } };
    let refuse = true;
    const context = {
        input: { value: "bad", focus() {}, ...listen }, form: listen, send: {}, error: { textContent: "" }, ready: Promise.resolve(), sessionId: "ABC123",
        connection: { invoke: async () => { if (refuse) throw new Error("Refused"); } }, errorText: (err) => err.message,
    };
    vm.runInNewContext(common.slice(start, end), context);
    const submit = () => handlers.submit({ preventDefault() {} });

    await submit();
    assert.deepEqual([context.input.value, context.error.textContent, context.send.disabled], ["bad", "Refused", false]);
    context.input.value = "good";
    handlers.input();
    assert.equal(context.error.textContent, "");
    refuse = false;
    await submit();
    assert.deepEqual([context.input.value, context.error.textContent], ["", ""]);
});
