"use strict";

const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const test = require("node:test");

const wwwroot = path.join(__dirname, "..", "GamesLane.Server", "wwwroot");
const common = fs.readFileSync(path.join(wwwroot, "common.js"), "utf8");

test("Play again and Back to the lobby are only in the results screen and the results bar, never on the game screen", () => {
    const gamePages = fs.readdirSync(wwwroot).filter((name) => name.endsWith(".html"))
        .filter((name) => fs.readFileSync(path.join(wwwroot, name), "utf8").includes('id="game-screen"'));
    assert.ok(gamePages.length >= 17, "every game page is checked");
    for (const name of gamePages) {
        const html = fs.readFileSync(path.join(wwwroot, name), "utf8");
        assert.doesNotMatch(html, /id="play-again"|id="to-lobby"/, `${name} has no Play again or Back to the lobby of its own`);
    }
    assert.doesNotMatch(common, /\$\("play-again"\)|\$\("to-lobby"\)/);
    assert.match(common, /el\("div", "results-bar"\)/);
    assert.match(common, /button\("See the board", "secondary", collapse, " ▾"\)/);
    assert.match(common, /button\("Results", "secondary", \(\) => \{/);
});
