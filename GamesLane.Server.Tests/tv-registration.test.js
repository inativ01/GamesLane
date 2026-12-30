"use strict";

const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const test = require("node:test");
const vm = require("node:vm");

const source = fs.readFileSync(path.join(__dirname, "..", "GamesLane.Server", "wwwroot", "tv.js"), "utf8").replace(/\r\n/g, "\n");
const common = fs.readFileSync(path.join(__dirname, "..", "GamesLane.Server", "wwwroot", "common.js"), "utf8").replace(/\r\n/g, "\n");

function commonFunction(name, context) {
    const asyncStart = common.indexOf(`async function ${name}(`);
    const start = asyncStart >= 0 ? asyncStart : common.indexOf(`function ${name}(`);
    const end = common.indexOf("\n}\n", start);
    assert.ok(start >= 0 && end > start);
    vm.runInNewContext(`${common.slice(start, end + 2)}\nthis.fn = ${name};`, context);
    return context.fn;
}

test("the profile closes only when a pointer press and release are outside", () => {
    const listeners = {};
    let closed = 0;
    const dialog = {
        addEventListener: (type, listener) => { listeners[type] = listener; },
        getBoundingClientRect: () => ({ left: 10, right: 110, top: 20, bottom: 120 }),
        close: () => { closed++; },
    };
    commonFunction("setUpProfileDismissal", {})(dialog);
    const inside = { target: dialog, clientX: 50, clientY: 50 };
    const child = { target: {}, clientX: 50, clientY: 50 };
    const outside = { target: dialog, clientX: 5, clientY: 50 };
    for (const [down, up] of [[inside, inside], [child, child], [inside, outside], [outside, inside]]) {
        listeners.pointerdown(down);
        listeners.click(up);
        assert.equal(closed, 0);
    }
    listeners.pointerdown(outside);
    listeners.pointercancel();
    listeners.click(outside);
    assert.equal(closed, 0);
    listeners.pointerdown(outside);
    listeners.click(outside);
    assert.equal(closed, 1);
});

test("profile text fields meet the iOS focus-zoom threshold", () => {
    const styles = fs.readFileSync(path.join(__dirname, "..", "GamesLane.Server", "wwwroot", "styles.css"), "utf8");
    const rule = styles.match(/\.profile-dialog input[^{]*\{([^}]+)\}/);
    const minimum = rule?.[1].match(/font-size:\s*max\(1em,\s*(\d+)px\)/);
    assert.ok(minimum && Number(minimum[1]) >= 16);
});

test("the profile is top-aligned and fits within the viewport", () => {
    const styles = fs.readFileSync(path.join(__dirname, "..", "GamesLane.Server", "wwwroot", "styles.css"), "utf8");
    const rule = styles.match(/\.profile-dialog\s*\{([^}]+)\}/)?.[1];
    assert.match(rule, /margin:\s*calc\(1rem \+ env\(safe-area-inset-top\)\)\s+auto\s+auto/);
    assert.match(rule, /max-height:\s*min\(90vh,\s*calc\(100dvh - 2rem - env\(safe-area-inset-top\)\)\)/);
});

test("successful account changes reopen the profile, while failures and deletion do not", async () => {
    const stored = new Map();
    const reloads = [];
    const context = {
        token: "old",
        PREVIOUS_TOKEN_KEY: "previous",
        PROFILE_AFTER_RELOAD_KEY: "profile",
        sessionStorage: { setItem: (key, value) => stored.set(key, value) },
        location: { reload: () => reloads.push(true) },
        saveToken: (value) => { context.token = value; },
        postJson: async () => ({ ok: true, json: async () => ({ accessToken: "new" }) }),
        t: (text) => text,
        translateServerText: (text) => text,
    };
    context.reloadWithProfile = commonFunction("reloadWithProfile", context);
    const submit = commonFunction("submitAccount", context);
    const error = { textContent: "" };
    assert.equal(await submit("/auth/login", {}, error, { changesUser: true, reopenProfile: true }), true);
    assert.equal(stored.get("previous"), "old");
    assert.equal(stored.get("profile"), "1");
    assert.equal(context.token, "new");
    stored.delete("profile");
    await submit("/auth/delete", {}, error);
    assert.equal(stored.has("profile"), false);
    context.postJson = async () => ({ ok: false, status: 400, json: async () => ({ error: "Invalid" }) });
    assert.equal(await submit("/auth/login", {}, error, { reopenProfile: true }), false);
    assert.equal(stored.has("profile"), false);
    assert.equal(error.textContent, "Invalid");
    assert.equal(reloads.length, 2);
});

test("external sign-in reopens the profile only after a successful exchange", async () => {
    for (const kind of ["external", "app", "apple"]) {
        for (const ok of [true, false]) {
            const stored = new Map();
            const context = {
                params: new URLSearchParams(`signin=${kind}`),
                location: { href: "https://example.test/?signin=" + kind },
                history: { replaceState() {} },
                sessionStorage: {
                    getItem: (key) => stored.get(key) ?? null,
                    setItem: (key, value) => stored.set(key, value),
                    removeItem: (key) => stored.delete(key),
                },
                APP_SIGNIN_CODE_KEY: "code",
                APP_SIGNIN_VERIFIER_KEY: "verifier",
                APP_SIGNIN_NAME_KEY: "name",
                APP_SIGNIN_AUTHORIZATION_KEY: "authorization",
                PROFILE_AFTER_RELOAD_KEY: "profile",
                isNewExternalUser: false,
                showBusy() {},
                hideBusy() {},
                showError() {},
                saveToken() {},
                t: (text) => text,
                postJson: async () => ({ ok, json: async () => ({ accessToken: "new", isNew: false }) }),
                fetch: async () => ({ ok, json: async () => ({ accessToken: "new", isNew: false }) }),
                URL,
            };
            await commonFunction("completeExternalSignIn", context)();
            assert.equal(stored.has("profile"), ok, `${kind}, successful: ${ok}`);
        }
    }
});

test("uploading a profile picture reopens the profile only on success", async () => {
    for (const ok of [true, false]) {
        let reopened = 0;
        const context = {
            createImageBitmap: async () => ({ width: 128, height: 128 }),
            document: {
                createElement: () => ({
                    getContext: () => ({ drawImage() {} }),
                    toBlob: (callback) => callback({ type: "image/webp" }),
                }),
            },
            authFetch: async () => ({ ok, json: async () => ok ? { accessToken: "new" } : { error: "Upload failed" } }),
            saveToken() {},
            reloadWithProfile: () => { reopened++; },
            translateServerText: (text) => text,
            t: (text) => text,
        };
        const error = { textContent: "" };
        assert.equal(await commonFunction("uploadIcon", context)({}, error), ok);
        assert.equal(reopened, ok ? 1 : 0);
        if (!ok) assert.equal(error.textContent, "Upload failed");
    }
});

test("profile reopening is consumed once after the account is ready", async () => {
    const stored = new Map([["profile", "1"]]);
    let opened = 0;
    const start = common.indexOf("const accountReady = (async () => {");
    const end = common.indexOf("\n})();", start);
    assert.ok(start >= 0 && end > start);
    const run = async (signedIn) => {
        const context = {
            account: null,
            tvDisplay: false,
            isNewExternalUser: false,
            PROFILE_AFTER_RELOAD_KEY: "profile",
            PENDING_TV_KEY: "tv",
            SIGN_UP_CARD_TAPPED_KEY: "tapped",
            ACCOUNT_CREATED_KEY: "created",
            CREATE_AFTER_LOGIN_KEY: "create",
            SETTINGS_EVENT: "settings",
            reportSignUpCard() {},
            sessionStorage: {
                getItem: (key) => stored.get(key) ?? null,
                removeItem: (key) => stored.delete(key),
            },
            completeExternalSignIn: async () => {},
            agreeToTerms: async () => {},
            fetchAccount: async () => ({ signedIn }),
            becomeGuest: async () => false,
            saveToken() {},
            renderAccount() {},
            dispatchEvent() {},
            setUpFeedbackLink() {},
            openProfileDialog: () => { opened++; },
            Event: class {},
        };
        vm.runInNewContext(`${common.slice(start, end + 6)}\nthis.ready = accountReady;`, context);
        await context.ready;
    };
    await run(false);
    assert.equal(stored.get("profile"), "1");
    await run(true);
    assert.equal(opened, 1);
    assert.equal(stored.has("profile"), false);
    await run(true);
    assert.equal(opened, 1);
});

test("the profile does not reopen after a guest who tapped Start a new game logs in", async () => {
    const start = common.indexOf("const accountReady = (async () => {");
    const end = common.indexOf("\n})();", start);
    const run = async (stored, kind) => {
        let opened = 0;
        const context = {
            account: null,
            tvDisplay: false,
            isNewExternalUser: false,
            PROFILE_AFTER_RELOAD_KEY: "profile",
            PENDING_TV_KEY: "tv",
            SIGN_UP_CARD_TAPPED_KEY: "tapped",
            ACCOUNT_CREATED_KEY: "created",
            CREATE_AFTER_LOGIN_KEY: "create",
            SETTINGS_EVENT: "settings",
            reportSignUpCard() {},
            sessionStorage: {
                getItem: (key) => stored.get(key) ?? null,
                removeItem: (key) => stored.delete(key),
            },
            agreeToTerms: async () => {},
            completeExternalSignIn: async () => {},
            fetchAccount: async () => ({ signedIn: true, kind }),
            becomeGuest: async () => false,
            saveToken() {},
            renderAccount() {},
            dispatchEvent() {},
            setUpFeedbackLink() {},
            openProfileDialog: () => { opened++; },
            Event: class {},
        };
        vm.runInNewContext(`${common.slice(start, end + 6)}\nthis.ready = accountReady;`, context);
        await context.ready;
        return opened;
    };

    assert.equal(await run(new Map([["profile", "1"], ["create", "private-create"]]), "Registered"), 0);
    assert.equal(await run(new Map([["profile", "1"], ["create", "private-create"]]), "Guest"), 1);
    assert.equal(await run(new Map([["profile", "1"]]), "Registered"), 1);
});

test("an account created after tapping the sign-up card is counted once", async () => {
    const start = common.indexOf("const accountReady = (async () => {");
    const end = common.indexOf("\n})();", start);
    const run = async (stored, { kind, isNewExternalUser = false }) => {
        const reported = [];
        const context = {
            account: null,
            tvDisplay: false,
            isNewExternalUser,
            PROFILE_AFTER_RELOAD_KEY: "profile",
            PENDING_TV_KEY: "tv",
            SIGN_UP_CARD_TAPPED_KEY: "tapped",
            ACCOUNT_CREATED_KEY: "created",
            CREATE_AFTER_LOGIN_KEY: "create",
            SETTINGS_EVENT: "settings",
            sessionStorage: {
                getItem: (key) => stored.get(key) ?? null,
                removeItem: (key) => stored.delete(key),
            },
            completeExternalSignIn: async () => {},
            agreeToTerms: async () => {},
            fetchAccount: async () => ({ signedIn: true, kind }),
            becomeGuest: async () => false,
            saveToken() {},
            transferSeats: async () => {},
            registerForNotifications() {},
            renderAccount() {},
            dispatchEvent() {},
            setUpFeedbackLink() {},
            openProfileDialog() {},
            reportSignUpCard: (step) => reported.push(step),
            Event: class {},
        };
        vm.runInNewContext(`${common.slice(start, end + 6)}\nthis.ready = accountReady;`, context);
        await context.ready;
        assert.equal(stored.has("tapped"), false);
        assert.equal(stored.has("created"), false);
        return reported;
    };

    assert.deepEqual(await run(new Map([["tapped", "1"], ["created", "1"]]), { kind: "Registered" }), ["SignedUp"]);
    assert.deepEqual(await run(new Map([["tapped", "1"]]), { kind: "Google", isNewExternalUser: true }), ["SignedUp"]);
    assert.deepEqual(await run(new Map([["tapped", "1"]]), { kind: "Registered" }), []);
    assert.deepEqual(await run(new Map([["created", "1"]]), { kind: "Registered" }), []);
    assert.deepEqual(await run(new Map([["tapped", "1"], ["created", "1"]]), { kind: "Guest" }), []);
});

test("TV game headers space the key between the QR code and game code, in the language's direction", () => {
    const root = path.join(__dirname, "..", "GamesLane.Server", "wwwroot");
    const styles = fs.readFileSync(path.join(root, "styles.css"), "utf8");
    const rule = styles.match(/html\.tv-display button\.code\s*\{([^}]+)\}/);
    assert.ok(rule);
    const gap = rule[1].match(/gap:\s*([\d.]+)rem\s*;/);
    assert.ok(gap && Number(gap[1]) >= 0.6);
    // The QR code, key and code follow the page's direction; only the code itself always reads left to right.
    assert.doesNotMatch(rule[1], /direction:/);
    assert.match(styles, /html\.tv-display \.code strong\s*\{[^}]*direction:\s*ltr\s*;/);
    const pages = fs.readdirSync(root).filter((file) => file.endsWith(".html"));
    const games = pages.filter((file) => fs.readFileSync(path.join(root, file), "utf8").includes('id="session-code"'));
    assert.ok(games.length > 0);
    for (const file of games) {
        const html = fs.readFileSync(path.join(root, file), "utf8");
        assert.match(html, /<span aria-hidden="true">🔑<\/span>\s*<strong id="session-code">/);
    }
});

test("the session header hides the role, then the key and the GamesLane name, only when needed, and restores them", () => {
    const root = path.join(__dirname, "..", "GamesLane.Server", "wwwroot");
    const common = fs.readFileSync(path.join(root, "common.js"), "utf8").replace(/\r\n/g, "\n");
    const start = common.indexOf("    function fitSessionInfo() {");
    const end = common.indexOf("\n    }\n", start);
    assert.ok(start >= 0 && end >= 0);
    let available = 200;
    const key = { style: {} };
    const sessionLogo = { style: {} };
    const info = { style: {} };
    const name = {
        scrollWidth: 100,
        get clientWidth() { return available - (info.style.display === "none" ? 0 : 20) - (key.style.display === "none" ? 0 : 15); },
    };
    info.closest = () => ({ querySelector: () => name });
    const code = { closest: () => ({ querySelector: () => key }) };
    let titleFits = 0;
    const context = { $: (id) => id === "session-info" ? info : code, tvDisplay: false, sessionLogo, fitTvTitle: () => titleFits++ };
    vm.runInNewContext(`${common.slice(start, end + 6)}\nthis.fit = fitSessionInfo;`, context);

    context.fit();
    assert.equal(info.style.display, "");
    assert.equal(key.style.display, "");
    available = 130;
    context.fit();
    assert.equal(info.style.display, "none");
    assert.equal(key.style.display, "");
    assert.equal(sessionLogo.style.display, "");
    available = 110;
    context.fit();
    assert.equal(info.style.display, "none");
    assert.equal(key.style.display, "none");
    assert.equal(sessionLogo.style.display, "none");
    assert.equal(titleFits, 0);
    context.tvDisplay = true;
    context.fit();
    assert.equal(titleFits, 1);
    assert.equal(key.style.display, "");
    context.tvDisplay = false;
    available = 200;
    context.fit();
    assert.equal(info.style.display, "");
    assert.equal(key.style.display, "");
    assert.equal(sessionLogo.style.display, "");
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

test("a TV shrinks a long game name and the code together, down to half their size", () => {
    const common = fs.readFileSync(path.join(__dirname, "..", "GamesLane.Server", "wwwroot", "common.js"), "utf8").replace(/\r\n/g, "\n");
    const start = common.indexOf("    function fitTvTitle(name, texts) {");
    const end = common.indexOf("\n    }\n", start);
    assert.ok(start >= 0 && end >= 0);
    let widthPerPixel = 5;
    const name = { style: {}, clientWidth: 300, get scrollWidth() { return widthPerPixel * (parseFloat(this.style.fontSize) || 64); } };
    const code = { style: {} };
    const context = { getComputedStyle: () => ({ fontSize: "64px" }) };
    vm.runInNewContext(`${common.slice(start, end + 6)}\nthis.fit = fitTvTitle;`, context);
    const sizes = () => [name.style.fontSize, code.style.fontSize];

    context.fit(name, [name, code]);
    assert.deepEqual(sizes(), ["60px", "60px"]);
    widthPerPixel = 20;
    context.fit(name, [name, code]);
    assert.deepEqual(sizes(), ["32px", "32px"]);
    widthPerPixel = 1;
    context.fit(name, [name, code]);
    assert.deepEqual(sizes(), ["", ""]);
});
