"use strict";

const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const test = require("node:test");
const vm = require("node:vm");

const source = fs.readFileSync(path.join(__dirname, "..", "GamesLane.Server", "wwwroot", "tv.js"), "utf8").replace(/\r\n/g, "\n");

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
