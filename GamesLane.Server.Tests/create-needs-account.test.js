"use strict";

const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const test = require("node:test");

const wwwroot = path.join(__dirname, "..", "GamesLane.Server", "wwwroot");
const common = fs.readFileSync(path.join(wwwroot, "common.js"), "utf8");
const home = fs.readFileSync(path.join(wwwroot, "home.js"), "utf8");

test("Guests who tap Start a new game get the profile at creating an account instead of the list of games", () => {
    assert.match(home, /if \(button\.dataset\.pick\.endsWith\("-create"\) && await needsAccountToCreate\(button\.dataset\.pick\)\) return;\s+openPicker\(button\.dataset\.pick\);/);
    assert.match(home, /if \(account\?\.kind !== "Guest"\) return false;\s+openProfileDialog\(\{ createPick \}\);/);
});

test("Creating a game from a list of games or after Join a game finds none also asks guests to log in first", () => {
    assert.match(home, /async function startGame\(gameType, isPublic\) \{\s+if \(await needsAccountToCreate\(isPublic \? "public-create" : "private-create"\)\) return;/);
    assert.match(home, /startGame\(gameType, true\);/);
});

test("The profile says why and opens at creating an account, and the list of games shows after logging in", () => {
    assert.match(common, /\$\{createPick \? `<p class="hint">\$\{t\("Log in or create an account to start a new game"\)\}<\/p>` : ""\}/);
    assert.match(common, /if \(signUp \|\| createPick\) dialog\.querySelector\('\[data-tab="register"\]'\)\.click\(\);/);
    assert.match(common, /if \(createPick\) sessionStorage\.removeItem\(CREATE_AFTER_LOGIN_KEY\);/);
    assert.match(common, /if \(!creating && \(reopenProfile \|\| isNewExternalUser/);
    assert.match(home, /if \(createPick in PICKS && account\?\.kind !== "Guest"\) openPicker\(createPick\);/);
});

test("Guests see the game options but get Log in or create account instead of changing them", () => {
    assert.match(common, /const canChange = !creatorOnly && !isGuest;/);
    assert.match(common, /note\.textContent = t\("Log in or create an account to change the options"\);/);
    assert.match(common, /<div class="actions" \$\{!creatorOnly && isGuest \? "" : "hidden"\}>\s+<button type="button" class="secondary small" data-sign-up>\$\{t\("Log in or create account"\)\}<\/button>/);
    assert.match(common, /dialog\.close\(\);\s+openProfileDialog\(\{ signUp: true \}\);/);
});
