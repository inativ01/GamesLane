"use strict";

const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const test = require("node:test");
const vm = require("node:vm");

const source = fs.readFileSync(path.join(__dirname, "..", "GamesLane.Server", "wwwroot", "tv.js"), "utf8").replace(/\r\n/g, "\n");

test("TV game headers space the key between the QR code and game code, including in RTL", () => {
    const root = path.join(__dirname, "..", "GamesLane.Server", "wwwroot");
    const styles = fs.readFileSync(path.join(root, "styles.css"), "utf8");
    const rule = styles.match(/html\.tv-display button\.code\s*\{([^}]+)\}/);
    assert.ok(rule);
    const gap = rule[1].match(/gap:\s*([\d.]+)rem\s*;/);
    assert.ok(gap && Number(gap[1]) >= 0.6);
    assert.match(rule[1], /direction:\s*ltr\s*;/);
    const pages = fs.readdirSync(root).filter((file) => file.endsWith(".html"));
    const games = pages.filter((file) => fs.readFileSync(path.join(root, file), "utf8").includes('id="session-code"'));
    assert.ok(games.length > 0);
    for (const file of games) {
        const html = fs.readFileSync(path.join(root, file), "utf8");
        assert.match(html, /<span aria-hidden="true">🔑<\/span>\s*<strong id="session-code">/);
    }
});

test("the session header hides the role then the key only when needed, and restores them", () => {
    const root = path.join(__dirname, "..", "GamesLane.Server", "wwwroot");
    const common = fs.readFileSync(path.join(root, "common.js"), "utf8");
    const start = common.indexOf("    function fitSessionInfo() {");
    const end = common.indexOf("\n    }\n", start);
    assert.ok(start >= 0 && end >= 0);
    let available = 200;
    const key = { style: {} };
    const info = { style: {} };
    const name = {
        scrollWidth: 100,
        get clientWidth() { return available - (info.style.display === "none" ? 0 : 20) - (key.style.display === "none" ? 0 : 15); },
    };
    info.closest = () => ({ querySelector: () => name });
    const code = { closest: () => ({ querySelector: () => key }) };
    const context = { $: (id) => id === "session-info" ? info : code, tvDisplay: false };
    vm.runInNewContext(`${common.slice(start, end + 6)}\nthis.fit = fitSessionInfo;`, context);

    context.fit();
    assert.equal(info.style.display, "");
    assert.equal(key.style.display, "");
    available = 130;
    context.fit();
    assert.equal(info.style.display, "none");
    assert.equal(key.style.display, "");
    available = 110;
    context.fit();
    assert.equal(info.style.display, "none");
    assert.equal(key.style.display, "none");
    context.tvDisplay = true;
    context.fit();
    assert.equal(key.style.display, "");
    context.tvDisplay = false;
    available = 200;
    context.fit();
    assert.equal(info.style.display, "");
    assert.equal(key.style.display, "");
});

test("the GamesLane link exits the lobby or finished game directly, but prompts during play", () => {
    const root = path.join(__dirname, "..", "GamesLane.Server", "wwwroot");
    const common = fs.readFileSync(path.join(root, "common.js"), "utf8");
    const handler = common.match(/    document\.querySelectorAll\("\[data-leave\]"\)\.forEach\(\(link\) => \{[\s\S]*?\n    \}\);/);
    assert.ok(handler);
    for (const [phase, expected] of [["Lobby", "leave"], ["Over", "leave"], ["Playing", "dialog"], [null, "dialog"]]) {
        const calls = [];
        let click;
        const link = { addEventListener: (event, listener) => { assert.equal(event, "click"); click = listener; } };
        const context = {
            document: { querySelectorAll: () => [link] },
            lastState: phase === null ? null : { phase },
            leaving: false,
            leaveToMain: (target) => { calls.push(["leave", target]); context.leaving = true; },
            openLeaveDialog: (target) => calls.push(["dialog", target]),
        };
        vm.runInNewContext(handler[0], context);
        let prevented = false;
        click({ preventDefault: () => { prevented = true; } });
        assert.equal(prevented, true);
        assert.deepEqual(calls, [[expected, link]], `phase: ${phase}`);
        if (expected === "leave") {
            click({ preventDefault() {} });
            assert.equal(calls.length, 1);
        }
    }
});

function loadStart(overrides = {}) {
    const stored = new Map([["tvToken", "old-token"]]);
    const requests = [];
    let startedWithToken;
    const fetchOverride = overrides.fetch;
    const { fetch: ignoredFetch, ...environmentOverrides } = overrides;
    const context = {
        token: "old-token",
        nameSynced: false,
        requestedName: "PC - Windows",
        TV_TOKEN_KEY: "tvToken",
        localStorage: {
            setItem(key, value) { stored.set(key, value); },
            removeItem(key) { stored.delete(key); },
        },
        async fetch(url, options) {
            requests.push({ url, options });
            if (fetchOverride) return fetchOverride(url, options);
            return { ok: true, async json() { return { accessToken: "renamed-token" }; } };
        },
        async sleep() {},
        status: null,
        render() {},
        async tvConnect() {},
        unauthorized() { return false; },
        ...environmentOverrides,
    };
    context.connection = { async start() { startedWithToken = context.token; } };
    const start = source.indexOf("async function start(");
    assert.notEqual(start, -1, "start is defined in tv.js");
    const end = source.indexOf("\n}\n", start);
    assert.notEqual(end, -1, "start has a function body");
    vm.runInNewContext(`${source.slice(start, end + 2)}\nthis.testFunction = start;`, context);
    return { start: context.testFunction, context, requests, stored, get startedWithToken() { return startedWithToken; } };
}

test("an existing TV token is renamed before the TV connects", async () => {
    const loaded = loadStart();

    await loaded.start();

    assert.deepEqual(loaded.requests.map((request) => request.url), ["/api/tv/name"]);
    assert.equal(loaded.requests[0].options.headers.Authorization, "Bearer old-token");
    assert.equal(JSON.parse(loaded.requests[0].options.body).name, "PC - Windows");
    assert.equal(loaded.context.token, "renamed-token");
    assert.equal(loaded.stored.get("tvToken"), "renamed-token");
    assert.equal(loaded.startedWithToken, "renamed-token");
});

test("a rejected TV token is replaced by a registration using the requested name", async () => {
    const loaded = loadStart({
        async fetch(url, options) {
            return url === "/api/tv/name"
                ? { ok: false, status: 401 }
                : { ok: true, async json() { return { accessToken: "new-token" }; } };
        },
    });

    await loaded.start();

    assert.deepEqual(loaded.requests.map((request) => request.url), ["/api/tv/name", "/api/tv/register"]);
    assert.equal(JSON.parse(loaded.requests[1].options.body).name, "PC - Windows");
    assert.equal(loaded.context.token, "new-token");
    assert.equal(loaded.stored.get("tvToken"), "new-token");
    assert.equal(loaded.startedWithToken, "new-token");
});
