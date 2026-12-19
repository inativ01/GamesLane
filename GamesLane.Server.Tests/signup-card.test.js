"use strict";

const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const test = require("node:test");
const vm = require("node:vm");

const commonSource = fs.readFileSync(path.join(__dirname, "..", "GamesLane.Server", "wwwroot", "common.js"), "utf8").replace(/\r\n/g, "\n");

function loadNextSignUpCard() {
    const gaps = commonSource.match(/const SIGN_UP_CARD_GAPS = (\[[^\]]*\]);/);
    assert.ok(gaps, "SIGN_UP_CARD_GAPS is defined in common.js");
    const start = commonSource.indexOf("function nextSignUpCard(");
    assert.notEqual(start, -1, "nextSignUpCard is defined in common.js");
    const end = commonSource.indexOf("\n}\n", start);
    const context = {};
    vm.runInNewContext(`const SIGN_UP_CARD_GAPS = ${gaps[1]};\n${commonSource.slice(start, end + 2)}\nthis.testFunction = nextSignUpCard;`, context);
    return context.testFunction;
}

test("the sign-up card shows on the first game over, then after 2, 3 and then 4 games without it", () => {
    const nextSignUpCard = loadNextSignUpCard();
    let seen = null;
    const shown = [];
    for (let game = 1; game <= 17; game++) {
        const next = nextSignUpCard(seen);
        if (next.show) shown.push(game);
        seen = next.seen;
    }
    assert.deepEqual(shown, [1, 4, 8, 13]);
});

test("the sign-up card treats anything unreadable as never shown", () => {
    const nextSignUpCard = loadNextSignUpCard();
    for (const seen of [null, undefined, "x", {}, { shown: -1, skipped: 2 }, { shown: 1.5, skipped: "3" }]) {
        assert.deepEqual(JSON.parse(JSON.stringify(nextSignUpCard(seen))), { show: true, seen: { shown: 1, skipped: 0 } });
    }
    assert.deepEqual(JSON.parse(JSON.stringify(nextSignUpCard({ shown: 1, skipped: 0 }))), { show: false, seen: { shown: 1, skipped: 1 } });
});
