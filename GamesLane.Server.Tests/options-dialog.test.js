"use strict";

const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const test = require("node:test");
const vm = require("node:vm");

const source = fs.readFileSync(path.join(__dirname, "..", "GamesLane.Server", "wwwroot", "common.js"), "utf8").replace(/\r\n/g, "\n");
const line = (start) => source.slice(source.indexOf(start), source.indexOf("\n", source.indexOf(start)));
const sameOptions = vm.runInNewContext(`${line("const turnedOff =")}\n${line("const sameOptions =")}\nsameOptions`);

test("options applied without a change are told from changed ones, whatever the order of the choices turned off", () => {
    const options = [{ key: "mode", kind: "Choice" }, { key: "cards", kind: "Set" }];
    assert.equal(sameOptions(options, { mode: "Basic", cards: "" }, { mode: "Basic", cards: "" }), true);
    assert.equal(sameOptions(options, { mode: "Basic", cards: "a,b" }, { mode: "Basic", cards: "b,a" }), true);
    assert.equal(sameOptions(options, { mode: "Basic", cards: "" }, { mode: "Advanced", cards: "" }), false);
    assert.equal(sameOptions(options, { mode: "Basic", cards: "a" }, { mode: "Basic", cards: "a,b" }), false);
    assert.equal(sameOptions([options[0]], { mode: "Basic", cards: "a" }, { mode: "Basic", cards: "" }), true);
});
