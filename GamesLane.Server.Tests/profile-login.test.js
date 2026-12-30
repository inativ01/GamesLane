"use strict";

const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const test = require("node:test");

const wwwroot = path.join(__dirname, "..", "GamesLane.Server", "wwwroot");
const common = fs.readFileSync(path.join(wwwroot, "common.js"), "utf8");
const styles = fs.readFileSync(path.join(wwwroot, "styles.css"), "utf8");

test("The chosen Log in or Create account tab keeps its color when tapped", () => {
    assert.match(styles, /\.tabs button:not\(:disabled\):not\(\[aria-selected="true"\]\):hover \{/);
    assert.doesNotMatch(styles, /\.tabs button:not\(:disabled\):hover \{/);
});

test("The provider buttons say Sign up with on Create account and Sign in with on Log in", () => {
    assert.match(common, /const providerText = \(provider\) => tab === "register"\s+\? t\("Sign up with \{provider\}", \{ provider \}\) : t\("Sign in with \{provider\}", \{ provider \}\);/);
    assert.match(common, /labels\.filter\(\(\{ link \}\) => !link\.classList\.contains\("is-busy"\)\)\s+\.forEach\(\(\{ label, provider \}\) => \{ label\.textContent = providerText\(provider\); \}\);/);
});

test("Logging in takes the whole profile dialog, with a button back to the profile", () => {
    assert.match(common, /\[\.\.\.dialog\.children\]\.filter\(\(child\) => !child\.matches\("\.profile-header, \.profile-guest"\)\)\s+\.forEach\(\(child\) => \{ child\.hidden = on; \}\);/);
    assert.match(common, /title\.textContent = on \? t\("Log in or create account"\) : t\("Your profile"\);/);
    assert.match(common, /showLogin\.addEventListener\("click", \(\) => showLoginView\(true\)\);/);
    assert.match(common, /dialog\.querySelector\("\[data-back\]"\)\.addEventListener\("click", \(\) => showLoginView\(false\)\);/);
    assert.match(common, /data-back>\$\{t\("Back to your profile"\)\}<\/button>/);
});
