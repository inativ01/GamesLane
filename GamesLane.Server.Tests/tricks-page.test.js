"use strict";

const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const test = require("node:test");
const vm = require("node:vm");

const wwwroot = path.join(__dirname, "..", "GamesLane.Server", "wwwroot");
const read = (file) => fs.readFileSync(path.join(wwwroot, file), "utf8").replace(/\r\n/g, "\n");

function loadFunction(file, name, globals = {}) {
    const source = read(file);
    const start = source.indexOf(`function ${name}(`);
    assert.notEqual(start, -1, `${name} is defined in ${file}`);
    const end = source.indexOf("\n}\n", start);
    assert.notEqual(end, -1, `${name} has a function body`);
    const context = { ...globals };
    vm.runInNewContext(`${source.slice(start, end + 2)}\nthis.testFunction = ${name};`, context);
    return context.testFunction;
}

// t() as in i18n.js, in English: the key with its {name} parts filled in.
const t = (text, values = {}) => text.replace(/\{(\w+)\}/g, (_, key) => String(values[key]));
const names = ["Ann", "Ben", "Cid", "Dot"];
const state = { seats: names.map((name) => ({ name })) };
const trickPlayerName = (s, seat) => names[seat];
const view = (mySeats, hands = []) => ({ mySeats, private: { hands } });

test("hearts: the shooter is asked to choose how the moon scores while everyone else waits for them", () => {
    const statusText = loadFunction("hearts.js", "statusText", {
        t,
        trickPlayerName,
        myHands: (game, v) => v.private.hands,
        PASS_TEXTS: {},
    });
    const game = { phase: "MoonChoice", moonShooter: 2, turn: 2, winners: [] };

    assert.equal(statusText(game, state, view([2], [{ seat: 2 }])), "👉 You shot the moon! Choose how it scores");
    assert.equal(statusText(game, state, view([0], [{ seat: 0 }])), "⏳ Cid shot the moon and is choosing how it scores");
    assert.equal(statusText(game, state, view([])), "⏳ Cid shot the moon and is choosing how it scores");
});

test("spades: a blind nil bidder gives 2 cards or keeps theirs, the partner gives 2 back, and the others wait", () => {
    const players = (toGive) => [0, 1, 2, 3].map((seat) => ({ seat, blind: seat === 0, toGive: toGive[seat] }));
    const globals = {
        t,
        trickPlayerName,
        myHands: (game, v) => v.private.hands,
        playerOf: (game, seat) => game.players.find((p) => p.seat === seat),
        partnerOf: (seat) => (seat + 2) % 4,
        giving: (game) => game.players.filter((p) => p.toGive > 0).map((p) => p.seat),
    };
    const statusText = loadFunction("spades.js", "statusText", globals);
    const bidder = { phase: "Exchanging", players: players([2, 0, 0, 0]) };
    const partner = { phase: "Exchanging", players: players([0, 0, 2, 0]) };

    assert.equal(statusText(bidder, state, view([0], [{ seat: 0 }])), "👉 Give Cid 2 cards, or keep your cards");
    assert.equal(statusText(bidder, state, view([2], [{ seat: 2 }])), "⏳ Waiting for Ann to give cards");
    assert.equal(statusText(partner, state, view([2], [{ seat: 2 }])), "👉 Give 2 cards back to Ann");
    assert.equal(statusText(partner, state, view([])), "⏳ Waiting for Cid to give cards");
});

test("options: a question shows only while the answers it depends on are chosen", () => {
    const source = read("common.js");
    const start = source.indexOf("const applies =");
    const context = {};
    vm.runInNewContext(`${source.slice(start, source.indexOf(";\n", start) + 2)}\nthis.applies = applies;`, context);
    const options = [
        { key: "nil" },
        { key: "blindNil", shownWhen: { key: "nil", values: ["Yes"] } },
        { key: "blindNilExchange", shownWhen: { key: "blindNil", values: ["Yes", "Behind"] } },
        { key: "losingScore" },
    ];
    const shown = (values) => options.filter((option) => context.applies(option, values, options)).map((option) => option.key);

    assert.deepEqual(shown({ nil: "Yes", blindNil: "No" }), ["nil", "blindNil", "losingScore"]);
    assert.deepEqual(shown({ nil: "Yes", blindNil: "Yes" }), ["nil", "blindNil", "blindNilExchange", "losingScore"]);
    assert.deepEqual(shown({ nil: "Yes", blindNil: "Behind" }), ["nil", "blindNil", "blindNilExchange", "losingScore"]);
    assert.deepEqual(shown({ nil: "No", blindNil: "Yes" }), ["nil", "losingScore"]);
});

test("options: each option is a question with a list of its answers, and a set opens to its tick boxes", () => {
    const source = read("common.js");
    const dialog = source.slice(source.indexOf("function openOptionsDialog("), source.indexOf("function lobbyStatus("));
    assert.match(dialog, /document\.createElement\("select"\)/);
    assert.match(dialog, /el\("details", "option option-set"/);
    assert.doesNotMatch(dialog, /"radio"/);
});

test("options: an option whose default follows another option takes the new default when that option changes, unless the user changed it", () => {
    const dialog = read("common.js").split("function openOptionsDialog(")[1].split("function lobbyStatus(")[0];
    assert.match(dialog, /option\.defaultBy\?\.values\[values\[option\.defaultBy\.key\]\] \?\? option\.default/);
    assert.match(dialog, /shown\[option\.key\] === defaultOf\(option, shown\)/);
    assert.match(dialog, /item\(option\)\.querySelector\("select"\)\.value = defaultOf\(option, now\)/);
});
