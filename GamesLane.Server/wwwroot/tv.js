"use strict";

// The web TV app (tv.html), for TVs with a browser or a web view (Google TV / Android TV, LG, Samsung): the same steps as
// the Apple TV app (TvModel.swift). The TV registers once (POST /api/tv/register, the token kept in this browser),
// connects to the hub as the TV (TvConnect, TvUpdated), shows its pairing code and QR code, then the user it is linked
// to, and the game they open: the game's own page in a frame, as an observer (?display=tv, see tvDisplay in common.js),
// in the user's language and with their cards (?cards= and ?colors=, see userSettings in common.js). ?name= gives the TV's name (e.g. from the Android TV app); without it the server names it.

const TV_TOKEN_KEY = "tvToken";
const requestedName = new URLSearchParams(location.search).get("name");
// GameSessionStore.PageFor on the server (checked by a test).
const TV_GAME_PAGES = {
    TicTacToe: "/tictactoe.html", PokerHeist: "/poker-heist.html", Backgammon: "/backgammon.html",
    RichManPoorMan: "/rich-man-poor-man.html", FiveDice: "/five-dice.html", FinalCard: "/final-card.html", Yaniv: "/yaniv.html",
    Hearts: "/hearts.html", Spades: "/spades.html", Dominoes: "/dominoes.html", TileRummy: "/tile-rummy.html",
    ClassicRummy: "/classic-rummy.html", Spit: "/spit.html",
    WolfAndSheep: "/wolf-and-sheep.html", Mancala: "/mancala.html", NineMensMorris: "/nine-mens-morris.html",
    Canasta: "/canasta.html", Speed: "/speed.html",
};
const RETRY_DELAYS = [0, 2000, 5000];
// The game's page is laid out 960 pixels wide (as the Apple TV app lays out 1920 points) and scaled to the screen, so a
// game looks the same on every TV and in every window.
const TV_PAGE_WIDTH = 960;
const panel = document.getElementById("tv-panel");
const frame = document.getElementById("tv-game");
const reconnecting = document.getElementById("tv-reconnecting");
let token = localStorage.getItem(TV_TOKEN_KEY);
let nameSynced = false;
let status = null;
let connected = false;
let codeTimer = 0;
let gameUrl = "about:blank";
let missingSession = null;

function fitFrame() {
    const scale = window.innerWidth / TV_PAGE_WIDTH;
    frame.style.width = `${TV_PAGE_WIDTH}px`;
    frame.style.height = `${window.innerHeight / scale}px`;
    frame.style.transform = `scale(${scale})`;
}
fitFrame();
window.addEventListener("resize", fitFrame);

const sleep = (ms) => new Promise((resolve) => setTimeout(resolve, ms));
const unauthorized = (err) => /\b401\b/.test(String(err ?? ""));

// The TV's texts in the language of the user it shows, otherwise in the TV's own (as t() in i18n.js).
function tvLanguage() {
    const code = status?.viewer?.language;
    return offeredLanguages.find((lang) => lang.code === code) ?? language;
}

function say(text, values = {}) {
    const translated = TRANSLATIONS[tvLanguage().code]?.[text] ?? text;
    return translated.replace(/\{(\w+)\}/g, (match, name) => (name in values ? String(values[name]) : match));
}

function node(tag, className, ...children) {
    const element = document.createElement(tag);
    if (className) element.className = className;
    element.append(...children);
    return element;
}

function icon(value) {
    if (!value?.startsWith("/")) return node("span", "tv-icon", value ?? "");
    return Object.assign(node("img", "tv-icon"), { src: value, alt: "" });
}

// The game's page as the TV shows it: an observer, in the user's language and with their cards.
function gamePageUrl(viewer, session, languageCode) {
    const query = new URLSearchParams({ session, display: "tv", lang: languageCode,
        cards: viewer.cards ?? "New", colors: viewer.cardColors ?? "Four" });
    return `${TV_GAME_PAGES[viewer.gameType]}?${query}`;
}

function render() {
    const lang = tvLanguage();
    document.documentElement.lang = lang.code;
    document.documentElement.dir = lang.rtl ? "rtl" : "ltr";
    reconnecting.textContent = say("Reconnecting…");
    reconnecting.hidden = !status || connected;

    const viewer = status?.viewer;
    const session = viewer?.sessionId && TV_GAME_PAGES[viewer.gameType] && missingSession !== viewer.sessionId ? viewer.sessionId : null;
    const url = session ? gamePageUrl(viewer, session, lang.code) : "about:blank";
    if (url !== gameUrl) {
        gameUrl = url;
        // Replaced, not added to the history, so the remote's Back button leaves the app.
        frame.contentWindow.location.replace(url);
    }
    frame.hidden = !session;
    panel.hidden = Boolean(session);

    if (!status) {
        panel.replaceChildren(node("p", "tv-message", say("Connecting…")));
    } else if (!viewer) {
        const pairUrl = `${location.origin}/pair/${encodeURIComponent(status.code)}`;
        const qr = Object.assign(node("img", "tv-qr"), { src: `/api/tv/qr?text=${encodeURIComponent(pairUrl)}`, alt: "" });
        const lines = [
            node("p", "tv-message", say("Scan the QR code with your phone, or enter this code in your GamesLane profile")),
            node("p", "tv-code", status.code),
            node("p", "tv-muted", location.host),
        ];
        if (status.pairedWith.length > 0) {
            lines.push(node("p", "tv-muted", say("Paired with {names}", { names: status.pairedWith.join(", ") })));
        }
        panel.replaceChildren(qr, node("div", "tv-pairing", ...lines));
    } else if (!session) {
        panel.replaceChildren(icon(viewer.icon), node("p", "tv-message", say("Waiting for {name} to open a game…", { name: viewer.name })));
    }
}

function apply(next) {
    status = next;
    if (missingSession && missingSession !== status.viewer?.sessionId) missingSession = null;
    clearTimeout(codeTimer);
    codeTimer = setTimeout(tvConnect, Math.max(Date.parse(status.codeExpiresAt) - Date.now(), 1000));
    render();
}

async function tvConnect() {
    try {
        apply(await connection.invoke("TvConnect"));
    } catch {
        // The connection was lost: the TV asks again once it is back.
    }
}

const connection = new signalR.HubConnectionBuilder()
    .withUrl("/hubs/game", { accessTokenFactory: () => token })
    .withAutomaticReconnect({
        nextRetryDelayInMilliseconds: (context) => (unauthorized(context.retryReason) ? null : RETRY_DELAYS[context.previousRetryCount] ?? 10000),
    })
    .withKeepAliveInterval(5000)
    .withServerTimeout(10000)
    .build();

connection.on("TvUpdated", apply);
connection.onreconnecting(() => { connected = false; render(); });
connection.onreconnected(() => { connected = true; tvConnect(); });
let closing = false;
connection.onclose((err) => {
    connected = false;
    render();
    if (!closing) start(unauthorized(err));
});

// Registers the TV if it has no token yet, or updates its name if the launch address supplies one.
async function start(refused = false) {
    if (refused) {
        localStorage.removeItem(TV_TOKEN_KEY);
        token = null;
        nameSynced = false;
        status = null;
        render();
    }
    while (true) {
        while (!token) {
            const response = await fetch("/api/tv/register", {
                method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify({ name: requestedName }),
            }).catch(() => null);
            if (response?.ok) {
                token = (await response.json()).accessToken;
                localStorage.setItem(TV_TOKEN_KEY, token);
                nameSynced = Boolean(requestedName);
            } else {
                await sleep(5000);
            }
        }
        if (!requestedName || nameSynced) break;

        const response = await fetch("/api/tv/name", {
            method: "POST",
            headers: { "Content-Type": "application/json", Authorization: `Bearer ${token}` },
            body: JSON.stringify({ name: requestedName }),
        }).catch(() => null);
        if (response?.ok) {
            token = (await response.json()).accessToken;
            localStorage.setItem(TV_TOKEN_KEY, token);
            nameSynced = true;
        } else if (response?.status === 401) {
            localStorage.removeItem(TV_TOKEN_KEY);
            token = null;
        } else {
            await sleep(5000);
        }
    }
    try {
        await connection.start();
    } catch (err) {
        if (!unauthorized(err)) await sleep(5000);
        return start(unauthorized(err));
    }
    connected = true;
    await tvConnect();
}

// The game page tells when its game cannot be found: the waiting screen shows until the user opens another.
addEventListener("message", (event) => {
    if (event.origin === location.origin && event.data?.tvGameNotFound && event.data.tvGameNotFound === status?.viewer?.sessionId) {
        missingSession = event.data.tvGameNotFound;
        render();
    }
});

// The screen stays on: in the Android TV app (its plugin, see common.js), and in browsers that can keep it awake.
let wakeLock = null;
async function keepAwake() {
    window.Capacitor?.Plugins?.GamesLane?.keepAwake?.({ on: true }).catch(() => {});
    if (!document.hidden && !wakeLock && navigator.wakeLock) {
        wakeLock = await navigator.wakeLock.request("screen").catch(() => null);
        wakeLock?.addEventListener("release", () => { wakeLock = null; });
    }
}
document.addEventListener("visibilitychange", keepAwake);
window.addEventListener("pagehide", () => {
    closing = true;
    connection.stop();
});

keepAwake();
render();
start();
