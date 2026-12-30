"use strict";

const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const test = require("node:test");
const vm = require("node:vm");

const wwwroot = path.join(__dirname, "..", "GamesLane.Server", "wwwroot");
const common = fs.readFileSync(path.join(wwwroot, "common.js"), "utf8").replace(/\r\n/g, "\n");
const read = (name) => fs.readFileSync(path.join(wwwroot, name), "utf8");

test("every game page has the house with Main Lobby in its top bar instead of the GamesLane name", () => {
    const gamePages = fs.readdirSync(wwwroot).filter((name) => name.endsWith(".html") && read(name).includes('id="game-screen"'));
    assert.ok(gamePages.length >= 17, "every game page is checked");
    for (const name of gamePages) {
        const html = read(name);
        assert.match(html, /<a href="\/" class="home-link" data-leave title="Main Lobby" data-i18n-attr="title"><span aria-hidden="true">🏠<\/span><span class="home-link-text" data-i18n>Main Lobby<\/span><\/a>/, name);
    }
});

test("the other pages have the house too, and the GamesLane name is never a link", () => {
    const pages = fs.readdirSync(wwwroot).filter((name) => name.endsWith(".html") && name !== "tv.html");
    for (const name of pages) {
        const html = read(name);
        assert.equal(html.match(/class="home-link"/g)?.length, 1, name);
        assert.doesNotMatch(html, /<a [^>]*>\s*<img[^>]*images\/name\.png/, name);
        assert.equal(/class="page-logo"/.test(html), /^(help|privacy|terms)\b/.test(name), name);
    }
    assert.match(read("index.html"), /<img id="home-logo"[^>]*>\s*<a id="home-link"[^>]* hidden>/);
});

test("the session bar has the GamesLane name in the code's place in the lobby, except on a TV", () => {
    assert.match(common, /\.closest\("\.code"\)\.hidden = state\.isPublic \|\| \(inLobby && !tvDisplay\);\n\s*sessionLogo\.hidden = !inLobby \|\| tvDisplay;/);
});

test("the house loses its text only when the user's name would get too little room", () => {
    const source = common.match(/function fitHomeLink\(\) \{[\s\S]*?\n\}/)[0];
    const iconOnly = (clientWidth, scrollWidth) => {
        const classes = new Set(["icon-only"]);
        const link = { classList: { remove: (name) => classes.delete(name), toggle: (name, on) => (on ? classes.add(name) : classes.delete(name)) } };
        const document = { querySelector: (selector) => (selector === ".home-link" ? link : { clientWidth, scrollWidth }) };
        vm.runInNewContext(`${source}\nfitHomeLink();`, { document });
        return classes.has("icon-only");
    };

    assert.equal(iconOnly(30, 30), false);
    assert.equal(iconOnly(80, 120), false);
    assert.equal(iconOnly(40, 120), true);
    assert.equal(iconOnly(20, 30), true);
});
