"use strict";

const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const test = require("node:test");
const vm = require("node:vm");

const source = fs.readFileSync(path.join(__dirname, "..", "GamesLane.Server", "wwwroot", "home.js"), "utf8").replace(/\r\n/g, "\n");

function loadTvDeviceName() {
    const context = {
        t: (key, values = {}) => {
            if (key === "{type} - {name}") return `${values.type} - ${values.name}`;
            return key;
        },
    };
    const start = source.indexOf("function tvDeviceName(");
    assert.notEqual(start, -1, "tvDeviceName is defined in home.js");
    const end = source.indexOf("\n}\n", start);
    assert.notEqual(end, -1, "tvDeviceName has a function body");
    vm.runInNewContext(`${source.slice(start, end + 2)}\nthis.testFunction = tvDeviceName;`, context);
    return context.testFunction;
}

const tvDeviceName = loadTvDeviceName();

test("the menu precedes saved games and the optional offers", () => {
    const html = fs.readFileSync(path.join(__dirname, "..", "GamesLane.Server", "wwwroot", "index.html"), "utf8");
    const ids = ["menu", "saved-games", "waiting-games", "run-as-tv", "install-app"];
    const positions = ids.map((id) => html.indexOf(`id="${id}"`));
    assert.ok(positions.every((position) => position >= 0));
    assert.ok(positions.every((position, index) => index === 0 || position > positions[index - 1]));
});

test("switching between the menu and game list starts at the top of the content area", () => {
    const elements = {
        menu: { hidden: false },
        "saved-games": { hidden: false },
        picker: { hidden: true },
        "picker-title": { textContent: "" },
        "home-logo": { hidden: false },
        "home-link": { hidden: true },
    };
    const scrolls = [];
    const shown = [];
    const context = {
        PICKS: { "private-create": { title: "Create a private game" } },
        pick: null,
        hasSavedGames: true,
        $: (id) => elements[id],
        t: (text) => text,
        fitHomeLink: () => shown.push([elements["home-logo"].hidden, elements["home-link"].hidden]),
        document: { querySelector: () => ({ scrollTo: (x, y) => scrolls.push([x, y]) }) },
    };
    const start = source.indexOf("function showView(");
    const end = source.indexOf("\n}\n", start);
    assert.ok(start >= 0 && end > start);
    vm.runInNewContext(`${source.slice(start, end + 2)}\nshowView("private-create"); showView(null);`, context);
    assert.deepEqual(scrolls, [[0, 0], [0, 0]]);
    assert.deepEqual(shown, [[true, false], [false, true]], "the house takes the GamesLane name's place over the list");
    assert.equal(elements.menu.hidden, false);
    assert.equal(elements["saved-games"].hidden, false);
    assert.equal(elements.picker.hidden, true);
});

test("the TV name includes a device type and model when available", () => {
    assert.equal(tvDeviceName({
        userAgent: "Mozilla/5.0 (Linux; Android 15; Pixel 8) Mobile",
        platform: "Android",
        mobile: true,
        model: "Pixel 8",
        maxTouchPoints: 5,
    }), "Phone - Pixel 8");
});

test("the TV name falls back to platform and recognizes iPad desktop mode", () => {
    assert.equal(tvDeviceName({
        userAgent: "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15)",
        platform: "MacIntel",
        mobile: false,
        model: "",
        maxTouchPoints: 5,
    }), "Tablet - iPad");
    assert.equal(tvDeviceName({
        userAgent: "Mozilla/5.0 (Windows NT 10.0; Win64; x64)",
        platform: "Windows",
        mobile: false,
        model: "",
        maxTouchPoints: 0,
    }), "PC - Windows");
});

test("the generated TV name stays within the server's 30-character limit", () => {
    const name = tvDeviceName({
        userAgent: "Mozilla/5.0 (Linux; Android 15; Tablet)",
        platform: "Android",
        mobile: false,
        model: "A very long device model name that exceeds the limit",
        maxTouchPoints: 5,
    });
    assert.ok(name.length <= 30);
    assert.ok(name.startsWith("Tablet - "));
});
