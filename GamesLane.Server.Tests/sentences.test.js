"use strict";

const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const test = require("node:test");
const vm = require("node:vm");

const source = fs.readFileSync(path.join(__dirname, "..", "GamesLane.Server", "wwwroot", "common.js"), "utf8").replace(/\r\n/g, "\n");
const start = source.indexOf("function sentences(");
const sentences = vm.runInNewContext(`${source.slice(start, source.indexOf("\n}\n", start) + 2)}\nsentences`);

test("messages one after the other have a full stop between them and none after the last", () => {
    assert.equal(sentences(["Ben doubles to 4", "⏳ Waiting for Ada"]), "Ben doubles to 4. ⏳ Waiting for Ada");
    assert.equal(sentences(["Ada discarded 5♦", "", "Ada called Yaniv!"]), "Ada discarded 5♦. Ada called Yaniv!");
    assert.equal(sentences(["Ada called Yaniv!", "Round 2"]), "Ada called Yaniv! Round 2");
    assert.equal(sentences(["Only one"]), "Only one");
    assert.equal(sentences([undefined, ""]), "");
});
