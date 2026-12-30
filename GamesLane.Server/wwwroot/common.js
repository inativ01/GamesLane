"use strict";

// Shared by all pages: login, the hub connection, error display, and the game page framework. Texts go through t()
// (see i18n.js), so pages with translations show them in the chosen language.

const $ = (id) => document.getElementById(id);
const params = new URLSearchParams(location.search);

// A game page shown by the web TV app (tv.html, see tv.js) in its frame: <page>?session=CODE&display=tv, with the cards of
// the user it shows (&cards=, &colors=). It logs in as the TV (its token is kept by tv.js), watches the game without the
// top bar, the menu, the chat or the help, always with sounds, and tells tv.js when the game cannot be found.
const tvDisplay = params.get("display") === "tv";
const TV_TOKEN_KEY = "tvToken";
document.documentElement.classList.toggle("tv-display", tvDisplay);

// The iPhone and Android apps (GamesLane.Mobile) and their own features (ios/App/App/GamesLanePlugin.swift and
// android/app/src/main/java/com/gameslane/app/GamesLanePlugin.java): signing in with a provider in the phone's sign-in
// window, vibrating, and turn notifications. appPlugin is null on the website and in app versions without the plugin.
const isNativeApp = window.Capacitor?.isNativePlatform?.() === true;
const appPlugin = isNativeApp ? window.Capacitor.Plugins?.GamesLane ?? null : null;
const appPlatform = isNativeApp ? window.Capacitor.getPlatform?.() ?? "ios" : null;

// Vibrates the device when the user's turn comes: in the apps, and in browsers that can (not Safari).
function vibrateForTurn() {
    if (appPlugin) {
        appPlugin.vibrate().catch(() => {});
    } else {
        navigator.vibrate?.([180, 90, 180]);
    }
}

// Turn notifications in the apps (see TurnNotifier on the server): the app registers the device for the
// logged-in user, in the page's language, on every page, and asks the user to allow notifications once they are seated
// in a game (ask). Without the permission, or in app versions without registerForNotifications, nothing happens.
let notificationsAsked = false;

async function registerForNotifications(ask) {
    if (tvDisplay || typeof appPlugin?.registerForNotifications !== "function" || !token || (ask && notificationsAsked)) return;
    notificationsAsked ||= ask;
    try {
        const device = await appPlugin.registerForNotifications({ ask });
        await postJson("/api/notifications/device", {
            token: device.token, sandbox: device.sandbox, language: language.code, platform: device.platform ?? appPlatform,
        });
    } catch {
        // Not allowed, or the server could not be reached: no notifications this time.
    }
}

// In the apps, the screen stays on while a game is played (e.g. a shared screen on the table), and for
// AWAKE_AFTER_GAME once it is over, so the result can be read; elsewhere it dims as usual. The app keeps the setting
// across pages, so every page starts by turning it off.
const AWAKE_AFTER_GAME = 5 * 60 * 1000;
let screenKeptAwake = null;
let awakePhase = null;
let awakeTimer = 0;

function keepScreenAwake(on) {
    if (tvDisplay || typeof appPlugin?.keepAwake !== "function" || screenKeptAwake === on) return;
    screenKeptAwake = on;
    appPlugin.keepAwake({ on }).catch(() => {});
}

// Keeps the screen on for the session's phase: on while "Playing", on for a while once "Over", off in the lobby.
function keepScreenAwakeFor(phase) {
    if (phase === awakePhase) return;
    awakePhase = phase;
    clearTimeout(awakeTimer);
    keepScreenAwake(phase === "Playing" || phase === "Over");
    if (phase === "Over") awakeTimer = setTimeout(() => keepScreenAwake(false), AWAKE_AFTER_GAME);
}

keepScreenAwake(false);

translatePage();
$("account").before(languagePicker() ?? "");

const GAME_PAGES = {
    TicTacToe: "/tictactoe.html", PokerHeist: "/poker-heist.html", Backgammon: "/backgammon.html",
    RichManPoorMan: "/rich-man-poor-man.html", FiveDice: "/five-dice.html", FinalCard: "/final-card.html", Yaniv: "/yaniv.html",
    Hearts: "/hearts.html",
    Spades: "/spades.html",
    Dominoes: "/dominoes.html",
    TileRummy: "/tile-rummy.html",
    ClassicRummy: "/classic-rummy.html",
    Spit: "/spit.html",
    WolfAndSheep: "/wolf-and-sheep.html",
    Mancala: "/mancala.html",
    NineMensMorris: "/nine-mens-morris.html",
    Canasta: "/canasta.html",
    Speed: "/speed.html",
};
const GAME_TITLES = {
    TicTacToe: "Tic-tac-toe", PokerHeist: "Poker Heist", Backgammon: "Backgammon",
    RichManPoorMan: "Rich Man, Poor Man", FiveDice: "5 Dice", FinalCard: "Final Card", Yaniv: "Yaniv",
    Hearts: "Hearts", Spades: "Spades", Dominoes: "Dominoes", TileRummy: "Tile Rummy", ClassicRummy: "Classic Rummy", Spit: "Spit", Speed: "Speed",
    WolfAndSheep: "Wolf and Sheep", Mancala: "Mancala", NineMensMorris: "Nine Men's Morris", Canasta: "Canasta",
};

// The game whose page this is, or null.
const PAGE_GAME = Object.keys(GAME_PAGES).find((type) => GAME_PAGES[type] === location.pathname) ?? null;

// The games whose cards a user can choose, with the styles each has and its default one (the same as CardPreferences on
// the server, checked by a test). Poker Heist, Canasta and Spit have no tiles, which never overlap; Final Card always has its own cards.
const GAME_CARDS = {
    PokerHeist: { standard: "New", styles: ["New", "Classic"] },
    RichManPoorMan: { standard: "New", styles: ["New", "Classic", "Tiles"] },
    Yaniv: { standard: "New", styles: ["New", "Classic", "Tiles"] },
    Hearts: { standard: "New", styles: ["New", "Classic", "Tiles"] },
    Spades: { standard: "New", styles: ["New", "Classic", "Tiles"] },
    TileRummy: { standard: "Tiles", styles: ["New", "Classic", "Tiles"] },
    ClassicRummy: { standard: "New", styles: ["New", "Classic", "Tiles"] },
    Speed: { standard: "New", styles: ["New", "Classic", "Tiles"] },
    Spit: { standard: "New", styles: ["New", "Classic"] },
    Canasta: { standard: "New", styles: ["New", "Classic"] },
};

const help = startHelp();

// The service worker (sw.js) lets the site be installed as an app (see manifest.webmanifest). It caches nothing.
if ("serviceWorker" in navigator) {
    navigator.serviceWorker.register("/sw.js").catch((err) => console.warn("Could not register the service worker.", err));
}

// The login token is kept per browser tab, so each tab can have its own user.
// A new tab starts with the most recently logged-in user. A guest exists only in their token, which does not expire.
const TOKEN_KEY = "loginToken";
// The login token this tab had before logging in or out. The next page load gives that user's seats to the new user.
const PREVIOUS_TOKEN_KEY = "previousToken";
const PROFILE_AFTER_RELOAD_KEY = "profileAfterReload";
// What the app's sign-in brings back to the reloaded page (see completeExternalSignIn). Declared before
// accountReady, which reads them as soon as the page loads.
const APP_SIGNIN_CODE_KEY = "appSignInCode";
const APP_SIGNIN_VERIFIER_KEY = "appSignInVerifier";
const APP_SIGNIN_NAME_KEY = "appSignInName";
const APP_SIGNIN_AUTHORIZATION_KEY = "appSignInAuthorization";
// A tap on the sign-up card's "Create a free account", and creating an account with a username, kept until the next
// page load (see reportSignUpCard). Declared before accountReady, which reads them.
const SIGN_UP_CARD_TAPPED_KEY = "signUpCardTapped";
const ACCOUNT_CREATED_KEY = "accountCreated";
// The main screen's list of games to show once a guest who tapped Start a new game has logged in (see openProfileDialog).
const CREATE_AFTER_LOGIN_KEY = "createAfterLogin";

// The version of the terms of use this browser's user agreed to (see agreeToTerms). Everyone is asked again when it changes.
const TERMS_KEY = "termsAgreed";
const TERMS_VERSION = "2026-12-30";
const CONTACT_EMAIL = "info@gameslane.party";

// The code of a TV to pair, from the QR code a TV shows (/pair/CODE, which the server sends to /?tv=CODE). It is kept until the TV is paired, also
// through logging in, and the profile dialog opens with it filled in (see setUpTvs).
const PENDING_TV_KEY = "pendingTvCode";
if (params.get("tv")) {
    sessionStorage.setItem(PENDING_TV_KEY, params.get("tv"));
    const url = new URL(location.href);
    url.searchParams.delete("tv");
    history.replaceState(null, "", url.pathname + url.search);
}

function loadToken() {
    if (tvDisplay) return localStorage.getItem(TV_TOKEN_KEY) ?? "";
    let value = sessionStorage.getItem(TOKEN_KEY);
    if (value === null) {
        value = localStorage.getItem(TOKEN_KEY) ?? "";
        sessionStorage.setItem(TOKEN_KEY, value);
    }
    return value;
}

let token = loadToken();

function saveToken(value) {
    if (tvDisplay) {
        token = value;
        return;
    }
    if (!value && localStorage.getItem(TOKEN_KEY) === token) {
        localStorage.removeItem(TOKEN_KEY);
    } else if (value) {
        localStorage.setItem(TOKEN_KEY, value);
    }
    token = value;
    sessionStorage.setItem(TOKEN_KEY, value);
}

function authFetch(url, options = {}) {
    const headers = { ...options.headers };
    if (token) {
        headers.Authorization = `Bearer ${token}`;
    }
    return fetch(url, { ...options, headers });
}

function postJson(url, body) {
    return authFetch(url, { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify(body) });
}

// The "please wait" overlay (see showBusy). Declared before accountReady, which may show it as soon as the page loads.
let busyElement = null;
let busyTimer = null;

// The current user, set once accountReady resolves:
// { signedIn, kind, name, icon, uploadedIcon, likedGames, gameOrder, settings, providers, icons, feedback, userLevel,
// isAdmin, openReports, premiumGames }. openReports is how many reports wait for an admin. premiumGames lists the games only Premium and Admin users can find and start. kind
// is "Guest", "Registered" or a provider such as "Google"; likedGames is the games a saved user likes (empty for
// guests); gameOrder is every game in the order of the list of games; settings is a saved user's { chat, sound, cards, cardColors, gameCards, fastPlay }
// (see userSettings), or null. Everyone is logged in, as a guest at least; signedIn is false only if the server could
// not be reached.
let account = null;
let isNewExternalUser = false;

// The user's settings from their profile: chat (the chat in game sessions), sound (every sound on the site: the
// chat's chime, game sounds and reading aloud), cards (the cards they prefer: "Default" for each game's own, "New",
// "Classic" or "Tiles"), cardColors ("Four" or "BlackRed", see cardElement) and gameCards (the cards they chose in single
// games, by game type, see gameCards). A saved user's are saved with their account; a guest's in this browser. Chat and
// sound are on, and the cards each game's default ones with four colors, until the user changes them. A TV uses the cards
// of the user it shows (see tvDisplay), in the style the server chose for the game.
// Pages listen for the SETTINGS_EVENT event, sent when they are known (once the user is) and whenever they change.
const SETTINGS_KEY = "settings";
const SETTINGS_EVENT = "settingschange";

// Sent when the user unblocks a player in their profile, so that a game page shows the player again.
const BLOCKS_EVENT = "blockschange";

function userSettings() {
    if (tvDisplay) {
        return { chat: false, sound: true, cards: ["Classic", "Tiles"].includes(params.get("cards")) ? params.get("cards") : "New",
            cardColors: params.get("colors") === "BlackRed" ? "BlackRed" : "Four" };
    }
    if (account?.settings) {
        return account.settings;
    }
    let saved = null;
    try {
        saved = JSON.parse(localStorage.getItem(SETTINGS_KEY) ?? "null");
    } catch {
        // Unreadable settings count as the defaults.
    }
    // GamesLane cards saved without gameCards were the default then, not a choice.
    const cards = ["Classic", "Tiles"].includes(saved?.cards) || (saved?.cards === "New" && saved.gameCards) ? saved.cards : "Default";
    return { chat: saved?.chat !== false, sound: saved?.sound !== false, cards,
        cardColors: saved?.cardColors === "BlackRed" ? "BlackRed" : "Four", gameCards: saved?.gameCards ?? {},
        fastPlay: saved?.fastPlay === true };
}

// The style a game's cards are drawn in ("New", "Classic" or "Tiles"): the user's choice in that game, otherwise the cards
// they prefer in their profile, otherwise (also when the game does not have them) the game's default ones.
function gameCards(type = PAGE_GAME, settings = userSettings()) {
    const game = GAME_CARDS[type];
    return [settings.gameCards?.[type], settings.cards].find((style) => game?.styles.includes(style)) ?? game?.standard ?? "New";
}

// Whether this page's game shows tiles. The page then has the class card-tiles, with which cards no longer overlap.
const showsTiles = () => gameCards() === "Tiles";
addEventListener(SETTINGS_EVENT, () => document.documentElement.classList.toggle("card-tiles", showsTiles()));

// Saves changes to the settings (for a saved user, with their account): only the settings that change, so that those changed
// in other tabs are kept. gameCards holds only the games whose cards change, "" for the preferred ones. Returns false if
// they could not be saved.
async function saveSettings(changes) {
    if (account?.settings) {
        const response = await authFetch("/api/settings", {
            method: "PUT",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify(changes),
        }).catch(() => null);
        if (!response?.ok) {
            return false;
        }
    }
    const previous = userSettings();
    const chosen = Object.entries({ ...previous.gameCards, ...changes.gameCards }).filter(([, style]) => style);
    const settings = { ...previous, ...changes, gameCards: Object.fromEntries(chosen) };
    if (account?.settings) {
        account.settings = settings;
    } else {
        localStorage.setItem(SETTINGS_KEY, JSON.stringify(settings));
    }
    dispatchEvent(new Event(SETTINGS_EVENT));
    return true;
}

// The current user from the server, or null if it could not be reached.
async function fetchAccount() {
    try {
        return await (await authFetch("/auth/me")).json();
    } catch {
        return null;
    }
}

// Someone without a valid login token becomes a new guest, with a random name and icon. Returns false if the server
// could not be reached.
async function becomeGuest() {
    const response = await fetch("/auth/guest", { method: "POST" }).catch(() => null);
    if (!response?.ok) {
        return false;
    }
    saveToken((await response.json()).accessToken);
    return true;
}

// After logging in or out, gives the previous user's seats to the new user.
async function transferSeats() {
    const previous = sessionStorage.getItem(PREVIOUS_TOKEN_KEY);
    sessionStorage.removeItem(PREVIOUS_TOKEN_KEY);
    if (previous && previous !== token) {
        await postJson("/auth/transfer", { previousToken: previous }).catch(() => null);
    }
}

// Nobody plays, becomes a guest, logs in or creates an account in this browser before agreeing to the terms of use. A TV,
// which only watches, is not asked. The links open in this window, whose page asks again when the user comes back to it.
function agreeToTerms() {
    if (tvDisplay || localStorage.getItem(TERMS_KEY) === TERMS_VERSION) return Promise.resolve();
    return new Promise((resolve) => {
        const dialog = createDialog(`
            <h2 tabindex="-1" autofocus>${t("Terms of use")}</h2>
            <p>${t("To use GamesLane, you must agree to the terms of use")}</p>
            <ul class="terms-points">
                <li>${t("There is no tolerance for objectionable content or abusive users")}</li>
                <li>${t("Offensive messages, names and pictures are removed, and the users who post them are banned")}</li>
                <li>${t("You can report or block any player. Every report is acted on within 24 hours")}</li>
            </ul>
            <p class="terms-links"><a href="/terms.html">${t("Read the terms of use")}</a><a href="/privacy.html">${t("Privacy policy")}</a></p>
            <div class="actions center"><button type="button" data-agree>${t("I agree")}</button></div>`);
        dialog.classList.add("terms-dialog");
        dialog.addEventListener("cancel", (event) => event.preventDefault());
        // Browsers close a dialog on a second Esc whatever the page says.
        dialog.addEventListener("close", () => dialog.isConnected && dialog.showModal());
        dialog.querySelector("[data-agree]").addEventListener("click", () => {
            localStorage.setItem(TERMS_KEY, TERMS_VERSION);
            dialog.remove();
            resolve();
        });
        dialog.showModal();
    });
}

// A banned user sees only this.
function showBanned() {
    hideBusy();
    const dialog = createDialog(`
        <h2>${t("Your access has ended")}</h2>
        <p>${t("You can no longer use GamesLane, because you broke its terms of use")}</p>
        <p class="terms-links"><a href="/terms.html">${t("Read the terms of use")}</a><a href="mailto:${CONTACT_EMAIL}">${CONTACT_EMAIL}</a></p>`);
    dialog.classList.add("terms-dialog");
    dialog.addEventListener("cancel", (event) => event.preventDefault());
    dialog.addEventListener("close", () => dialog.showModal());
    dialog.showModal();
}

const accountReady = (async () => {
    await agreeToTerms();
    await completeExternalSignIn();
    account = await fetchAccount();
    if (account?.banned) {
        showBanned();
        // The page stays as it is: whatever waits for the user never goes on.
        await new Promise(() => {});
    }
    if (account && !account.signedIn && !tvDisplay) {
        saveToken("");
        if (await becomeGuest()) {
            account = await fetchAccount();
        }
    }
    account ??= { signedIn: false, providers: [], icons: [], premiumGames: [] };
    // Every visit renews the login token, so a saved user's keeps working as long as they come back within 30 days.
    if (account.signedIn && account.accessToken) {
        saveToken(account.accessToken);
        await transferSeats();
        registerForNotifications(false);
    }
    const tappedSignUpCard = sessionStorage.getItem(SIGN_UP_CARD_TAPPED_KEY);
    const createdAccount = isNewExternalUser || sessionStorage.getItem(ACCOUNT_CREATED_KEY);
    sessionStorage.removeItem(SIGN_UP_CARD_TAPPED_KEY);
    sessionStorage.removeItem(ACCOUNT_CREATED_KEY);
    if (tappedSignUpCard && createdAccount && account.signedIn && account.kind !== "Guest") {
        reportSignUpCard("SignedUp");
    }
    renderAccount();
    dispatchEvent(new Event(SETTINGS_EVENT));
    setUpFeedbackLink();
    if (account.signedIn) {
        const reopenProfile = sessionStorage.getItem(PROFILE_AFTER_RELOAD_KEY);
        sessionStorage.removeItem(PROFILE_AFTER_RELOAD_KEY);
        const creating = sessionStorage.getItem(CREATE_AFTER_LOGIN_KEY) && account.kind !== "Guest";
        if (!creating && (reopenProfile || isNewExternalUser || sessionStorage.getItem(PENDING_TV_KEY))) {
            openProfileDialog();
        }
    }
    return account;
})();

// Static page navigation does not send the stored bearer token, so privileged pages stay hidden until /auth/me confirms
// that the current user is an Admin.
if (document.documentElement.classList.contains("admin-only-page")) {
    accountReady.then(() => {
        if (account.userLevel !== "Admin") {
            location.replace("/");
            return;
        }
        document.documentElement.classList.add("admin-authorized");
    });
}

// A keep-alive message every 5 seconds, and 10 seconds of silence from the server count as a lost connection (matching
// the server's settings in Program.cs).
const connection = new signalR.HubConnectionBuilder()
    .withUrl("/hubs/game", { accessTokenFactory: () => token })
    .withAutomaticReconnect()
    .withKeepAliveInterval(5000)
    .withServerTimeout(10000)
    .build();

// Pages listen for this event to catch up once the connection is back (e.g. a game page enters its session again).
const RECONNECTED_EVENT = "connectionrestored";
let pageClosing = false;
let connectionMessage = "";
let firstConnectDone = false;
let restarting = false;

// The connection's own messages are cleared once it works again; other errors stay.
function showConnectionError(message) {
    connectionMessage = message;
    showError(message);
}

function connectionRestored() {
    if (connectionMessage && $("error").textContent === connectionMessage) showError("");
    connectionMessage = "";
    dispatchEvent(new Event(RECONNECTED_EVENT));
}

// Once the automatic reconnection gives up (e.g. a phone asleep for a while), the page connects again as soon as it is
// in view, so it never needs a reload.
async function restartConnection() {
    if (!firstConnectDone || restarting || pageClosing || document.hidden
        || connection.state !== signalR.HubConnectionState.Disconnected) return;
    restarting = true;
    showConnectionError(t("Connection lost. Reconnecting…"));
    const ok = await connect();
    restarting = false;
    if (ok) connectionRestored();
}

// Tells the server when the page goes out of view (e.g. the app in the background) or comes back, so the app's
// user is notified as soon as their turn comes while it is out of view. A new connection counts as in view.
function reportPageHidden() {
    if (connection.state === signalR.HubConnectionState.Connected) {
        connection.invoke("SetPageHidden", document.hidden).catch(() => {});
    }
}

connection.onreconnecting(() => showConnectionError(t("Connection lost. Reconnecting…")));
connection.onreconnected(connectionRestored);
connection.onreconnected(() => document.hidden && reportPageHidden());
connection.onclose(restartConnection);
document.addEventListener("visibilitychange", restartConnection);
document.addEventListener("visibilitychange", reportPageHidden);

// When the page closes (or the browser leaves it), the connection is closed on purpose, so the server knows at once
// instead of waiting for the keep-alive messages to stop. A page the browser brings back from its cache reloads, to
// connect again.
window.addEventListener("pagehide", () => {
    pageClosing = true;
    connection.stop();
});
window.addEventListener("pageshow", (event) => {
    if (event.persisted) location.reload();
});

// Connects to the server. A failed attempt is retried a few times over about 10 seconds, since the server may be
// waking up or a new version going live; only then is the error shown.
async function connect() {
    for (const delay of [0, 1000, 2000, 3000, 4000]) {
        await new Promise((resolve) => setTimeout(resolve, delay));
        try {
            await connection.start();
            if (document.hidden) reportPageHidden();
            return true;
        } catch (err) {
            console.warn("Could not connect to the server; retrying.", err);
        }
    }
    showConnectionError(t("Could not connect to the server. Reload the page to try again"));
    return false;
}

const ready = accountReady.then(connect).then((ok) => {
    firstConnectDone = true;
    return ok;
});

// Watch on TV (see setUpTvs): the paired TVs that show the games this tab opens, for as long as the tab is open. Every
// page links them again once connected, with the game it has open (a game page's session) or none, so the TVs follow
// the user from page to page. A TV is forgotten when the server refuses it or ends its link.
const WATCH_TV_KEY = "watchOnTv";

function watchedTvs() {
    try {
        const ids = JSON.parse(sessionStorage.getItem(WATCH_TV_KEY));
        return Array.isArray(ids) ? ids : [];
    } catch {
        return [];
    }
}

function setWatchedTvs(ids) {
    if (ids.length) sessionStorage.setItem(WATCH_TV_KEY, JSON.stringify([...new Set(ids)]));
    else sessionStorage.removeItem(WATCH_TV_KEY);
}
const pageSessionId = Object.values(GAME_PAGES).includes(location.pathname) ? params.get("session")?.toUpperCase() || null : null;

async function linkTv() {
    if (connection.state !== signalR.HubConnectionState.Connected) return;
    for (const tvId of watchedTvs()) {
        try {
            await connection.invoke("WatchOnTv", tvId, pageSessionId, language.code);
        } catch {
            setWatchedTvs(watchedTvs().filter((id) => id !== tvId));
        }
    }
}

ready.then((ok) => ok && linkTv());
addEventListener(RECONNECTED_EVENT, linkTv);
// An admin banned the user or removed their name or picture.
connection.on("AccountChanged", () => location.reload());
connection.on("WatchOnTvEnded", (tvId) => setWatchedTvs(watchedTvs().filter((id) => id !== tvId)));

// Anonymous visit counts (see the privacy policy, and VisitReport on the server), from the main screen and the games'
// pages. Once a day (UTC) per browser: the visit, where it came from (a campaign's utm_source, another site, "invite"
// for a game's page opened from outside the site, or "direct"), the browser's language and the days since its previous
// visit. Once a day per game: opening its page. The browser keeps only the day and the games reported that day.
const VISITS_KEY = "visits";

function visitSource(gameType) {
    const campaign = params.get("utm_source");
    if (campaign) return campaign;
    let host = "";
    try {
        host = new URL(document.referrer).hostname;
    } catch {
        // No referrer.
    }
    if (host && host !== location.hostname) return host;
    return gameType && !host ? "invite" : "direct";
}

async function reportVisit() {
    const gameType = PAGE_GAME;
    if (tvDisplay || (!gameType && location.pathname !== "/" && location.pathname !== "/index.html")) return;
    const today = new Date().toISOString().slice(0, 10);
    let seen = null;
    try {
        seen = JSON.parse(localStorage.getItem(VISITS_KEY) ?? "null");
    } catch {
        // Unreadable, as if never visited.
    }
    const firstToday = seen?.day !== today;
    const games = !firstToday && Array.isArray(seen.games) ? seen.games : [];
    const openGame = gameType && !games.includes(gameType) ? gameType : null;
    if (!firstToday && !openGame) return;

    const report = {
        game: openGame,
        firstToday,
        source: firstToday ? visitSource(gameType) : null,
        language: firstToday ? navigator.language ?? null : null,
        daysSinceLastVisit: firstToday && typeof seen?.day === "string" ? Math.round((Date.parse(today) - Date.parse(seen.day)) / 86400000) : null,
    };
    await accountReady;
    const response = await postJson("/api/visits", report).catch(() => null);
    if (response?.ok) {
        localStorage.setItem(VISITS_KEY, JSON.stringify({ day: today, games: openGame ? [...games, openGame] : games }));
    }
}

reportVisit();

// Counts a step of the sign-up card on the results screen (see updateResults), anonymously: shown, a tap on "Create a
// free account", or an account created after a tap. The tap is kept in sessionStorage until the next page load, and so
// is creating an account with a username (external sign-ins tell isNewExternalUser instead).
function reportSignUpCard(step) {
    postJson("/api/signup-card", { step }).catch(() => null);
}

function showError(message) {
    $("error").textContent = message;
}

// A full-screen "please wait" overlay with a spinner, for waits on the server (which may need a few seconds to wake up)
// or on Google. It appears only if the wait lasts longer than `delay` milliseconds, so quick actions do not flash.
function showBusy(message, delay = 300) {
    clearTimeout(busyTimer);
    busyTimer = setTimeout(() => {
        if (!busyElement) {
            busyElement = document.createElement("div");
            busyElement.className = "busy";
            busyElement.setAttribute("role", "status");
            busyElement.setAttribute("aria-live", "polite");
            busyElement.innerHTML = `<div class="busy-box"><span class="spinner" aria-hidden="true"></span><p></p></div>`;
            document.body.appendChild(busyElement);
        }
        busyElement.querySelector("p").textContent = message;
        busyElement.hidden = false;
    }, delay);
}

function hideBusy() {
    clearTimeout(busyTimer);
    if (busyElement) {
        busyElement.hidden = true;
    }
}

// Coming back with the browser's Back button can restore a page that was still showing the overlay.
window.addEventListener("pageshow", (event) => {
    if (event.persisted) {
        hideBusy();
    }
});

// Shows a spinner and `text` on a button while `action` runs (for buttons inside dialogs, which sit above the overlay).
// Returns the action's result. The button is restored unless the action returns true (meaning the page is reloading).
async function withBusyButton(button, text, action) {
    const label = button.textContent;
    button.disabled = true;
    button.classList.add("is-busy");
    button.textContent = text;
    let reloading = false;
    try {
        reloading = await action();
        return reloading;
    } finally {
        if (!reloading) {
            button.disabled = false;
            button.classList.remove("is-busy");
            button.textContent = label;
        }
    }
}

// A message from the server in the chosen language. A game can word its messages its own way, as Rummy does with tiles.
let serverMessageText = (text) => translateServerText(text);

// HubException messages arrive as "An unexpected error occurred invoking '...' on the server. HubException: <message>"
function errorText(err) {
    const match = /HubException: (.*)$/.exec(err?.message ?? "");
    return match ? serverMessageText(match[1]) : t("Something went wrong");
}

// How long a game page waits for the server to give up the user's seats before going back to the main screen anyway.
const LEAVE_WAIT_MS = 1500;

async function call(method, ...args) {
    await ready;
    showError("");
    try {
        return await connection.invoke(method, ...args);
    } catch (err) {
        showError(errorText(err));
        throw err;
    }
}

// After signing in with an external provider (e.g. Google), the page returns with ?signin=external
// and exchanges the short-lived sign-in cookie for this tab's login token. In the apps, the page reloads with
// ?signin=app instead, and exchanges the code the app's sign-in window returned with, and the verifier of the
// challenge the sign-in started with (see signInInApp); or with ?signin=apple, and exchanges the identity token of
// Sign in with Apple, with its nonce, the user's name and Apple's authorization code (see signInWithAppleInApp).
async function completeExternalSignIn() {
    const signIn = params.get("signin");
    if (signIn !== "external" && signIn !== "app" && signIn !== "apple") {
        return;
    }
    const url = new URL(location.href);
    url.searchParams.delete("signin");
    history.replaceState(null, "", url.pathname + url.search);
    const code = sessionStorage.getItem(APP_SIGNIN_CODE_KEY);
    const verifier = sessionStorage.getItem(APP_SIGNIN_VERIFIER_KEY);
    const name = sessionStorage.getItem(APP_SIGNIN_NAME_KEY);
    const authorizationCode = sessionStorage.getItem(APP_SIGNIN_AUTHORIZATION_KEY);
    [APP_SIGNIN_CODE_KEY, APP_SIGNIN_VERIFIER_KEY, APP_SIGNIN_NAME_KEY, APP_SIGNIN_AUTHORIZATION_KEY]
        .forEach((key) => sessionStorage.removeItem(key));

    showBusy(t("Signing you in…"), 0);
    const response = await (signIn === "app" ? postJson("/auth/app-signin", { code, verifier })
        : signIn === "apple" ? postJson("/auth/apple-app", { identityToken: code, nonce: verifier, name, authorizationCode })
        : fetch("/auth/external", { method: "POST" })).catch(() => null);
    hideBusy();
    if (response?.ok) {
        const result = await response.json();
        saveToken(result.accessToken);
        isNewExternalUser = result.isNew;
        sessionStorage.setItem(PROFILE_AFTER_RELOAD_KEY, "1");
    } else {
        const refused = response?.status === 403 ? (await response.json().catch(() => null))?.error : null;
        showError(refused ? translateServerText(refused) : t("Sign-in did not complete. Please try again"));
    }
}

function externalSignInUrl(provider) {
    const url = new URL(location.href);
    url.searchParams.set("signin", "external");
    return `/auth/signin/${provider.toLowerCase()}?returnUrl=${encodeURIComponent(url.pathname + url.search)}`;
}

function base64Url(bytes) {
    return btoa(String.fromCharCode(...bytes)).replace(/\+/g, "-").replace(/\//g, "_").replace(/=+$/, "");
}

// A random secret and its SHA-256 hash, both base64url (a PKCE verifier and challenge, or a nonce and its hash).
async function secretAndHash() {
    const secret = base64Url(crypto.getRandomValues(new Uint8Array(32)));
    const hash = base64Url(new Uint8Array(await crypto.subtle.digest("SHA-256", new TextEncoder().encode(secret))));
    return { secret, hash };
}

// After signing in in the app, reloads the page with ?signin=<kind> to finish (see completeExternalSignIn).
function finishSignInInApp(kind, code, verifier, name = "", authorizationCode = "") {
    sessionStorage.setItem(APP_SIGNIN_CODE_KEY, code);
    sessionStorage.setItem(APP_SIGNIN_VERIFIER_KEY, verifier);
    sessionStorage.setItem(APP_SIGNIN_NAME_KEY, name);
    sessionStorage.setItem(APP_SIGNIN_AUTHORIZATION_KEY, authorizationCode);
    const url = new URL(location.href);
    url.searchParams.set("signin", kind);
    location.replace(url.pathname + url.search);
}

// In the apps, signs in with a provider in the phone's sign-in window (Apple's on iPhones, a Chrome Auth Tab on
// Android), which ends at /auth/app-return on this site (an address only the app can receive, see
// apple-app-site-association and assetlinks.json) with a code (or an error); the page then reloads with ?signin=app to exchange
// it. The sign-in starts with the challenge (SHA-256 hash) of a random verifier that only this page knows. Returns
// false if the sign-in did not complete; the user closing the window is not an error.
async function signInInApp(provider) {
    let result;
    let verifier;
    try {
        const { secret, hash } = await secretAndHash();
        verifier = secret;
        const url = `${location.origin}/auth/signin/${provider.toLowerCase()}?app=true&challenge=${hash}`;
        result = new URL((await appPlugin.signIn({ url, callback: `${location.origin}/auth/app-return` })).url);
    } catch (err) {
        if (err?.code !== "CANCELLED") showError(t("Sign-in did not complete. Please try again"));
        return false;
    }
    const code = result.searchParams.get("code");
    if (!code) {
        showError(t("Sign-in did not complete. Please try again"));
        return false;
    }
    finishSignInInApp("app", code, verifier);
    return true;
}

// In the iPhone app, Sign in with Apple in Apple's own sheet. Apple puts the hash of a random nonce in its identity
// token; the server checks it against the nonce. Returns false as signInInApp does.
async function signInWithAppleInApp() {
    try {
        const { secret, hash } = await secretAndHash();
        const result = await appPlugin.signInWithApple({ nonce: hash });
        finishSignInInApp("apple", result.identityToken, secret, result.name ?? "", result.authorizationCode ?? "");
        return true;
    } catch (err) {
        if (err?.code !== "CANCELLED") showError(t("Sign-in did not complete. Please try again"));
        return false;
    }
}

function smallButton(text, onClick) {
    const button = document.createElement("button");
    button.type = "button";
    button.className = "secondary small";
    button.textContent = text;
    button.addEventListener("click", onClick);
    return button;
}

// An icon: a built-in emoji, or an uploaded picture (its address starts with "/").
function iconElement(icon, className = "icon") {
    if (icon?.startsWith("/")) {
        const img = document.createElement("img");
        img.className = className;
        img.src = icon;
        img.alt = "";
        return img;
    }
    const span = document.createElement("span");
    span.className = className;
    span.textContent = icon ?? "";
    return span;
}

// Shows the user's icon and name, which open their profile. Nothing is shown if the server could not be reached.
function renderAccount() {
    const bar = $("account");
    if (!account.signedIn) {
        bar.replaceChildren();
        return;
    }
    const name = document.createElement("span");
    name.textContent = account.name;
    const profile = smallButton("", openProfileDialog);
    profile.classList.add("account-name");
    profile.title = t("Your profile");
    profile.replaceChildren(iconElement(account.icon), name);
    bar.replaceChildren(profile);
    fitHomeLink();
}

// The way back to the main screen in the top bar shows only its house when its text would leave the user's name less
// than 60 pixels (or cut a shorter name).
function fitHomeLink() {
    const link = document.querySelector(".home-link");
    const name = document.querySelector(".account-name span:last-child");
    if (!link || !name) return;
    link.classList.remove("icon-only");
    link.classList.toggle("icon-only", name.clientWidth < Math.min(name.scrollWidth, 60));
}
addEventListener("resize", fitHomeLink);

// A row of icon buttons to choose from. Returns { get value() } with the chosen icon; `onChange` is called with it
// whenever another one is chosen.
function iconPicker(container, icons, selected, onChange = () => {}) {
    let value = icons.includes(selected) ? selected : icons[0];
    const buttons = icons.map((icon) => {
        const button = document.createElement("button");
        button.type = "button";
        button.className = "icon-choice";
        button.setAttribute("aria-pressed", String(icon === value));
        button.appendChild(iconElement(icon));
        button.addEventListener("click", () => {
            value = icon;
            buttons.forEach((b) => b.setAttribute("aria-pressed", String(b === button)));
            onChange(icon);
        });
        return button;
    });
    container.replaceChildren(...buttons);
    return { get value() { return value; } };
}

function reloadWithProfile() {
    sessionStorage.setItem(PROFILE_AFTER_RELOAD_KEY, "1");
    location.reload();
}

// Sends an account request; on success saves the new login token and reloads, otherwise shows the error in the dialog.
// If the request logs in another user (`changesUser`), the reloaded page gives them the previous user's seats.
// Returns true if the page is reloading.
async function submitAccount(url, body, errorElement, { changesUser = false, reopenProfile = false } = {}) {
    errorElement.textContent = "";
    const response = await postJson(url, body).catch(() => null);
    if (response?.ok) {
        if (changesUser) {
            sessionStorage.setItem(PREVIOUS_TOKEN_KEY, token);
        }
        saveToken((await response.json()).accessToken);
        if (reopenProfile) reloadWithProfile();
        else location.reload();
        return true;
    }
    if (response?.status === 401) {
        saveToken("");
        location.reload();
        return true;
    }
    const result = await response?.json().catch(() => null);
    errorElement.textContent = response?.status === 429
        ? t("Too many attempts. Wait a minute and try again")
        : translateServerText(result?.error) ?? t(response ? "Something went wrong" : "Could not reach the server. Check your connection and try again");
    return false;
}

// Submits a dialog form's account request, showing `busyText` on its submit button meanwhile.
function submitAccountForm(form, busyText, url, body, changesUser = false) {
    const button = form.querySelector('[type="submit"]');
    return withBusyButton(button, busyText,
        () => submitAccount(url, body, form.querySelector(".error"), { changesUser, reopenProfile: true }));
}

function createDialog(html) {
    const dialog = document.createElement("dialog");
    dialog.className = "dialog";
    dialog.innerHTML = html;
    document.body.appendChild(dialog);
    dialog.querySelectorAll("[data-close]").forEach((b) => b.addEventListener("click", () => dialog.close()));
    return dialog;
}

const cardStyleName = (style) => (style === "New" ? "GamesLane" : style === "Classic" ? t("Byron Knoll Classic") : t("Tiles"));

// Fills an element with a question answered as a game option is (see openOptionsDialog): a list named `name` that shows only
// the chosen one of `choices` { value, text, note }, with its note, if any, under it.
function fillChoice(item, question, name, choices, chosen) {
    const select = Object.assign(el("select"), { name });
    select.append(...choices.map(({ value, text }) => Object.assign(el("option", null, text), { value })));
    select.value = chosen;
    const hint = el("small", "option-hint");
    const showNote = () => { hint.textContent = choices.find((choice) => choice.value === select.value)?.note ?? ""; };
    item.showChoice = showNote;
    showNote();
    select.addEventListener("change", showNote);
    item.replaceChildren(el("label", "option-question", el("span", "option-label", question), select), hint);
}

// Fills an element with a `question` about cards (see fillChoice; each choice also has its `style`), with 10, J, Q, K and
// A in the chosen style and `colors()` under it. `rank` gives what a tile shows for a card, by default its letter. After the
// choice or the colors change in code, showChoice() draws them again.
const PREVIEW_CARDS = ["10♠", "J♥", "Q♣", "K♦", "A♠"];
function fillCardChoice(item, question, choices, chosen, colors, rank = letterRank) {
    fillChoice(item, question, "cards", choices, chosen);
    const select = item.querySelector("select");
    const preview = el("span", "card-style-preview");
    preview.setAttribute("aria-hidden", "true");
    const showNote = item.showChoice;
    item.showChoice = () => {
        showNote();
        const { style } = choices.find((choice) => choice.value === select.value);
        preview.replaceChildren(...PREVIEW_CARDS.map((card) => cardElement(card, style, colors(), rank(card))));
    };
    item.showChoice();
    select.addEventListener("change", item.showChoice);
    item.append(preview);
}

// Whether the user chooses their own cards in this page's game: in the options dialog in the lobby, and from the game menu
// during a game. A TV and games without a choice have none.
const choosesCards = () => !tvDisplay && Boolean(GAME_CARDS[PAGE_GAME]);

// The name of the user's cards in a game, and where they come from unless they chose them for that game: their profile, or,
// without a preference there that the game has, the game's default.
function gameCardsText(type = PAGE_GAME, settings = userSettings()) {
    const { styles } = GAME_CARDS[type];
    const cards = cardStyleName(gameCards(type, settings));
    if (styles.includes(settings.gameCards?.[type])) return cards;
    return t(styles.includes(settings.cards) ? "{cards} (profile preference)" : "{cards} (game default)", { cards });
}

// Fills an element with the user's own choice of cards in this page's game, which nobody else sees: their profile's (""), or
// one of the game's styles (see fillCardChoice).
function fillGameCards(item, question) {
    const { standard, styles } = GAME_CARDS[PAGE_GAME];
    const settings = userSettings();
    const profile = { ...settings, gameCards: {} };
    const missing = settings.cards !== "Default" && !styles.includes(settings.cards);
    fillCardChoice(item, question, [
        { value: "", text: t("Use my profile preference"), style: gameCards(PAGE_GAME, profile),
            note: missing ? t("This game does not have tiles") : gameCardsText(PAGE_GAME, profile) },
        ...styles.map((style) => ({ value: style, text: cardStyleName(style), style, note: style === standard ? t("This game's default") : "" })),
    ], settings.gameCards?.[PAGE_GAME] ?? "", () => (PAGE_GAME === "Canasta" ? "BlackRed" : settings.cardColors), tileRank);
}

// Whether the user can turn on fast play in this page's game: a tap on a piece then moves it at once.
const choosesFastPlay = () => !tvDisplay && PAGE_GAME === "Backgammon";

// The user's own cards during a game. The choice is saved as soon as it changes, and put back if it could not be.
function openGameCardsDialog() {
    const dialog = createDialog(`
        <form method="dialog">
            <h2 tabindex="-1" autofocus>${t("Your cards")}</h2>
            <p class="hint">${t("Only you see this choice")}</p>
            <div class="option"></div>
            <p class="error" role="alert"></p>
            <div class="actions"><button type="submit">${t("Close")}</button></div>
        </form>`);
    const error = dialog.querySelector(".error");
    const item = dialog.querySelector(".option");
    fillGameCards(item, t("Preferred cards"));
    const select = item.querySelector("select");
    select.addEventListener("change", async () => {
        error.textContent = "";
        select.disabled = true;
        if (!(await saveSettings({ gameCards: { [PAGE_GAME]: select.value } }))) {
            select.value = userSettings().gameCards?.[PAGE_GAME] ?? "";
            item.showChoice();
            error.textContent = t("Something went wrong");
        }
        select.disabled = false;
        select.focus();
    });
    dialog.addEventListener("close", () => dialog.remove());
    dialog.showModal();
}

// How the user logged in, shown under their name in the profile.
function accountKindText(kind) {
    if (kind === "Guest") return t("Guest");
    if (kind === "Registered") return t("GamesLane account");
    return t("{provider} account", { provider: kind });
}

function setUpProfileDismissal(dialog) {
    let pressedOutside = false;
    const outside = (event) => {
        const bounds = dialog.getBoundingClientRect();
        return event.target === dialog && (event.clientX < bounds.left || event.clientX > bounds.right ||
            event.clientY < bounds.top || event.clientY > bounds.bottom);
    };
    dialog.addEventListener("pointerdown", (event) => { pressedOutside = outside(event); });
    dialog.addEventListener("pointercancel", () => { pressedOutside = false; });
    dialog.addEventListener("click", (event) => {
        if (pressedOutside && outside(event)) dialog.close();
        pressedOutside = false;
    });
}

// The profile: the user's icon and display name, and the folded Preferences: the chat and sound switches, and the card
// style (see userSettings). Every change is saved at once: choosing an icon, the name with ✓ (Enter; ✕ or Esc keeps the old one), and each
// preference (put back if it could not be saved). Saved users can also upload a picture as their icon, log out (to
// become a new guest, with a random name and icon) from the account card, pair TVs and watch their games on them in
// the folded TVs section (see setUpTvs), and delete their account; admins also get links to the admin and cards
// pages. Guests see a button on top that switches the dialog to logging in, creating an account (with their name and
// icon), and signing in with an external provider, with a button back to the profile; it is already shown when they
// came to pair a TV, and shown at creating an account when they
// came from the sign-up card (`signUp`). A guest who tapped Start a new game (`createPick`, the list of games to show) sees
// why, with creating an account open; once they have logged in, the main screen shows that list instead of the profile.
// The new user keeps the seats the previous one held.
function openProfileDialog({ signUp = false, createPick = null } = {}) {
    const isGuest = account.kind === "Guest";
    const pairingTv = Boolean(sessionStorage.getItem(PENDING_TV_KEY));
    const icons = account.uploadedIcon ? [account.uploadedIcon, ...account.icons] : account.icons;
    const dialog = createDialog(`
        <div class="profile-header">
            <h2 class="profile-title">${t("Your profile")}</h2>
            <button type="button" class="profile-close" data-close title="${t("Close")}" aria-label="${t("Close")}">✕</button>
        </div>
        ${isGuest ? `
        <section class="profile-guest">
            <p class="hint" data-guest-note>${t("Playing as a guest. Log in or create an account to keep your profile, game order and game options on any device")}</p>
            ${pairingTv ? `<p class="hint">${t("Log in or create an account to pair the TV")}</p>` : ""}
            ${createPick ? `<p class="hint">${t("Log in or create an account to start a new game")}</p>` : ""}
            <button type="button" class="secondary" data-show-login aria-expanded="false">${t("Log in or create account")}</button>
            <div class="profile-account" hidden>
                <div class="tabs" role="tablist">
                    <button type="button" role="tab" data-tab="login">${t("Log in")}</button>
                    <button type="button" role="tab" data-tab="register">${t("Create account")}</button>
                </div>
                <form data-panel="login">
                    <label>${t("Username")} <input name="username" maxlength="20" autocomplete="username" required></label>
                    <label>${t("Password")} <input name="password" type="password" maxlength="100" autocomplete="current-password" required></label>
                    <p class="error" role="alert"></p>
                    <div class="actions"><button type="submit">${t("Log in")}</button></div>
                </form>
                <form data-panel="register">
                    <label>${t("Username")} <input name="username" maxlength="20" autocomplete="username" required pattern="[A-Za-z0-9_]{3,20}"></label>
                    <p class="hint">${t("3 to 20 letters, digits or underscores. You log in with it; others see your display name")}</p>
                    <label>${t("Password")} <input name="password" type="password" minlength="8" maxlength="100" autocomplete="new-password" required></label>
                    <p class="hint">${t("At least 8 characters. It cannot be reset, so keep it safe")}</p>
                    <p class="error" role="alert"></p>
                    <div class="actions"><button type="submit">${t("Create account")}</button></div>
                </form>
                <div class="login-providers"><p class="hint">${t("Or")}</p></div>
                <p class="hint terms-note">${t("By logging in or creating an account, you agree to the terms of use")} · <a href="/terms.html">${t("Terms of use")}</a></p>
                <div class="actions"><button type="button" class="secondary" data-back>${t("Back to your profile")}</button></div>
            </div>
        </section>` : ""}
        <form data-profile>
            <p class="hint" data-welcome hidden>${t("Welcome! Choose how other players see you")}</p>
            <div class="profile-card">
                <button type="button" class="profile-avatar" data-edit-icon aria-expanded="false" title="${t("Change icon")}" aria-label="${t("Change icon")}">
                    <span class="profile-avatar-icon"></span><span class="profile-edit-badge" aria-hidden="true">✎</span>
                </button>
                <div class="profile-identity">
                    <div class="profile-name-row" data-name-view>
                        <strong class="profile-name" data-name-text></strong>
                        <button type="button" class="profile-edit" data-edit-name title="${t("Change name")}" aria-label="${t("Change name")}">✎</button>
                    </div>
                    <div class="profile-name-edit" data-name-edit hidden>
                        <input name="name" maxlength="30" autocomplete="nickname" required aria-label="${t("Display name")}">
                        <button type="submit" class="small" title="${t("Save")}" aria-label="${t("Save")}">✓</button>
                        <button type="button" class="secondary small" data-cancel-name title="${t("Cancel")}" aria-label="${t("Cancel")}">✕</button>
                    </div>
                    <div class="profile-badge-row">
                        <span class="profile-badge">${accountKindText(account.kind)}</span>
                        ${isGuest ? "" : `<button type="button" class="secondary small" data-logout>${t("Log out")}</button>`}
                    </div>
                </div>
            </div>
            <div class="profile-icons" data-icons hidden>
                <div class="icon-picker"></div>
                <label class="upload" ${isGuest ? "hidden" : ""}><span data-upload-text>${t("Upload a picture")}</span> <input name="picture" type="file" accept="image/*"></label>
            </div>
            <p class="error" role="alert" data-profile-error></p>
            <details class="profile-fold" data-preferences>
                <summary><h3>${t("Preferences")}</h3></summary>
                <div class="profile-section">
                    <label class="switch"><span>${t("Chat in games")}</span><input type="checkbox" role="switch" name="chat"></label>
                    <label class="switch"><span>${t("Sounds (chat, games and reading aloud)")}</span><input type="checkbox" role="switch" name="sound"></label>
                    <div class="option" data-preferred-cards></div>
                    <div class="option" data-card-colors></div>
                    <p class="error" role="alert" data-preferences-error></p>
                </div>
            </details>
        </form>
        <details class="profile-fold" data-blocked>
            <summary><h3>${t("Blocked players")}</h3></summary>
            <div class="profile-section">
                <p class="hint" data-blocked-status></p>
                <ul class="blocked-list" data-blocked-list hidden></ul>
            </div>
        </details>
        ${isGuest ? "" : `
        <details class="profile-fold profile-tvs" data-tvs>
            <summary><h3>${t("TVs")}</h3><span class="tv-summary" data-tv-summary></span></summary>
            <div class="profile-section">
                <p class="hint">${t("Pair a TV with the code it shows, then turn on Watch on TV: the games you open in this tab also show on it")}</p>
                <ul class="tv-list" data-tv-list hidden></ul>
                <p class="hint" data-tv-empty hidden>${t("No TVs paired yet")}</p>
                <button type="button" class="secondary small tv-show-pair" data-show-pair hidden>+ ${t("Pair a TV")}</button>
                <form class="tv-pair" data-tv-pair hidden>
                    <label>${t("TV code")} <input name="code" maxlength="10" autocomplete="off" autocapitalize="characters" spellcheck="false" required></label>
                    <button type="submit" class="secondary">${t("Pair TV")}</button>
                </form>
                <p class="error" role="alert"></p>
            </div>
        </details>
        <div class="profile-footer">
            ${account.isAdmin ? `<span class="profile-admin"><a class="button secondary small" href="/admin.html">Admin page${account.openReports ? ` (${account.openReports} open reports)` : ""}</a><a class="button secondary small" href="/cards.html">All cards</a></span>` : ""}
            <button type="button" class="small danger" data-delete-account>${t("Delete account")}</button>
        </div>`}`);
    dialog.classList.add("profile-dialog");
    const form = dialog.querySelector("[data-profile]");
    const error = form.querySelector("[data-profile-error]");
    const preferencesError = form.querySelector("[data-preferences-error]");
    const settings = userSettings();
    form.elements.name.value = account.name;
    form.elements.chat.checked = settings.chat;
    form.elements.sound.checked = settings.sound;
    fillChoice(form.querySelector("[data-card-colors]"), t("Card colors"), "cardColors", [
        { value: "Four", text: t("4 colors") },
        { value: "BlackRed", text: t("Black / Red") },
    ], settings.cardColors);
    const preferredCards = form.querySelector("[data-preferred-cards]");
    fillCardChoice(preferredCards, t("Preferred cards"), [
        { value: "Default", text: t("Use game default"), note: t("Some games use tiles or their own cards"), style: "New" },
        ...["New", "Classic", "Tiles"].map((style) => ({ value: style, text: cardStyleName(style), style })),
    ], settings.cards, () => form.elements.cardColors.value);
    form.querySelector("[data-welcome]").hidden = !isNewExternalUser;
    form.querySelector("[data-name-text]").textContent = account.name;

    const avatar = form.querySelector(".profile-avatar-icon");
    const showIcon = (icon) => avatar.replaceChildren(iconElement(icon));
    const picker = iconPicker(form.querySelector(".icon-picker"), icons, account.icon, (icon) => {
        showIcon(icon);
        submitAccount("/auth/profile", { name: account.name, icon }, error, { reopenProfile: true });
    });
    showIcon(picker.value);

    const iconPanel = form.querySelector("[data-icons]");
    const editIcon = form.querySelector("[data-edit-icon]");
    editIcon.addEventListener("click", () => {
        iconPanel.hidden = !iconPanel.hidden;
        editIcon.setAttribute("aria-expanded", String(!iconPanel.hidden));
    });

    const nameView = form.querySelector("[data-name-view]");
    const nameEdit = form.querySelector("[data-name-edit]");
    const editName = (editing) => {
        nameView.hidden = editing;
        nameEdit.hidden = !editing;
        form.elements.name.value = account.name;
        error.textContent = "";
        if (editing) {
            form.elements.name.focus();
            form.elements.name.select();
        }
    };
    form.querySelector("[data-edit-name]").addEventListener("click", () => editName(true));
    form.querySelector("[data-cancel-name]").addEventListener("click", () => editName(false));
    // Esc leaves the name as it was, without closing the dialog.
    form.elements.name.addEventListener("keydown", (event) => {
        if (event.key === "Escape") {
            event.preventDefault();
            editName(false);
        }
    });
    form.addEventListener("submit", (event) => {
        event.preventDefault();
        if (form.elements.name.value.trim() === account.name) {
            editName(false);
            return;
        }
        withBusyButton(form.querySelector('[type="submit"]'), t("Saving…"),
            () => submitAccount("/auth/profile", { name: form.elements.name.value, icon: account.icon }, error, { reopenProfile: true }));
    });

    form.elements.picture.addEventListener("change", async () => {
        const file = form.elements.picture.files[0];
        if (file) {
            const text = form.querySelector("[data-upload-text]");
            text.textContent = t("Uploading…");
            form.elements.picture.disabled = true;
            if (!(await uploadIcon(file, error))) {
                text.textContent = t("Upload a picture");
                form.elements.picture.disabled = false;
            }
        }
    });

    // Each preference is saved as soon as it changes, and put back if it could not be.
    const preferences = [form.elements.chat, form.elements.sound, form.elements.cards, form.elements.cardColors];
    const savePreference = async ({ target }) => {
        const property = target.type === "checkbox" ? "checked" : "value";
        preferencesError.textContent = "";
        preferences.forEach((input) => { input.disabled = true; });
        if (!(await saveSettings({ [target.name]: target[property] }))) {
            target[property] = userSettings()[target.name];
            preferencesError.textContent = t("Something went wrong");
        }
        preferredCards.showChoice();
        preferences.forEach((input) => { input.disabled = false; });
        target.focus();
    };
    preferences.forEach((input) => input.addEventListener("change", savePreference));
    setUpBlockedPlayers(dialog);
    if (isGuest) {
        const showLogin = dialog.querySelector("[data-show-login]");
        const guest = dialog.querySelector(".profile-guest");
        const title = dialog.querySelector(".profile-title");
        // Logging in takes the whole dialog: the rest of the profile is hidden until Back to your profile.
        const showLoginView = (on) => {
            guest.classList.toggle("is-login", on);
            dialog.querySelector(".profile-account").hidden = !on;
            showLogin.hidden = on;
            guest.querySelector("[data-guest-note]").hidden = on;
            [...dialog.children].filter((child) => !child.matches(".profile-header, .profile-guest"))
                .forEach((child) => { child.hidden = on; });
            title.textContent = on ? t("Log in or create account") : t("Your profile");
            showLogin.setAttribute("aria-expanded", String(on));
        };
        showLogin.addEventListener("click", () => showLoginView(true));
        dialog.querySelector("[data-back]").addEventListener("click", () => showLoginView(false));
        setUpLogin(dialog, () => ({ name: form.elements.name.value, icon: picker.value }));
        if (createPick) sessionStorage.setItem(CREATE_AFTER_LOGIN_KEY, createPick);
        if (pairingTv || signUp || createPick) showLogin.click();
        if (signUp || createPick) dialog.querySelector('[data-tab="register"]').click();
    } else {
        setUpTvs(dialog);
        dialog.querySelector("[data-logout]").addEventListener("click", () => {
            sessionStorage.setItem(PREVIOUS_TOKEN_KEY, token);
            saveToken("");
            reloadWithProfile();
        });
        // The server gives the user's seats to the new guest it logs in, so the page only reloads.
        const deleteAccount = dialog.querySelector("[data-delete-account]");
        deleteAccount.addEventListener("click", () => {
            if (!confirm(t("Delete your account? Your profile, uploaded picture, saved game options and saved games are deleted for good. You keep playing as a new guest"))) {
                return;
            }
            withBusyButton(deleteAccount, t("Deleting account…"), () => submitAccount("/auth/delete", {}, error));
        });
    }
    dialog.addEventListener("close", () => {
        if (createPick) sessionStorage.removeItem(CREATE_AFTER_LOGIN_KEY);
        dialog.remove();
    });
    setUpProfileDismissal(dialog);
    dialog.showModal();
}

// The profile's TVs, a folded section whose title says which TV shows the user's games, or how many are paired. It
// opens by itself while Watch on TV is on, or when the page was opened from a TV's QR code. Inside: the TVs paired with
// the saved user, each with what it is for them now, Watch on TV (the games they open in this tab show on it; a TV
// shows one user's games at a time) and Unpair; and pairing a TV with the code it shows (behind
// "+ Pair a TV" once a TV is paired), filled in when the page was opened from the TV's QR code.
function setUpTvs(dialog) {
    const section = dialog.querySelector("[data-tvs]");
    const summary = section.querySelector("[data-tv-summary]");
    const list = section.querySelector("[data-tv-list]");
    const empty = section.querySelector("[data-tv-empty]");
    const showPair = section.querySelector("[data-show-pair]");
    const form = section.querySelector("[data-tv-pair]");
    const error = section.querySelector(".error");
    let pairing = Boolean(sessionStorage.getItem(PENDING_TV_KEY));
    section.open = pairing || Boolean(sessionStorage.getItem(WATCH_TV_KEY));
    form.hidden = !pairing;
    const statusTexts = {
        Offline: t("Not open"),
        Available: t("Ready"),
        InUse: t("Showing another player's games"),
        Watching: t("Showing your games"),
    };

    async function show() {
        const response = await authFetch("/api/tv").catch(() => null);
        if (!response?.ok) {
            error.textContent = t("Something went wrong");
            section.open = true;
            return;
        }
        const tvs = await response.json();
        const watching = tvs.filter((tv) => tv.status === "Watching");
        setWatchedTvs(watchedTvs().filter((id) => watching.some((tv) => tv.tvId === id)));
        summary.textContent = watching.length ? t("Watching on {name}", { name: watching.map((tv) => tv.name).join(", ") })
            : tvs.length ? t("{n} paired", { n: tvs.length }) : "";
        list.replaceChildren(...tvs.map(tvItem));
        list.hidden = tvs.length === 0;
        empty.hidden = tvs.length > 0;
        form.hidden = tvs.length > 0 && !pairing;
        showPair.hidden = !form.hidden;
    }

    function tvItem(tv) {
        const toggle = el("input");
        toggle.type = "checkbox";
        toggle.setAttribute("role", "switch");
        toggle.checked = tv.status === "Watching";
        toggle.disabled = tv.status === "Offline" || tv.status === "InUse";
        toggle.addEventListener("change", () => watch(tv, toggle.checked));
        const unpair = el("button", "secondary small", t("Unpair"));
        unpair.type = "button";
        unpair.addEventListener("click", () => remove(tv));
        return el("li", "tv-item",
            el("div", "tv-info", el("strong", null, `📺 ${tv.name}`), el("span", "tv-status", statusTexts[tv.status])),
            el("label", "switch", el("span", null, t("Watch on TV")), toggle),
            unpair);
    }

    async function watch(tv, on) {
        error.textContent = "";
        await ready;
        try {
            if (on) {
                await connection.invoke("WatchOnTv", tv.tvId, pageSessionId, language.code);
                setWatchedTvs([...watchedTvs(), tv.tvId]);
            } else {
                await connection.invoke("StopWatchOnTv", tv.tvId);
                setWatchedTvs(watchedTvs().filter((id) => id !== tv.tvId));
            }
        } catch (err) {
            error.textContent = errorText(err);
        }
        await show();
    }

    async function remove(tv) {
        if (!confirm(t("Unpair {name}?", { name: tv.name }))) return;
        error.textContent = "";
        const response = await authFetch(`/api/tv/${encodeURIComponent(tv.tvId)}`, { method: "DELETE" }).catch(() => null);
        if (!response?.ok) error.textContent = t("Something went wrong");
        await show();
    }

    const pair = form.querySelector('[type="submit"]');
    form.elements.code.value = sessionStorage.getItem(PENDING_TV_KEY) ?? "";
    form.addEventListener("submit", (event) => {
        event.preventDefault();
        error.textContent = "";
        withBusyButton(pair, t("Pairing…"), async () => {
            const response = await postJson("/api/tv/pair", { code: form.elements.code.value }).catch(() => null);
            if (!response?.ok) {
                const body = await response?.json().catch(() => null);
                error.textContent = body?.error ? translateServerText(body.error) : t("Something went wrong");
                return false;
            }
            sessionStorage.removeItem(PENDING_TV_KEY);
            form.elements.code.value = "";
            pairing = false;
            await show();
            return false;
        });
    });
    showPair.addEventListener("click", () => {
        pairing = true;
        form.hidden = false;
        showPair.hidden = true;
        form.elements.code.focus();
    });
    show();
    if (form.elements.code.value) pair.focus();
}

// The profile's Blocked players: loaded when the section is opened, each with Unblock.
function setUpBlockedPlayers(dialog) {
    const section = dialog.querySelector("[data-blocked]");
    const status = section.querySelector("[data-blocked-status]");
    const list = section.querySelector("[data-blocked-list]");
    const showCount = () => {
        list.hidden = list.childElementCount === 0;
        status.textContent = list.hidden ? t("You have not blocked anyone. To block a player, open the ☰ menu in a game, or tap ⋯ on their chat message") : "";
    };
    section.addEventListener("toggle", async () => {
        if (!section.open) return;
        status.textContent = t("Loading…");
        const response = await authFetch("/api/blocks").catch(() => null);
        if (!response?.ok) {
            status.textContent = t("Something went wrong");
            return;
        }
        list.replaceChildren(...(await response.json()).map(({ id, name }) => {
            const item = el("li", null, el("span", "blocked-name", name));
            const unblock = smallButton(t("Unblock"), () => withBusyButton(unblock, t("Saving…"), async () => {
                const removed = await authFetch(`/api/blocks/${id}`, { method: "DELETE" }).catch(() => null);
                if (!removed?.ok) {
                    status.textContent = t("Something went wrong");
                    return;
                }
                item.remove();
                showCount();
                dispatchEvent(new Event(BLOCKS_EVENT));
            }));
            item.append(unblock);
            return item;
        }));
        showCount();
    });
}

// Reporting or blocking a player ({ playerId, name, icon }) of a session, or one of their chat messages (`message`). Both
// are sent to the admins, and a reported message disappears for this user. `done(blocked)` is called once it was sent.
const REPORT_DETAILS_MAX_LENGTH = 500;
const REPORT_REASONS = {
    OffensiveLanguage: "Offensive language",
    Harassment: "Harassment or threats",
    NameOrPicture: "Offensive name or picture",
    Other: "Something else",
};

function openReportDialog(sessionId, player, message, done) {
    const dialog = createDialog(`
        <form data-report-form>
            <h2 tabindex="-1" autofocus>${t("Report or block")}</h2>
            <p class="report-player"></p>
            <blockquote class="report-message" hidden></blockquote>
            <fieldset class="option inline report-reasons">
                <legend>${t("What is wrong?")}</legend>
                ${Object.entries(REPORT_REASONS).map(([value, text], i) => `<label class="option-choice"><input type="radio" name="reason" value="${value}"${i === 0 ? " checked" : ""}><span class="option-text"><strong>${t(text)}</strong></span></label>`).join("")}
            </fieldset>
            <label>${t("Details (optional)")} <textarea name="details" rows="2" maxlength="${REPORT_DETAILS_MAX_LENGTH}"></textarea></label>
            <label class="check"><input type="checkbox" name="block"> <span>${t("Also block this player")}</span></label>
            <p class="error" role="alert"></p>
            <div class="actions"><button type="submit">${t("Send report")}</button><button type="button" class="danger" data-block>${t("Block without a report")}</button><button type="button" class="secondary" data-close>${t("Cancel")}</button></div>
            <p class="hint">${t("Blocking hides the player's messages, name and picture from you, and tells GamesLane")}</p>
        </form>
        <div data-thanks hidden>
            <h2>${t("Thank you!")}</h2>
            <p data-thanks-text></p>
            <div class="actions"><button type="button" data-close>${t("Close")}</button></div>
        </div>`);
    const form = dialog.querySelector("[data-report-form]");
    const error = form.querySelector(".error");
    form.querySelector(".report-player").append(iconElement(player.icon), el("strong", null, player.name));
    if (message) {
        const quote = form.querySelector(".report-message");
        quote.hidden = false;
        quote.textContent = message.text;
    }
    const send = (button, busyText, thanks, blocks, method, ...args) => withBusyButton(button, busyText, async () => {
        error.textContent = "";
        try {
            await connection.invoke(method, sessionId, ...args);
        } catch (err) {
            error.textContent = errorText(err);
            return;
        }
        done(blocks);
        form.hidden = true;
        dialog.querySelector("[data-thanks]").hidden = false;
        dialog.querySelector("[data-thanks-text]").textContent = thanks;
    });
    form.addEventListener("submit", (event) => {
        event.preventDefault();
        const block = form.elements.block.checked;
        send(form.querySelector('[type="submit"]'), t("Sending…"), t("Your report was sent. We act on every report within 24 hours"), block,
            "ReportPlayer", { playerId: player.playerId, messageNumber: message?.number ?? null, reason: form.elements.reason.value,
                details: form.elements.details.value, block });
    });
    const blockButton = form.querySelector("[data-block]");
    blockButton.addEventListener("click", () => send(blockButton, t("Blocking…"),
        t("The player is blocked. You can unblock them in your profile"), true, "BlockPlayer", player.playerId, message?.number ?? null));
    dialog.addEventListener("close", () => dialog.remove());
    dialog.showModal();
}

// The feedback form: a problem, an idea or another comment, posted by the server as a public GitHub issue, with the
// page and language it was sent from. The sender's display name is included only if they tick the box. Once sent, it
// thanks them.
const FEEDBACK_MAX_LENGTH = 2000;

function openFeedbackDialog() {
    const types = ["Problem", "Idea", "Other"];
    const dialog = createDialog(`
        <form data-feedback-form>
            <h2>${t("Send feedback")}</h2>
            <p class="hint">${t("Tell us about a problem, or share an idea")}</p>
            <fieldset class="option inline">
                <legend>${t("Kind of comment")}</legend>
                ${types.map((type, i) => `<label class="option-choice"><input type="radio" name="type" value="${type}"${i === 0 ? " checked" : ""}><span class="option-text"><strong>${t(type)}</strong></span></label>`).join("")}
            </fieldset>
            <label>${t("Your comment")} <textarea name="text" rows="5" maxlength="${FEEDBACK_MAX_LENGTH}" required></textarea></label>
            <label class="check"><input type="checkbox" name="includeName"> <span data-name></span></label>
            <p class="hint">${t("Comments are posted publicly on GitHub, so do not include personal details such as your email or phone number")}</p>
            <p class="error" role="alert"></p>
            <div class="actions"><button type="submit">${t("Send comment")}</button><button type="button" class="secondary" data-close>${t("Cancel")}</button></div>
        </form>
        <div data-thanks hidden>
            <h2>${t("Thank you!")}</h2>
            <p>${t("Your comment was posted")}</p>
            <div class="actions"><button type="button" data-close>${t("Close")}</button></div>
        </div>`);
    const form = dialog.querySelector("[data-feedback-form]");
    const error = form.querySelector(".error");
    form.querySelector("[data-name]").textContent = t("Include my name ({name})", { name: account.name ?? "" });
    form.addEventListener("submit", (event) => {
        event.preventDefault();
        withBusyButton(form.querySelector('[type="submit"]'), t("Sending…"), async () => {
            error.textContent = "";
            const response = await postJson("/api/feedback", {
                type: form.elements.type.value,
                text: form.elements.text.value,
                includeName: form.elements.includeName.checked,
                page: location.pathname,
                language: language.code,
            }).catch(() => null);
            const result = await response?.json().catch(() => null);
            if (response?.ok) {
                form.hidden = true;
                dialog.querySelector("[data-thanks]").hidden = false;
                return;
            }
            error.textContent = response?.status === 429
                ? t("You have sent several comments. Try again in an hour")
                : translateServerText(result?.error) ?? t(response ? "Something went wrong" : "Could not reach the server. Check your connection and try again");
        });
    });
    dialog.addEventListener("close", () => dialog.remove());
    dialog.showModal();
}

// The main screen's "Send feedback" link, shown when the server can post comments.
function setUpFeedbackLink() {
    const link = document.getElementById("feedback-link");
    if (!link) return;
    link.hidden = !account.feedback;
    link.addEventListener("click", (event) => {
        event.preventDefault();
        openFeedbackDialog();
    });
}

// Each external provider's logo, for its sign-in button.
const PROVIDER_LOGOS = {
    Apple: `<svg viewBox="0 0 24 24" aria-hidden="true"><path fill="currentColor" d="M16.37 12.73c-.02-2.17 1.77-3.21 1.85-3.26-1.01-1.47-2.58-1.67-3.13-1.7-1.33-.13-2.6.79-3.28.79-.68 0-1.72-.77-2.83-.75-1.45.02-2.8.85-3.55 2.15-1.52 2.63-.39 6.52 1.09 8.66.72 1.04 1.58 2.21 2.7 2.17 1.09-.04 1.5-.7 2.81-.7 1.31 0 1.68.7 2.83.68 1.17-.02 1.91-1.06 2.62-2.11.83-1.21 1.17-2.38 1.19-2.44-.03-.01-2.28-.87-2.3-3.49zM14.22 6.36c.6-.73 1.01-1.74.9-2.75-.87.04-1.92.58-2.54 1.31-.56.64-1.05 1.67-.92 2.66.97.08 1.96-.49 2.56-1.22z"/></svg>`,
    Google: `<svg viewBox="0 0 48 48" aria-hidden="true"><path fill="#EA4335" d="M24 9.5c3.54 0 6.71 1.22 9.21 3.6l6.85-6.85C35.9 2.38 30.47 0 24 0 14.62 0 6.51 5.38 2.56 13.22l7.98 6.19C12.43 13.72 17.74 9.5 24 9.5z"/><path fill="#4285F4" d="M46.98 24.55c0-1.57-.15-3.09-.38-4.55H24v9.02h12.94c-.58 2.96-2.26 5.48-4.78 7.18l7.73 6c4.51-4.18 7.09-10.36 7.09-17.65z"/><path fill="#FBBC05" d="M10.53 28.59c-.48-1.45-.76-2.99-.76-4.59s.27-3.14.76-4.59l-7.98-6.19C.92 16.46 0 20.12 0 24c0 3.88.92 7.54 2.56 10.78l7.97-6.19z"/><path fill="#34A853" d="M24 48c6.48 0 11.93-2.13 15.89-5.81l-7.73-6c-2.15 1.45-4.92 2.3-8.16 2.3-6.26 0-11.57-4.22-13.47-9.91l-7.98 6.19C6.51 42.62 14.62 48 24 48z"/></svg>`,
    Microsoft: `<svg viewBox="0 0 21 21" aria-hidden="true"><rect x="1" y="1" width="9" height="9" fill="#f25022"/><rect x="11" y="1" width="9" height="9" fill="#7fba00"/><rect x="1" y="11" width="9" height="9" fill="#00a4ef"/><rect x="11" y="11" width="9" height="9" fill="#ffb900"/></svg>`,
    Discord: `<svg viewBox="0 0 24 24" aria-hidden="true"><path fill="currentColor" d="M20.317 4.37a19.79 19.79 0 0 0-4.885-1.515.074.074 0 0 0-.079.037c-.21.375-.444.865-.608 1.25a18.27 18.27 0 0 0-5.487 0 12.64 12.64 0 0 0-.617-1.25.077.077 0 0 0-.079-.037A19.74 19.74 0 0 0 3.677 4.37a.07.07 0 0 0-.032.027C.533 9.046-.32 13.58.099 18.057a.082.082 0 0 0 .031.057 19.9 19.9 0 0 0 5.993 3.03.078.078 0 0 0 .084-.028c.462-.63.874-1.295 1.226-1.994a.076.076 0 0 0-.041-.106 13.1 13.1 0 0 1-1.872-.892.077.077 0 0 1-.008-.128c.126-.094.252-.192.372-.291a.074.074 0 0 1 .078-.01c3.928 1.793 8.18 1.793 12.062 0a.074.074 0 0 1 .078.009c.12.099.246.198.373.292a.077.077 0 0 1-.006.127 12.3 12.3 0 0 1-1.873.892.077.077 0 0 0-.041.107c.36.698.772 1.362 1.225 1.993a.076.076 0 0 0 .084.028 19.84 19.84 0 0 0 6.002-3.03.077.077 0 0 0 .032-.054c.5-5.177-.838-9.674-3.549-13.66a.061.061 0 0 0-.031-.03zM8.02 15.33c-1.183 0-2.157-1.085-2.157-2.419 0-1.333.956-2.419 2.157-2.419 1.21 0 2.176 1.095 2.157 2.42 0 1.333-.956 2.418-2.157 2.418zm7.975 0c-1.183 0-2.157-1.085-2.157-2.419 0-1.333.955-2.419 2.157-2.419 1.21 0 2.176 1.095 2.157 2.42 0 1.333-.946 2.418-2.157 2.418z"/></svg>`,
};

// The profile dialog's login part, for guests: Log in and Create account tabs, and a button per external provider
// (Apple first), named Sign in with… on Log in and Sign up with… on Create account. The apps sign in with providers in the phone's sign-in window (see signInInApp); the iPhone app signs
// in with Apple in Apple's own sheet (see signInWithAppleInApp), which it offers even when the website does not, and
// the Android app signs in with Apple as with the other providers, when the website offers it. An app version
// without the plugin leaves out Google, which does not allow sign-in inside an app's web view.
// `profile` gives the display name and icon for a new account.
function setUpLogin(dialog, profile) {
    const providers = dialog.querySelector(".login-providers");
    const appleInApp = typeof appPlugin?.signInWithApple === "function";
    const offered = [...new Set([...(appleInApp ? ["Apple"] : []), ...account.providers])]
        .filter((provider) => !(isNativeApp && !appPlugin && provider === "Google"))
        .sort((a, b) => (b === "Apple") - (a === "Apple"));
    providers.hidden = offered.length === 0;
    let tab = "login";
    const providerText = (provider) => tab === "register"
        ? t("Sign up with {provider}", { provider }) : t("Sign in with {provider}", { provider });
    const labels = [];
    for (const provider of offered) {
        const link = document.createElement("a");
        link.className = `button provider-button provider-${provider.toLowerCase()}`;
        link.href = externalSignInUrl(provider);
        const logo = el("span", "provider-logo");
        logo.innerHTML = PROVIDER_LOGOS[provider] ?? "";
        const label = el("span", "provider-label", providerText(provider));
        link.append(logo, label);
        const notBusy = () => {
            link.classList.remove("is-busy");
            link.removeAttribute("aria-disabled");
            label.textContent = providerText(provider);
        };
        labels.push({ link, label, provider });
        // The dialog stays open while the browser goes to the provider; the link shows a spinner meanwhile.
        link.addEventListener("click", async (event) => {
            if (link.classList.contains("is-busy")) {
                event.preventDefault();
                return;
            }
            sessionStorage.setItem(PREVIOUS_TOKEN_KEY, token);
            link.classList.add("is-busy");
            link.setAttribute("aria-disabled", "true");
            label.textContent = t("Connecting to {provider}…", { provider });
            if (appPlugin) {
                event.preventDefault();
                if (!(await (provider === "Apple" && appleInApp ? signInWithAppleInApp() : signInInApp(provider)))) {
                    sessionStorage.removeItem(PREVIOUS_TOKEN_KEY);
                    notBusy();
                }
            }
        });
        // Coming back with the browser's Back button can restore the page with the spinner still showing.
        window.addEventListener("pageshow", notBusy);
        providers.appendChild(link);
    }

    const show = (shown) => {
        tab = shown;
        dialog.querySelectorAll("[data-tab]").forEach((b) => b.setAttribute("aria-selected", String(b.dataset.tab === tab)));
        dialog.querySelectorAll("[data-panel]").forEach((p) => { p.hidden = p.dataset.panel !== tab; });
        labels.filter(({ link }) => !link.classList.contains("is-busy"))
            .forEach(({ label, provider }) => { label.textContent = providerText(provider); });
    };
    dialog.querySelectorAll("[data-tab]").forEach((b) => b.addEventListener("click", () => show(b.dataset.tab)));
    show("login");

    const panel = (name) => dialog.querySelector(`[data-panel="${name}"]`);
    const onSubmit = (name, busyText, url, body) => panel(name).addEventListener("submit", async (event) => {
        event.preventDefault();
        if (name === "register") sessionStorage.setItem(ACCOUNT_CREATED_KEY, "1");
        if (!(await submitAccountForm(event.target, busyText, url, body(new FormData(event.target)), true))) {
            sessionStorage.removeItem(ACCOUNT_CREATED_KEY);
        }
    });
    onSubmit("login", t("Logging in…"), "/auth/login", (f) => ({ username: f.get("username"), password: f.get("password") }));
    onSubmit("register", t("Creating account…"), "/auth/register", (f) => ({
        username: f.get("username"), password: f.get("password"), ...profile(),
    }));
}

// Shrinks a picture to a 128×128 square in the browser and uploads it as the user's icon.
async function uploadIcon(file, errorElement) {
    let blob;
    try {
        const image = await createImageBitmap(file);
        const size = Math.min(image.width, image.height);
        const canvas = document.createElement("canvas");
        canvas.width = canvas.height = 128;
        canvas.getContext("2d").drawImage(image, (image.width - size) / 2, (image.height - size) / 2, size, size, 0, 0, 128, 128);
        blob = await new Promise((resolve) => canvas.toBlob(resolve, "image/webp", 0.85));
    } catch {
        errorElement.textContent = t("That file could not be read as a picture");
        return false;
    }

    const response = await authFetch("/auth/icon", { method: "POST", headers: { "Content-Type": blob.type }, body: blob }).catch(() => null);
    if (response?.ok) {
        saveToken((await response.json()).accessToken);
        reloadWithProfile();
        return true;
    }
    const result = await response?.json().catch(() => null);
    errorElement.textContent = translateServerText(result?.error) ?? t("The picture could not be uploaded");
    return false;
}

// A button that copies `text`; it says "Copied!" for a moment instead of `label`, or shows `failure` if copying fails.
function copyButton(text, label, failure) {
    const button = el("button", null, label);
    button.type = "button";
    button.hidden = !navigator.clipboard;
    let timer = 0;
    button.addEventListener("click", async () => {
        try {
            await navigator.clipboard.writeText(text);
            button.textContent = t("Copied!");
            clearTimeout(timer);
            timer = setTimeout(() => { button.textContent = label; }, 2000);
        } catch {
            showError(failure);
        }
    });
    return button;
}

// The invite dialog, opened by the game code button in the session bar: the QR code of the invite link (from the
// server's /api/tv/qr), the game code, and Share… (the device's share sheet) or, where there is none, Copy link.
function openInviteDialog(sessionId, joinUrl) {
    const dialog = createDialog(`
        <h2>${t("Invite friends")}</h2>
        <img class="invite-qr" src="/api/tv/qr?text=${encodeURIComponent(joinUrl)}" alt="">
        <p class="invite-code"></p>
        <p class="hint">${t("Scan the QR code to join, or enter the code in the GamesLane main lobby")}</p>
        <div class="actions"><button type="button" class="secondary" data-close>${t("Close")}</button></div>`);
    dialog.classList.add("invite-dialog");
    dialog.querySelector(".invite-code").textContent = sessionId;
    dialog.querySelector(".actions").prepend(inviteLinkButton(joinUrl));
    dialog.addEventListener("close", () => dialog.remove());
    dialog.showModal();
}

// The button that sends the invite link: Share… or, where the device cannot share, Copy link. The Android app opens the
// share sheet itself, as its web view has no navigator.share.
function inviteLinkButton(joinUrl) {
    const share = typeof appPlugin?.share === "function" ? (data) => appPlugin.share(data)
        : navigator.share ? (data) => navigator.share(data) : null;
    if (share) {
        const send = el("button", null, t("Share…"));
        send.type = "button";
        send.addEventListener("click", () => share({ title: t("Join my GamesLane game"), url: joinUrl }).catch(() => {}));
        return send;
    }
    return copyButton(joinUrl, t("Copy link"), t("Could not copy. Select the link and copy it manually"));
}

// The game code in the session bar is a button that opens the invite dialog.
function setUpInviteButton(sessionId, joinUrl) {
    const code = $("session-code").closest(".code");
    code.setAttribute("aria-label", `${t("Invite friends")}: ${sessionId}`);
    code.setAttribute("aria-haspopup", "dialog");
    code.addEventListener("click", () => openInviteDialog(sessionId, joinUrl));
}

// The lobby, except on a TV: the invite (in a private game) first, or beside the players on a wide screen, and the game's
// options under Start. The invite has the QR code, the game code, which opens the invite dialog, and Share… or Copy link.
// Returns a function that shows it for the state: once the game can start, Start is the main button instead of Share…,
// and once all the seats are taken, the invite is one line without the QR code, since others can still come to watch.
function setUpLobby(sessionId, joinUrl) {
    const lobby = $("session-lobby");
    const code = el("button", "lobby-code", Object.assign(el("span", null, "🔑"), { ariaHidden: "true" }), " ", el("strong", null, sessionId));
    code.type = "button";
    code.setAttribute("aria-label", `${t("Invite friends")}: ${sessionId}`);
    code.setAttribute("aria-haspopup", "dialog");
    code.addEventListener("click", () => openInviteDialog(sessionId, joinUrl));
    const send = inviteLinkButton(joinUrl);
    const invite = el("div", "lobby-invite",
        Object.assign(el("img", "lobby-qr"), { src: `/api/tv/qr?text=${encodeURIComponent(joinUrl)}`, alt: "" }),
        el("div", "lobby-invite-text", el("h3", null, t("Invite friends")), code, send));
    const options = $("lobby-options");
    const players = el("div", "lobby-players", ...lobby.childNodes);
    players.append(options);
    lobby.append(invite, players);
    return (isPublic, canStart, isFull) => {
        invite.hidden = isPublic;
        send.classList.toggle("secondary", canStart);
        lobby.classList.toggle("full", isFull);
    };
}

// On a TV, a private game's code is shown with the QR code of its invite link, small beside the code in the session
// bar. The lobby (see setUpTvLobby) shows the QR code large (#tv-invite, hidden by update() in a public game, as the code).
function setUpTvInvite(sessionId, joinUrl) {
    const src = `/api/tv/qr?text=${encodeURIComponent(joinUrl)}`;
    $("session-code").closest(".code").prepend(Object.assign(el("img", "tv-code-qr"), { src, alt: "" }));
    const invite = el("div", "tv-invite", Object.assign(el("img", "tv-invite-qr"), { src, alt: "" }),
        el("p", "invite-code", sessionId), el("p", "hint", t("Scan the QR code to join, or enter the code in the GamesLane main lobby")));
    invite.id = "tv-invite";
    invite.hidden = true;
    setUpTvLobby(invite);
}

// On a TV the lobby has no session bar: the game's picture and name in the middle, and under them the players, with the
// invite (in a private game) beside them.
function setUpTvLobby(invite) {
    const lobby = $("session-lobby");
    const bar = document.querySelector(".session-bar");
    const players = el("div", "tv-lobby-players", ...lobby.childNodes);
    const title = el("div", "tv-lobby-title", Object.assign(el("img"), { src: bar.querySelector(".session-art").src, alt: "" }),
        el("h2", null, bar.querySelector(".session-name").textContent));
    lobby.append(title, el("div", "tv-lobby-row", players, invite));
}

function el(tag, className, ...content) {
    const element = document.createElement(tag);
    if (className) {
        element.className = className;
    }
    element.append(...content);
    return element;
}

// The help: ? in the top bar opens a side panel (the whole screen on phones) with the help in the chosen language,
// help.html in English and help.<code>.html in the others. Each section is a folded title with a short text and, folded
// inside it, More details. Opening the panel unfolds the sections about what the page shows: the main screen, or on a
// game page the game (and the session lobby while it is shown, see setLobby), and the other available games' sections
// stay folded. On a game page, the lobby's section links to the game's section. The first time a user opens the main
// screen or a game's page in this browser, a tip under ? points to it for 10 seconds, a second after the page opens. Pages
// without help (e.g. the admin page) have no ?, nor have game pages on a TV.
function startHelp() {
    const page = location.pathname === "/" ? "/index.html" : location.pathname;
    const section = page === "/index.html" ? "main-screen"
        : Object.values(GAME_PAGES).includes(page) ? page.slice(1, -".html".length) : null;
    if (!section || tvDisplay) {
        return { setLobby() {} };
    }
    let topics = [section];

    const button = el("button", "help-button", "?");
    button.type = "button";
    button.title = t("Help");
    button.setAttribute("aria-label", t("Help"));
    button.setAttribute("aria-haspopup", "dialog");
    button.setAttribute("aria-expanded", "false");
    const tip = el("button", "help-tip", t(section === "main-screen" ? "New here? Tap ? for help" : "New to this game? Tap ? for how to play"));
    tip.type = "button";
    tip.hidden = true;
    (document.querySelector(".top .language") ?? $("account")).before(el("div", "help", button, tip));

    const close = el("button", "chat-close", "✕");
    close.type = "button";
    close.title = t("Close the help");
    close.setAttribute("aria-label", t("Close the help"));
    const body = el("div", "chat-body help-body", el("p", "hint", t("Loading…")));
    const panel = el("aside", "chat-panel help-panel", el("div", "chat-head", el("h2", null, t("Help")), close), body);
    panel.hidden = true;
    panel.setAttribute("role", "dialog");
    panel.setAttribute("aria-label", t("Help"));
    document.body.append(panel);

    const url = language === LANGUAGES[0] ? "/help.html" : `/help.${language.code}.html`;
    let loading = null;
    const load = () => loading ??= fetch(url)
        .then((response) => (response.ok ? response.text() : Promise.reject(new Error(response.statusText))))
        .then((html) => {
            const content = new DOMParser().parseFromString(html, "text/html").querySelector(".help-content");
            if (!["Premium", "Admin"].includes(account.userLevel)) {
                (account.premiumGames ?? []).map((type) => GAME_PAGES[type]?.slice(1, -".html".length)).forEach((game) => {
                    const gameSection = content.querySelector(`#help-${game}`);
                    if (gameSection?.id !== `help-${section}`) gameSection?.remove();
                });
            }
            body.replaceChildren(...content.children);
            // On a game page, the lobby's section links to the game's own section, which it unfolds and scrolls to.
            const gameLink = body.querySelector(".help-game-link");
            const gameSection = body.querySelector(`#help-${section}`);
            if (gameLink && gameSection && section !== "main-screen") {
                gameLink.hidden = false;
                gameLink.querySelector("a").addEventListener("click", (event) => {
                    event.preventDefault();
                    gameSection.open = true;
                    body.scrollTop = gameSection.offsetTop - body.offsetTop;
                });
            }
            return true;
        })
        .catch(() => {
            loading = null;
            body.replaceChildren(el("p", "error", t("Could not load the help. Check your connection and try again")));
            return false;
        });

    async function show(open) {
        panel.hidden = !open;
        button.setAttribute("aria-expanded", String(open));
        if (!open) return;
        tip.hidden = true;
        await accountReady;
        if (!(await load())) return;
        body.querySelectorAll(".help-section").forEach((s) => { s.open = topics.some((topic) => s.id === `help-${topic}`); });
        body.querySelectorAll(".help-more").forEach((more) => { more.open = false; });
        const first = body.querySelector(`#help-${topics[0]}`);
        body.scrollTop = first ? first.offsetTop - body.offsetTop : 0;
    }

    button.addEventListener("click", () => show(panel.hidden));
    close.addEventListener("click", () => show(false));
    tip.addEventListener("click", () => show(true));
    document.addEventListener("keydown", (event) => {
        if (event.key === "Escape" && !panel.hidden) show(false);
    });

    const tipKey = `helpTipSeen:${section}`;
    if (!localStorage.getItem(tipKey)) {
        setTimeout(() => {
            if (!panel.hidden) return;
            localStorage.setItem(tipKey, "1");
            tip.hidden = false;
            setTimeout(() => { tip.hidden = true; }, 10000);
        }, 1000);
    }

    return {
        // While a game page shows the session lobby, the help also unfolds the lobby's section, first.
        setLobby(inLobby) {
            topics = inLobby ? ["lobby", section] : [section];
        },
    };
}

// Confetti falling over the page for a success of the user (e.g. winning a round, or the team reaching its goal in a
// cooperative game), with a short fanfare unless sound is off in the user's profile. Each success is celebrated once:
// `key` names it within the session's game (e.g. the round), and it is remembered for the browser tab, so reloading
// the page does not show it again. The confetti is not shown with reduced motion; the fanfare still plays.
const CONFETTI_COLORS = ["#e6a93c", "#c2561a", "#2f7d45", "#3f6fd8", "#c0281b", "#8a4fd8", "#f4efe6"];

// On iPhones, GamesLane's sounds play as background sounds (mixed with music or a podcast already playing, which goes
// on), so the silent switch mutes them.
if (navigator.audioSession) {
    try {
        navigator.audioSession.type = "ambient";
    } catch {
        // Not supported on this browser.
    }
}

// The fanfare is made by the browser, so no sound file is needed. Browsers only allow sound after the user has tapped
// the page, so it is set up on each tap and resumed when the page is shown again. A TV is never tapped: its page sets it
// up at once (TV browsers and the Android TV app allow it), and again on each press of the remote's keys.
let celebrationAudio = null;
function setUpAudio() {
    try {
        celebrationAudio ??= new AudioContext();
        celebrationAudio.resume().catch(() => {});
    } catch {
        // No sound on this browser.
    }
}
addEventListener("pointerdown", setUpAudio, { capture: true });
if (tvDisplay) {
    setUpAudio();
    addEventListener("keydown", setUpAudio, { capture: true });
}

// A TV cannot scroll: when the game is taller than the screen, it is shown smaller (zoomed out) so that all of it fits.
function fitToTvScreen() {
    const main = document.querySelector("main");
    if (!main) return;
    let fitting = false;
    let again = false;
    const fit = () => {
        if (fitting) {
            again = true;
            return;
        }
        fitting = true;
        main.style.zoom = "";
        let zoom = 1;
        for (let i = 0; i < 8; i++) {
            const over = document.documentElement.scrollHeight - innerHeight;
            if (over <= 0) break;
            const height = main.getBoundingClientRect().height;
            zoom *= Math.max(0.3, (height - over) / height) * (i < 7 ? 1 : 0.97);
            main.style.zoom = String(zoom);
        }
        requestAnimationFrame(() => {
            fitting = false;
            if (again) {
                again = false;
                fit();
            }
        });
    };
    new ResizeObserver(fit).observe(main);
    addEventListener("resize", fit);
    fit();
}
if (tvDisplay) {
    if (document.readyState === "loading") document.addEventListener("DOMContentLoaded", fitToTvScreen);
    else fitToTvScreen();
}
document.addEventListener("visibilitychange", () => {
    if (!document.hidden) celebrationAudio?.resume().catch(() => {});
});

// Plays `sound(audio, start)` (built by the browser) on the shared audio, unless sound is off in the user's profile.
function playSound(sound) {
    const audio = celebrationAudio;
    if (!audio || !userSettings().sound) return;
    (audio.state === "running" ? Promise.resolve() : audio.resume()).then(() => sound(audio, audio.currentTime)).catch(() => {});
}

// Confetti falling over the screen for a moment, unless the user prefers less motion; inside `parent` (e.g. an open
// dialog, which shows above everything else) if given.
function showConfetti(parent = document.body) {
    if (matchMedia("(prefers-reduced-motion: reduce)").matches) return;
    const layer = el("div", "confetti");
    layer.setAttribute("aria-hidden", "true");
    for (let i = 0; i < 140; i++) {
        const piece = el("span", "confetti-piece");
        piece.style.setProperty("--x", `${Math.random() * 100}vw`);
        piece.style.setProperty("--drift", `${(Math.random() - 0.5) * 40}vw`);
        piece.style.setProperty("--spin", `${(Math.random() - 0.5) * 1440}deg`);
        piece.style.animationDelay = `${Math.random() * 0.8}s`;
        piece.style.animationDuration = `${2.4 + Math.random() * 1.8}s`;
        piece.style.background = CONFETTI_COLORS[i % CONFETTI_COLORS.length];
        layer.append(piece);
    }
    parent.append(layer);
    setTimeout(() => layer.remove(), 5200);
}

// Game sounds, made by the browser like the fanfare (no sound files) and played with playSound, so they follow the
// Sound switch of the user's profile: GAME_SOUNDS[name](audio, start). tone() plays a note and noise() a burst of
// filtered noise (a card's swish, a die's click).
let noiseBuffer = null;

function noise(audio, at, length, { volume = 0.3, type = "bandpass", frequency = 2000, q = 1 } = {}) {
    if (noiseBuffer?.sampleRate !== audio.sampleRate) {
        noiseBuffer = audio.createBuffer(1, audio.sampleRate, audio.sampleRate);
        const data = noiseBuffer.getChannelData(0);
        for (let i = 0; i < data.length; i++) data[i] = Math.random() * 2 - 1;
    }
    const source = audio.createBufferSource();
    source.buffer = noiseBuffer;
    const filter = audio.createBiquadFilter();
    filter.type = type;
    filter.frequency.value = frequency;
    filter.Q.value = q;
    const gain = audio.createGain();
    gain.gain.setValueAtTime(volume, at);
    gain.gain.exponentialRampToValueAtTime(0.0001, at + length);
    source.connect(filter).connect(gain).connect(audio.destination);
    source.start(at, Math.random() * 0.5);
    source.stop(at + length + 0.02);
}

function tone(audio, at, frequency, length, { volume = 0.2, type = "sine", to = null } = {}) {
    const oscillator = audio.createOscillator();
    const gain = audio.createGain();
    oscillator.type = type;
    oscillator.frequency.setValueAtTime(frequency, at);
    if (to) oscillator.frequency.exponentialRampToValueAtTime(to, at + length);
    gain.gain.setValueAtTime(0.0001, at);
    gain.gain.exponentialRampToValueAtTime(volume, at + 0.01);
    gain.gain.exponentialRampToValueAtTime(0.0001, at + length);
    oscillator.connect(gain).connect(audio.destination);
    oscillator.start(at);
    oscillator.stop(at + length + 0.02);
}

const GAME_SOUNDS = {
    // A very soft, low tap for every button.
    click: (audio, at) => tone(audio, at, 360, 0.025, { volume: 0.018, to: 180 }),
    // A card in the hand tapped (chosen or played): a soft, low "tock", like a phone's keyboard click.
    select: (audio, at) => {
        tone(audio, at, 520, 0.03, { volume: 0.035, to: 260 });
        noise(audio, at, 0.012, { volume: 0.025, type: "lowpass", frequency: 1200 });
    },
    // A card played, drawn or turned: the answer to the card's "tock", a lower, rounder "tock-tuck" as it lands.
    card: (audio, at) => {
        tone(audio, at, 440, 0.06, { volume: 0.035, to: 220 });
        tone(audio, at + 0.06, 330, 0.08, { volume: 0.03, to: 165 });
    },
    // A riffle: many quick card flicks, then the deck squared with a soft thud.
    shuffle: (audio, at) => {
        for (let i = 0; i < 28; i++) {
            noise(audio, at + i * 0.032 + Math.random() * 0.01, 0.03, { volume: 0.22, frequency: 2800 + Math.random() * 1600, q: 0.8 });
        }
        noise(audio, at + 1.0, 0.14, { volume: 0.35, type: "lowpass", frequency: 700 });
    },
    // Dice rattling in a cup, then landing.
    dice: (audio, at) => {
        for (let i = 0; i < 10; i++) {
            const hit = at + i * 0.055 + Math.random() * 0.03;
            noise(audio, hit, 0.035, { volume: 0.3, frequency: 1400 + Math.random() * 2200, q: 5 });
            tone(audio, hit, 600 + Math.random() * 600, 0.03, { volume: 0.04, type: "square" });
        }
        [0.62, 0.74].forEach((delay) => noise(audio, at + delay, 0.06, { volume: 0.4, frequency: 900, q: 3 }));
    },
    // A single die thrown: as the dice (its recording is used instead where it plays).
    die: (audio, at) => GAME_SOUNDS.dice(audio, at),
    // A checker set down on the board: a soft, low knock.
    checker: (audio, at) => {
        tone(audio, at, 180, 0.07, { volume: 0.08 });
        noise(audio, at, 0.03, { volume: 0.04, type: "lowpass", frequency: 900 });
    },
    // A chip taken: a light clink.
    chip: (audio, at) => {
        tone(audio, at, 2400, 0.12, { volume: 0.1, type: "triangle" });
        tone(audio, at + 0.05, 3200, 0.1, { volume: 0.07, type: "triangle" });
    },
    // One of the last seconds of the user's turn timer: a short tick, a semitone higher at each `step` (from 0).
    tick: (audio, at, step = 0) => tone(audio, at, 660 * 2 ** (step / 12), 0.08, { volume: 0.08, type: "triangle" }),
    // A card put where it cannot go: a short, low buzz.
    wrong: (audio, at) => {
        tone(audio, at, 150, 0.09, { volume: 0.07, type: "square", to: 110 });
        tone(audio, at + 0.1, 120, 0.12, { volume: 0.07, type: "square", to: 90 });
    },
    // The user's turn has come: two rising notes.
    turn: (audio, at) => {
        tone(audio, at, 660, 0.14, { volume: 0.12 });
        tone(audio, at + 0.12, 990, 0.2, { volume: 0.12 });
    },
    // The user's turn has come in a two-player board game, right after the other player's move was heard: the same two
    // rising notes, lower and softer.
    softTurn: (audio, at) => {
        tone(audio, at, 392, 0.14, { volume: 0.05 });
        tone(audio, at + 0.12, 523, 0.2, { volume: 0.05 });
    },
    // Yaniv is called: a bright brass chord.
    yaniv: (audio, at) => {
        [392, 523, 659].forEach((f) => tone(audio, at, f, 0.45, { volume: 0.07, type: "sawtooth" }));
        [523, 659, 784].forEach((f) => tone(audio, at + 0.3, f, 0.7, { volume: 0.07, type: "sawtooth" }));
    },
    // A round won, a highlight (see showMoments) or a medal: a rising C major arpeggio, its last note held.
    fanfare: (audio, at) => {
        [[523, 0, 0.18], [659, 0.12, 0.18], [784, 0.24, 0.18], [1047, 0.36, 0.6]]
            .forEach(([f, delay, length]) => tone(audio, at + delay, f, length, { volume: 0.3, type: "triangle" }));
    },
    // A round lost or a setback: two falling notes, "oh-oh", the second lower and longer.
    ohoh: (audio, at) => {
        tone(audio, at, 494, 0.22, { volume: 0.12, to: 466 });
        tone(audio, at + 0.27, 392, 0.5, { volume: 0.12, to: 330 });
    },
    // The game won (see celebrateResult): a brass call (three quick Gs, then C), a drum roll under a rising run, and a
    // held C major chord with a last drum hit, about two seconds.
    victory: (audio, at) => {
        const brass = (f, delay, length, volume = 0.06) => {
            tone(audio, at + delay, f, length, { volume, type: "sawtooth" });
            tone(audio, at + delay, f, length, { volume: volume * 1.5, type: "triangle" });
        };
        [0, 0.14, 0.28].forEach((delay) => brass(392, delay, 0.12));
        brass(523, 0.42, 0.36);
        for (let i = 0; i < 7; i++) tone(audio, at + 0.8 + i * 0.035, 95, 0.12, { volume: 0.12, to: 55 });
        [[659, 0.8], [784, 0.92]].forEach(([f, delay]) => brass(f, delay, 0.12));
        [523, 659, 784, 1047].forEach((f) => brass(f, 1.04, 1.2, 0.045));
        tone(audio, at + 1.04, 90, 0.5, { volume: 0.4, to: 45 });
    },
    // The game lost (see celebrateResult): four falling brass notes, "wah, wah, wah, wahhh", the last held and sinking,
    // about two seconds.
    defeat: (audio, at) => {
        [[392, 0, 0.34], [370, 0.4, 0.34], [349, 0.8, 0.34], [330, 1.2, 1.0]].forEach(([f, delay, length], i) => {
            const to = i === 3 ? 294 : f * 0.98;
            tone(audio, at + delay, f, length, { volume: 0.05, type: "sawtooth", to });
            tone(audio, at + delay, f / 2, length, { volume: 0.1, type: "triangle", to: to / 2 });
        });
    },
    // A Mancala seed dropped into a pit: a light pebble click.
    seed: (audio, at) => {
        noise(audio, at, 0.03, { volume: 0.18, frequency: 2600 + Math.random() * 1200, q: 6 });
        tone(audio, at, 1300 + Math.random() * 400, 0.04, { volume: 0.03, type: "triangle" });
    },
    // A player protects their last card: a rising shimmer.
    protect: (audio, at) => [523, 784, 1047, 1568].forEach((f, i) => tone(audio, at + i * 0.07, f, 0.35, { volume: 0.1, type: "triangle" })),
    // A player is caught without protection: a two-tone alarm.
    caught: (audio, at) => [0, 1, 2, 3].forEach((i) => tone(audio, at + i * 0.15, i % 2 ? 440 : 622, 0.14, { volume: 0.08, type: "square" })),
};

// Recorded sounds (wwwroot/sounds, from Kenney's Casino Audio, CC0; see sounds/LICENSE.txt), used instead of the
// browser-made sound of the same name: its file (one of `files` at random, if several), at `volume`, cut off with a fade
// at `length` seconds if given. A browser that cannot play them gets the browser-made sound.
const SOUND_FILES = {
    dice: { files: ["dice-throw-1"], volume: 0.8 },
    die: { files: ["die-throw-1"], volume: 0.8 },
    shuffle: { files: ["card-shuffle"], volume: 0.7, length: 2.4 },
    checker: { files: ["chip-lay-1"], volume: 0.45 },
};
const soundFiles = new Map();

function soundFile(audio, file) {
    if (!soundFiles.has(file)) {
        soundFiles.set(file, fetch(`/sounds/${file}.ogg`)
            .then((response) => (response.ok ? response.arrayBuffer() : Promise.reject(new Error(response.statusText))))
            .then((data) => audio.decodeAudioData(data))
            .catch(() => null));
    }
    return soundFiles.get(file);
}

// The recorded sounds are loaded once the audio is set up (on the first tap), so they play at once when needed.
addEventListener("pointerdown", () => {
    if (celebrationAudio) Object.values(SOUND_FILES).forEach(({ files }) => files.forEach((file) => soundFile(celebrationAudio, file)));
}, { once: true });

function playGameSound(name) {
    const recorded = SOUND_FILES[name];
    if (!recorded) {
        if (GAME_SOUNDS[name]) playSound(GAME_SOUNDS[name]);
        return;
    }
    playSound((audio) => soundFile(audio, recorded.files[Math.floor(Math.random() * recorded.files.length)]).then((buffer) => {
        const at = audio.currentTime;
        if (!buffer) {
            GAME_SOUNDS[name]?.(audio, at);
            return;
        }
        const source = audio.createBufferSource();
        const gain = audio.createGain();
        source.buffer = buffer;
        gain.gain.setValueAtTime(recorded.volume, at);
        if (recorded.length && buffer.duration > recorded.length) {
            gain.gain.setValueAtTime(recorded.volume, at + recorded.length - 0.4);
            gain.gain.linearRampToValueAtTime(0.0001, at + recorded.length);
            source.stop(at + recorded.length + 0.05);
        }
        source.connect(gain).connect(audio.destination);
        source.start(at);
    }));
}

// Every button tapped taps softly, on every page; a card in the user's hand (.rp-card) has its own "tock", and the
// squares and points of the board games (data-no-tap) are heard only by the move's own sound.
document.addEventListener("click", (event) => {
    const target = event.target instanceof Element ? event.target.closest("button, a.button, [role='button']") : null;
    if (target && !target.disabled && !target.hasAttribute("data-no-tap")) playGameSound(target.classList.contains("rp-card") ? "select" : "click");
}, { capture: true });

const reducedMotion = () => matchMedia("(prefers-reduced-motion: reduce)").matches;

// A big banner across the middle of the screen for a moment, with its sound, e.g. "Yaniv!" for everyone at the table.
// kind chooses its colors and size (see .game-banner in styles.css; "small" is a lighter one near the top).
function showBanner(title, text, kind, sound) {
    playGameSound(sound);
    const banner = el("div", `game-banner ${kind}`, el("strong", "game-banner-title", title), ...(text ? [el("span", "game-banner-text", text)] : []));
    banner.setAttribute("role", "status");
    document.body.append(banner);
    setTimeout(() => banner.remove(), kind === "small" ? 2200 : 2800);
}

// Celebrations (see "Celebrations and results" in the developer guide). While a game is played, the server sends its
// moments worth a quick banner (state.moments: rounds won, players finishing, highlights); each one shows once, as it
// comes, one after the other, in a small banner near the top. The players it cheers hear the fanfare and those it
// disappoints the oh-oh; watchers and TVs hear nothing, unless the moment is for everyone (moment.everyone). The text
// says "You" to a user holding its only seat.
const MOMENT_SOUNDS = { Fanfare: "fanfare", OhOh: "ohoh" };
let momentQueue = Promise.resolve();

function seatNames(state, seats) {
    return seats.map((seat) => state.seats[seat]?.name ?? t("Empty seat")).join(t(" and "));
}

function momentText(state, view, moment) {
    return moment.youText && moment.seats.length === 1 && view.isMe(moment.seats[0]) && view.mySeats.length === 1
        ? t(moment.youText, moment.values)
        : t(moment.text, { ...moment.values, name: seatNames(state, moment.seats) });
}

function momentSound(view, moment) {
    if (moment.everyone) return MOMENT_SOUNDS[moment.everyone];
    if (tvDisplay) return null;
    if (moment.cheered.some((seat) => view.isMe(seat))) return "fanfare";
    if (moment.disappointed.some((seat) => view.isMe(seat))) return "ohoh";
    return null;
}

// A moment's banner starts with 🎉 when it cheers someone and 😟 when it only disappoints, unless its text has its own
// mark (e.g. "🌙").
function momentMark(moment) {
    if (!/^[{\p{L}]/u.test(moment.text)) return "";
    return moment.cheered.length > 0 ? "🎉 " : moment.disappointed.length > 0 ? "😟 " : "";
}

function showMoments(state, view, moments) {
    moments.forEach((moment) => {
        const text = momentMark(moment) + momentText(state, view, moment);
        const sound = momentSound(view, moment);
        momentQueue = momentQueue.then(() => new Promise((resolve) => {
            showBanner(text, "", "small", sound);
            setTimeout(resolve, 2300);
        }));
    });
}

// The results screen's title for the user, and how it celebrates (see showResults): the crew's success or failure in a
// cooperative game, a draw, a total alone, or the user's place (a player's best, if they hold several seats); a watcher
// sees the winners.
function resultTitle(state, view, result) {
    if (result.crewWon !== null && result.crewWon !== undefined) {
        return result.crewWon ? { title: `🏆 ${t("The crew wins!")}`, effect: "win" } : { title: `🚨 ${t("The alarm went off")}`, effect: "lose" };
    }
    const places = result.places;
    if (places.length > 1 && places.every((p) => p.place === 1)) return { title: `🤝 ${t("Game drawn")}`, effect: null };
    if (places.length === 1 && view.isPlayer) return { title: `🏁 ${t("Game over")}`, effect: "alone" };
    const mine = places.filter((p) => p.seats.some((seat) => view.isMe(seat))).map((p) => p.place);
    if (mine.length === 0) {
        const first = places.filter((p) => p.place === 1).flatMap((p) => p.seats);
        const title = first.length === 1 ? t("{name} wins!", { name: seatNames(state, first) }) : t("{names} win the game!", { names: seatNames(state, first) });
        return { title: `🏆 ${title}`, effect: "watch" };
    }
    const place = Math.min(...mine);
    if (place === 1) return { title: `🏆 ${t("You win!")}`, effect: "win" };
    if (places.length === 2) return { title: `👏 ${t("Well played")}`, effect: "lose" };
    if (place <= 3) return { title: `${place === 2 ? "🥈" : "🥉"} ${t("You finished in place {n}!", { n: place })}`, effect: "medal" };
    return { title: `👏 ${t("Well played")}`, effect: null };
}

// A place's line on the results screen: its medal (🥇🥈🥉) or number, its players and its score.
function resultLine(state, view, place) {
    const medal = ["🥇", "🥈", "🥉"][place.place - 1] ?? `#${place.place}`;
    const names = el("span", "result-names");
    place.seats.forEach((seat, i) => names.append(...(i > 0 ? [t(" and ")] : []), seatLabel(state, seat, view)));
    const line = el("li", "result-line", el("span", "result-medal", medal), names,
        ...(place.score === null || place.score === undefined ? [] : [el("strong", "result-score", String(place.score))]));
    line.classList.toggle("mine", place.seats.some((seat) => view.isMe(seat)));
    return line;
}

// How the results screen celebrates, once: confetti and the victory tune for a win (the crew's too, for everyone), the
// victory tune alone for a game played alone, the fanfare for a medal, and the defeat tune for a loss in a game of two
// sides (or the crew's failure). Watchers see the winners' confetti in silence; a TV also plays the victory tune.
function celebrateResult(effect, dialog) {
    if (effect === "win" || effect === "watch") showConfetti(dialog);
    if (effect === "win" || effect === "alone" || (effect === "watch" && tvDisplay)) playGameSound("victory");
    else if (effect === "medal") playGameSound("fanfare");
    else if (effect === "lose") playGameSound("defeat");
}

// The deck being shuffled: card backs riffled together in the middle of the screen, three times, with the sound of a
// shuffle.
function showShuffle() {
    playGameSound("shuffle");
    if (reducedMotion()) return;
    const layer = el("div", "shuffle-layer", ...Array.from({ length: 12 }, (_, i) => {
        const card = el("span", `shuffle-card ${i % 2 ? "right" : "left"}`);
        card.style.setProperty("--i", String(Math.floor(i / 2)));
        return card;
    }));
    layer.setAttribute("aria-hidden", "true");
    document.body.append(layer);
    setTimeout(() => layer.remove(), 2400);
}

// Shows the shuffle when a card game's state counts a new shuffle (state.game.shuffles): the deal of a new game, hand or
// round, or a new pile made of the discards. Not when the page opens on a game already dealt.
function noticeShuffles(view, state, shuffles) {
    if (view.changed("shuffles", [state.gameNumber, shuffles])) showShuffle();
}

// Pages redraw their game screen on every update (a player's own cards come just after the table), which replaces the
// elements being animated. An animation started at `startedAt` (performance.now()) goes on in the new elements from
// where it was: animationAge gives the time it has run, or null once `duration` is over.
function animationAge(startedAt, duration) {
    const age = performance.now() - startedAt;
    return age >= 0 && age < duration ? age : null;
}

// Gives `element` the CSS animation of `className` (see styles.css) while the one started at `startedAt` runs, from
// where it is now.
function animateSince(element, className, startedAt, duration) {
    const age = animationAge(startedAt, duration);
    if (age === null || !(element instanceof Element)) return;
    element.classList.add(className);
    element.style.animationDelay = `${-age}ms`;
}

// Moves an element from where `from` is (an element or a rectangle on the screen) to where it now is, e.g. a card
// from a player to the pile, `age` milliseconds into the move (see animationAge). Nothing if either has no size (e.g.
// hidden).
function flyFrom(element, from, age = 0, duration = 450) {
    if (!element || !from || reducedMotion()) return;
    const start = from instanceof Element ? from.getBoundingClientRect() : from;
    const end = element.getBoundingClientRect();
    if (!start.width || !end.width) return;
    const dx = start.left + start.width / 2 - (end.left + end.width / 2);
    const dy = start.top + start.height / 2 - (end.top + end.height / 2);
    element.animate([
        { transform: `translate(${dx}px, ${dy}px) scale(0.7)`, opacity: 0.5 },
        { transform: "none", opacity: 1 },
    ], { duration, delay: -age, easing: "cubic-bezier(0.2, 0.8, 0.3, 1)" });
}

// Tells, card by card in the hand's order, whether a card is one the player drew, took or was given (`drawn`, from the
// server's private hand; of identical cards, as many as it lists): the pages mark those with a star (class just-drawn).
function drawnMarker(drawn) {
    const left = [...(drawn ?? [])];
    return (card) => {
        const index = left.indexOf(card);
        if (index < 0) return false;
        left.splice(index, 1);
        return true;
    };
}

// A card (face down unless `face` is given) flying from one place to another (elements or rectangles on the screen) and
// vanishing there, e.g. a card drawn from the pile to a player.
function flyCard(from, to, face = cardElement()) {
    if (!from || !to || reducedMotion()) return;
    const start = from instanceof Element ? from.getBoundingClientRect() : from;
    const end = to instanceof Element ? to.getBoundingClientRect() : to;
    if (!start.width || !end.width) return;
    face.classList.add("flying-card");
    face.style.left = `${start.left + start.width / 2}px`;
    face.style.top = `${start.top + start.height / 2}px`;
    document.body.append(face);
    const dx = end.left + end.width / 2 - (start.left + start.width / 2);
    const dy = end.top + end.height / 2 - (start.top + start.height / 2);
    const flight = face.animate([
        { transform: "translate(-50%, -50%)", opacity: 1 },
        { transform: `translate(calc(${dx}px - 50%), calc(${dy}px - 50%)) scale(0.6)`, opacity: 0.2 },
    ], { duration: 450, easing: "ease-in" });
    flight.onfinish = flight.oncancel = () => face.remove();
}

// Where a seat is on the screen, for cards flying to or from it: the user's own hands (the element `handsId`) for their
// seats, otherwise the seat's line (marked data-seat) in the players' list `listId` while it is shown, otherwise just
// above the top of the screen.
function seatSpot(view, seat, handsId, listId) {
    const places = [view.isMe(seat) ? $(handsId) : null, $(listId)?.querySelector(`[data-seat="${seat}"]`)];
    const shown = places.find((place) => place?.getBoundingClientRect().width);
    return shown ? shown.getBoundingClientRect() : new DOMRect(innerWidth / 2 - 30, -90, 60, 90);
}

// "7 cards", or "1 card".
const cardCountText = (n) => n === 1 ? t("1 card") : t("{n} cards", { n });

// A TV's game screen is two panels of green felt, both as tall as the screen under the status bar: the players, a
// bubble each, in `players` at its start, and the game in `board` beside it. The bubbles take the largest font, up to
// TV_BUBBLE_MAX, at which they all fit their panel and no name is cut short.
const TV_BUBBLE_MAX = 20;
const TV_BUBBLE_MIN = 9;
// Below this size a long name is cut short rather than shrinking the bubbles further.
const TV_BUBBLE_NAMES_MIN = 14;

function setUpTvPanels(players, board) {
    $("game-screen").classList.add("tv-panels");
    players.classList.add("tv-players");
    board.classList.add("tv-board");
    const fit = () => {
        if (!players.clientHeight) return;
        const names = () => [...players.querySelectorAll(".seat-label, .seat-label-name")];
        for (let size = TV_BUBBLE_MAX; size >= TV_BUBBLE_MIN; size -= 0.5) {
            players.style.setProperty("--tv-bubble", `${size}px`);
            const tall = players.scrollHeight > players.clientHeight + 1;
            const cut = size > TV_BUBBLE_NAMES_MIN && names().some((name) => name.scrollWidth > name.clientWidth + 1);
            if (!tall && !cut) break;
        }
    };
    new MutationObserver(fit).observe(players, { childList: true, characterData: true, subtree: true });
    new ResizeObserver(fit).observe(players);
    // What the game's panel cannot hold, such as a round's results, shrinks until it can.
    let waiting = false;
    const fitBoard = () => {
        waiting = false;
        const zoom = (value) => [...board.children].forEach((child) => child.style.zoom = value === 1 ? "" : String(value));
        let value = 1;
        zoom(value);
        while (value > 0.5 && board.scrollHeight > board.clientHeight + 1) zoom(value -= 0.05);
    };
    // After the page has drawn and fitted its own parts.
    const refit = () => {
        if (waiting) return;
        waiting = true;
        requestAnimationFrame(fitBoard);
    };
    new MutationObserver(refit).observe(board, { childList: true, characterData: true, subtree: true, attributes: true, attributeFilter: ["hidden"] });
    new ResizeObserver(refit).observe(board);
}

// The panels of a game with score chips: the match facts, as the title, over the chips, and the game's `elements`.
function setUpTvScorePanels(...elements) {
    const facts = $("score-facts");
    const players = el("div", null, ...(facts ? [facts] : []), $("scores"));
    const board = el("div", null, ...elements);
    $("game-screen").prepend(players, board);
    setUpTvPanels(players, board);
}

// A player's bubble in the TV's players' panel of Final Card, Yaniv and Speed: the player and their tags, then the
// cards and the points.
function tvPlayerPill(state, view, player, { tags = [], cards, points = null, turn = false, faded = false }) {
    const stats = el("div", "tv-player-stats", el("span", null, cards));
    if (points !== null) stats.append(el("strong", null, points));
    const item = el("li", `tv-player${turn ? " turn" : ""}${faded ? " faded" : ""}`,
        el("div", "tv-player-name", seatLabel(state, player, view), ...tags), stats);
    item.dataset.seat = String(player);
    return item;
}

// The players' panel of Final Card, Yaniv and Spit, which have no table of the players on a TV: `title`, if the game has
// one, over the list the page fills with bubbles.
function setUpTvPillPanel(title, board) {
    title?.classList.add("tv-title");
    const players = el("div", null, ...(title ? [title] : []), Object.assign(el("ol", "tv-player-list"), { id: "tv-players" }));
    $("game-screen").prepend(players);
    setUpTvPanels(players, board);
}

// Each suit has its own color (see .card.hearts … in styles.css).
const SUIT_CLASSES = { "♥": "hearts", "♣": "clubs", "♦": "diamonds", "♠": "spades" };

// The suits as shapes in a 100 × 100 box, so they look the same on every device (as text, some show them as emoji).
const SUIT_SHAPES = {
    "♥": [["path", { d: "M50 92C22 70 4 52 4 31C4 15 16 5 30 5C40 5 47 11 50 19C53 11 60 5 70 5C84 5 96 15 96 31C96 52 78 70 50 92Z" }]],
    "♦": [["path", { d: "M50 3L88 50L50 97L12 50Z" }]],
    "♣": [["circle", { cx: 50, cy: 29, r: 21 }], ["circle", { cx: 27, cy: 60, r: 21 }], ["circle", { cx: 73, cy: 60, r: 21 }],
        ["circle", { cx: 50, cy: 52, r: 14 }], ["path", { d: "M46 52H54L62 96H38Z" }]],
    "♠": [["path", { d: "M50 3C34 28 6 42 6 64C6 78 17 86 29 86C37 86 44 82 47 75L40 97H60L53 75C56 82 63 86 71 86C83 86 94 78 94 64C94 42 66 28 50 3Z" }]],
};

// The ranks in the middle of a card as round script letters, slightly slanted, with curled ends and swashes (a looped
// A, a J with a bar on top, a Q with a long tail): the centre line of each letter in a 60 × 80 box, drawn as a thick
// road (a rim in the suit's color, black asphalt, a dashed yellow centre line).
const ROAD_RANKS = {
    A: "M-2 72C-2 77 4 78 6 72C16 50 28 26 40 6C40 30 42 52 46 70C48 76 52 76 54 72M6 52C8 44 18 42 26 45C34 48 40 46 48 42",
    2: "M20 24C13 26 9 19 14 13C20 5 35 3 43 8C52 14 50 28 40 38C30 48 16 58 5 72C18 66 30 76 42 72C48 70 52 66 55 62",
    3: "M12 20C10 12 18 6 28 5C42 3 52 12 46 24C42 32 34 35 27 36C41 36 52 45 48 58C44 72 27 78 15 74C6 71 5 63 11 62",
    4: "M40 76C42 56 44 30 48 6C34 22 18 40 6 54C22 52 40 52 57 50",
    5: "M56 6C46 8 36 8 27 8C24 18 21 27 18 36C34 28 52 34 50 52C48 70 29 78 15 74C6 71 5 63 11 62",
    6: "M50 12C46 4 34 2 24 12C14 24 10 44 12 60C14 74 30 78 40 68C50 58 46 42 34 40C24 38 16 46 14 54",
    7: "M8 18C6 10 13 6 20 9C31 12 45 10 58 6C46 22 35 40 29 56C25 66 25 72 27 76",
    8: "M32 38C18 33 17 14 29 8C41 2 54 11 47 23C41 33 27 40 19 50C11 61 18 76 32 74C47 72 50 50 32 38",
    9: "M48 24C48 10 32 4 22 14C14 24 18 38 30 38C40 38 46 30 48 24C48 42 42 62 30 72C22 78 12 76 10 68",
    10: "M7 24C13 20 19 14 23 6C19 30 14 54 10 76M46 6C36 6 30 28 28 44C26 62 30 76 38 76C46 76 52 58 54 40C56 22 54 6 46 6Z",
    J: "M14 14C24 4 42 12 58 4M44 8C42 32 38 54 30 68C24 78 10 78 6 70C4 64 10 60 16 62",
    Q: "M34 6C18 6 8 26 8 42C8 58 16 70 28 70C42 70 52 54 52 36C52 18 46 6 34 6ZM20 58C30 62 36 74 48 76C52 77 56 74 58 70",
    K: "M24 6C20 28 14 52 6 72C4 78 -2 77 -2 72M54 10C50 2 42 8 36 14C28 24 20 34 12 44C24 42 30 52 34 66C36 74 42 78 51 72",
    // More ranks: 0 and 1, S (Skip, a circle crossed out) and R (Reverse, two curved arrows).
    0: "M36 6C22 6 12 28 10 44C8 62 14 76 26 76C38 76 48 58 50 40C52 22 48 6 36 6Z",
    1: "M20 22C28 18 36 12 42 4C38 28 34 52 30 76",
    S: "M30 12C14 12 6 26 6 40C6 56 18 68 30 68C46 68 54 54 54 40C54 24 44 12 30 12ZM13 58L47 22",
    R: "M10 36C10 18 24 10 42 12M34 3L43 12L34 21M50 44C50 62 36 70 18 68M26 59L17 68L26 77",
    // A big plus sign, in straight lines.
    "+": "M4 40H56M30 12V68",
};

// Ranks drawn as a plus sign and a digit side by side, in a box 100 wide: Draw Two, and the middle of Wild Draw Four
// and of the +3 cards.
const WIDE_ROAD_RANKS = { "+2": 2, "+3": 3, "+4": 4 };
const PLUS_ROAD = "M4 40H30M17 27V53";

// The slash across a crossed-out +3, from bottom left to top right of the +3's box.
const CROSS_OUT = "M4 78L96 2";

// Middles drawn as roads in their own box, one road per part (classes part-1, part-2 …, so each can have its own rim
// color): a Star and a crown with three points topped with balls and a jewel in the middle, each in its own box.
const BOXED_ROADS = {
    STAR: {
        className: "card-road star",
        viewBox: "-8 -8 116 116",
        parts: ["M50 4L61 37L96 37L68 58L79 92L50 71L21 92L32 58L4 37L39 37Z"],
    },
    CROWN: {
        className: "card-road crown",
        viewBox: "-12 -14 124 100",
        parts: [
            "M14 66L6 24C16 34 24 40 30 40C36 32 44 20 50 8C56 20 64 32 70 40C76 40 84 34 94 24L86 66C66 71 34 71 14 66Z",
            "M0 14a4 4 0 1 0 8 0a4 4 0 1 0 -8 0M46 -2a4 4 0 1 0 8 0a4 4 0 1 0 -8 0M92 14a4 4 0 1 0 8 0a4 4 0 1 0 -8 0",
            "M47 50a3 3 0 1 0 6 0a3 3 0 1 0 -6 0",
        ],
    },
};

// How a rank shows in a card's corners: Skip and Reverse as symbols.
const RANK_LABELS = { S: "⊘", R: "⇄", STAR: "★" };

// The rank drawn as a script road (the Star or crown in BOXED_ROADS).
function roadRank(rank) {
    const boxed = BOXED_ROADS[rank];
    const digit = WIDE_ROAD_RANKS[rank];
    const parts = boxed ? boxed.parts.map((d) => [d, 0]) : digit ? [[PLUS_ROAD, 0], [ROAD_RANKS[digit], 40]] : [[ROAD_RANKS[rank], 0]];
    const className = boxed?.className ?? (digit ? "card-road wide" : "card-road");
    const viewBox = boxed?.viewBox ?? (digit ? "-6 -6 112 92" : "-9 -9 78 98");
    return svgElement("svg", { class: className, viewBox, "aria-hidden": "true" },
        ...["road-kerb", "road-rim", "road", "road-line"].flatMap((layer) =>
            parts.map(([d, dx], i) => svgElement("path", {
                class: boxed ? `${layer} part-${i + 1}` : layer, d, ...(dx ? { transform: `translate(${dx} 0)` } : {}),
            }))));
}

// An SVG element with its attributes and children.
function svgElement(tag, attributes, ...children) {
    const element = document.createElementNS("http://www.w3.org/2000/svg", tag);
    Object.entries(attributes).forEach(([name, value]) => element.setAttribute(name, value));
    element.append(...children);
    return element;
}

// A suit as a shape in the card's color (the suitless "★" of Poker Heist's Jack card as text).
function suitShape(suit, className) {
    const shapes = SUIT_SHAPES[suit];
    if (!shapes) {
        return el("span", className, suit);
    }
    return svgElement("svg", { class: className, viewBox: "0 0 100 100", "aria-hidden": "true" },
        ...shapes.map(([tag, attributes]) => svgElement(tag, attributes)));
}

// The middle of a card: a very large, faint silhouette of the suit, and the rank on it, drawn as a road.
function cardFace(rank, suit) {
    const face = el("span", "card-face");
    if (SUIT_SHAPES[suit]) {
        face.append(suitShape(suit, "card-silhouette"));
    }
    face.append(ROAD_RANKS[rank] || WIDE_ROAD_RANKS[rank] || BOXED_ROADS[rank] ? roadRank(rank) : el("span", "card-road-text", rank));
    return face;
}

// A faint octagon in the four suit colors, eight slices from the middle, as the silhouette of a joker.
function octagonSilhouette(colors = "Four") {
    const corner = (i) => {
        const angle = ((22.5 + 45 * i) * Math.PI) / 180;
        return `${(50 + 48 * Math.cos(angle)).toFixed(1)} ${(50 + 48 * Math.sin(angle)).toFixed(1)}`;
    };
    const palette = colors === "BlackRed" ? ["#d62828", "#1d1a17"] : ["#d62828", "#23913a", "#e5a400", "#1d5bd6"];
    return svgElement("svg", { class: "card-silhouette octagon", viewBox: "0 0 100 100", "aria-hidden": "true" },
        ...Array.from({ length: 8 }, (_, i) => svgElement("path", { d: `M50 50L${corner(i)}L${corner(i + 1)}Z`, fill: palette[i % palette.length] })));
}

// A joker-like card: the colorful octagon with `centre` on it, both centred (e.g. the GamesLane logo), and `word`
// written downwards in the top left and (upside down) bottom right corners, each character in a suit color in turn.
function jokerCard(card, word, centre, colors = "Four") {
    card.classList.add("joker");
    const characters = (className) => el("span", className, ...[...word].map((character) => el("span", null, character)));
    card.append(el("span", "card-face", octagonSilhouette(colors), centre), characters("joker-word"), characters("joker-word bottom"));
    return card;
}

function bkCardImagePath(face, colors) {
    if (face === "JOKER") return `/images/cards/bk/black_joker${colors === "Four" ? "_four" : ""}.svg`;
    const rank = face.slice(0, -1);
    const assetRank = ({ J: "jack", Q: "queen", K: "king", A: "ace" })[rank] ?? rank;
    const suit = ({ "♣": "clubs", "♦": "diamonds", "♥": "hearts", "♠": "spades" })[face.slice(-1)];
    if (!suit || !/^(?:[2-9]|10|jack|queen|king|ace)$/.test(assetRank)) {
        throw new Error(`Unknown card face: ${face}`);
    }
    const extension = ["jack", "queen", "king"].includes(assetRank) ? "png" : "svg";
    const variant = colors === "Four" && suit !== "hearts" ? "_four" : "";
    return `/images/cards/bk/${assetRank}_of_${suit}${variant}.${extension}`;
}

// What a tile shows for a card: its rank. Rummy can show J, Q, K and A as numbers.
const letterRank = (card) => card.slice(0, -1);
let tileRank = letterRank;

// A card as a tile: `rank` over its suit, in tile colors that stay apart next to each other whatever the user's card
// colors; a joker with the GamesLane logo; without text, a face-down tile.
function tileElement(text, rank, colors) {
    const tile = el("span", "card card-tile");
    tile.classList.toggle("two-color", colors === "BlackRed");
    if (!text) {
        tile.classList.add("empty");
        return tile;
    }
    tile.setAttribute("role", "img");
    if (text === "JOKER") {
        tile.setAttribute("aria-label", t("Joker"));
        tile.append(el("span", "joker-logo"));
        return tile;
    }
    const suit = text.slice(-1);
    tile.setAttribute("aria-label", rank + suit);
    tile.classList.add(SUIT_CLASSES[suit]);
    tile.append(el("span", "card-tile-rank", rank), suitShape(suit, "card-tile-suit"));
    return tile;
}

// A card such as "10♥", in `style` (by default the style of this page's game, see gameCards). Tiles: see tileElement, with
// `onTile` on the tile. GamesLane cards: rank and
// suit in bold letters in the top left and bottom right corners, and the suit's silhouette with the rank in the middle,
// all in the suit's color. "JOKER" is a joker. In the GamesLane style only, also "0♥" to "9♥", "S♥" (Skip),
// "R♥" (Reverse), "+2♥", "+♥" (a big plus sign) and "STAR♥" (a star in the middle and in the corners); "COLOR" is drawn
// like the joker, and "+4" (Wild Draw Four) like it with a road "+4" in the middle and "+4"
// across the corners; "+3" like +4, and "+3X" like +3 crossed out (a red slash across the middle, a yellow and a green
// slash through the corners); "STAR" (no suit) like the joker with a transparent star over its multicolor octagon;
// "CROWN" like the joker with a crown rimmed in gold in the middle and a gold ♛ in the corners. Without text, a
// face-down card.
function cardElement(text, style = gameCards(), colors = userSettings().cardColors ?? "Four", onTile = text && tileRank(text)) {
    if (style === "Tiles") return tileElement(text, onTile, colors);
    const card = el("span", "card");
    if (!text) {
        card.classList.add("empty");
        return card;
    }
    card.setAttribute("role", "img");
    card.setAttribute("aria-label", text === "JOKER" ? t("Joker")
        : text === "STAR" ? t("Transparent Star")
            : text.startsWith("STAR") ? t("Star") : text);
    if (style === "Classic") {
        const image = el("img", "bk-card-art");
        image.src = bkCardImagePath(text, colors);
        image.alt = "";
        image.draggable = false;
        card.classList.add("bk-card");
        card.append(image);
        return card;
    }
    card.classList.toggle("two-color", colors === "BlackRed");
    if (text === "JOKER" || text === "COLOR") {
        return jokerCard(card, text, el("span", "joker-logo"), colors);
    }
    if (text === "+4" || text === "+3" || text === "+3X") {
        const rank = text.slice(0, 2);
        const road = roadRank(rank);
        card.classList.add("plus-draw");
        if (text === "+3X") {
            card.classList.add("crossed");
            road.append(svgElement("path", { class: "cross-out-edge", d: CROSS_OUT }), svgElement("path", { class: "cross-out", d: CROSS_OUT }));
        }
        return jokerCard(card, rank, road);
    }
    if (text === "STAR") {
        card.classList.add("transparent-star");
        return jokerCard(card, "★", roadRank("STAR"));
    }
    if (text === "CROWN") {
        card.classList.add("crown");
        return jokerCard(card, "♛", roadRank(text));
    }
    const rank = text.slice(0, -1);
    const suit = text.slice(-1);
    if (SUIT_CLASSES[suit]) {
        card.classList.add(SUIT_CLASSES[suit]);
    }
    card.classList.toggle("star", rank === "STAR");
    const corner = (className) => el("span", className, el("span", "card-rank", RANK_LABELS[rank] ?? rank), suitShape(suit, "card-suit"));
    card.append(cardFace(rank, suit), corner("card-corner"), corner("card-corner bottom"));
    return card;
}

// A list item showing text, or other elements (e.g. from seatLabel).
function listItem(...content) {
    const item = document.createElement("li");
    item.append(...content);
    return item;
}

// A seat's name as shown on the game screen. An Away holder is marked "(away)"; any disconnected holder gets a spinner
// (see seatLabel).
function seatName(state, seat) {
    const info = state.seats[seat];
    if (!info) {
        return t("Empty seat");
    }
    return info.name + (info.status === "Away" ? ` ${t("(away)")}` : "");
}

// Messages one after the other: a full stop between them, none after the last.
function sentences(parts) {
    return parts.filter(Boolean).reduce((text, part) => (text ? `${text}${/[.!?…:]$/.test(text) ? " " : ". "}${part}` : part), "");
}

// A seat's title: its name with the chosen options (state.seatNames, e.g. "North"), otherwise "Seat 2".
function seatTitle(state, seat) {
    const name = state?.seatNames?.[seat];
    return name ? t(name) : t("Seat {n}", { n: seat + 1 });
}

// A small spinner for a seat whose holder is disconnected.
function reconnectingSpinner(label = t("Reconnecting…")) {
    const spinner = el("span", "seat-spinner");
    spinner.title = label;
    spinner.setAttribute("role", "img");
    spinner.setAttribute("aria-label", label);
    return spinner;
}

// "(you)" for screen readers, for what the page shows only by its look, such as the user's own name in bold.
function youText() {
    return el("span", "screen-reader-only", ` ${t("(you)")}`);
}

// A seat's icon and name, the user's own in bold, optionally after a prefix such as "X: ".
function seatLabel(state, seat, view, prefix = "") {
    const label = document.createElement("span");
    label.className = "seat-label";
    const info = state.seats[seat];
    label.append(prefix);
    if (info) {
        label.append(iconElement(info.icon));
    }
    label.append(el("span", "seat-label-name", seatName(state, seat)));
    if (info && view.isMe(seat)) {
        label.classList.add("mine");
        label.append(youText());
    }
    if (info && info.status !== "Present") {
        label.append(reconnectingSpinner(t(info.status === "Away" ? "Away" : "Reconnecting…")));
    }
    return label;
}

// The score row in the status bar (#scores), for games that keep a score: a chip per player with what comes before the
// name (e.g. a mark), the icon, the name, the score and any extra (e.g. a pip count), and the seat to act outlined; the
// match facts (e.g. "Round 3") go at the bottom of the game screen (#score-facts), above the game's options.
// Players: [{ seat, before, score, extra, acting }].
function showScores(state, view, facts, players) {
    const chip = (player) => {
        const item = el("li", "score-chip", player.before ?? "", seatLabel(state, player.seat, view),
            el("strong", "score-value", String(player.score)));
        if (player.extra) {
            item.append(el("span", "score-extra", player.extra));
        }
        item.classList.toggle("acting", Boolean(player.acting));
        return item;
    };
    $("scores").replaceChildren(...players.map(chip));
    const factsLine = $("score-facts");
    if (factsLine) {
        factsLine.textContent = facts.filter(Boolean).join(" · ");
        factsLine.hidden = !factsLine.textContent;
    }
    fitScores();
}

// The facts of a two-player match played game after game (Match on the server), for showScores: the round (game.round,
// called by `roundText`) unless the match is one game, and the wins that win it (game.target), if any.
function matchFacts(game, roundText = "Game {n}") {
    return [game.target === 1 ? null : t(roundText, { n: game.round }),
        game.target > 1 ? t(game.byPoints ? "First to {n} points" : "First to {n} wins", { n: game.target }) : null];
}

// When the players' names do not fit in full (the chips in a line take more than one line, or, in chips stacked as on a
// landscape screen, a name is cut short), every name is left out: the icons, marks and scores stay.
function fitScores() {
    const row = $("scores");
    if (!row) return;
    row.classList.remove("compact");
    // A TV's chips keep their names: its panel shrinks them instead.
    if (tvDisplay) return;
    const chips = [...row.children];
    const cut = [...row.querySelectorAll(".seat-label-name")].some((name) => name.scrollWidth > name.clientWidth);
    const lineEnd = chips[0] ? chips[0].offsetTop + chips[0].offsetHeight : 0;
    const style = getComputedStyle(row);
    const inLine = style.display.endsWith("flex") && !style.flexDirection.startsWith("column");
    const wraps = inLine && chips.some((chip) => chip.offsetTop >= lineEnd);
    if (cut || wraps) row.classList.add("compact");
}

addEventListener("resize", fitScores);

// A landscape screen (as in styles.css), where the score row is in the game screen, at the top of the screen's end side.
const landscapeScreen = matchMedia("(orientation: landscape)");

// On a short landscape screen (as in styles.css), such as a phone held sideways, the first of the user's hand panels
// (in the card games but Rummy, which fits its own cards on every screen, and Dominoes) fits on the screen, buttons
// included: the cards or tiles on the table and in the hands shrink together (--card-fit on the game screen, down to
// half their size) until it does.
const shortLandscapeScreen = matchMedia("(orientation: landscape) and (max-height: 500px)");

// The bottom of the room on the screen for the page's content: above the phone's home indicator (the body's bottom
// padding in styles.css).
function screenBottom() {
    return innerHeight - parseFloat(getComputedStyle(document.body).paddingBottom);
}

function fitHandPanel() {
    const screen = $("game-screen");
    if (!screen) return;
    screen.style.removeProperty("--card-fit");
    const panel = screen.querySelector(".rp-hand:not(.rummy-hand), .domino-hand");
    if (!shortLandscapeScreen.matches || screen.hidden || !panel) return;
    const fits = () => panel.getBoundingClientRect().bottom + scrollY <= screenBottom() - 4;
    if (fits()) return;
    let low = 0.5;
    let high = 1;
    while (high - low > 0.02) {
        const fit = (low + high) / 2;
        screen.style.setProperty("--card-fit", String(fit));
        if (fits()) low = fit; else high = fit;
    }
    screen.style.setProperty("--card-fit", String(low));
}

// What a page sizes to the screen (added with addFitter, e.g. the trick-taking games' table), run after every update
// and on resize, before fitHandPanel.
const fitters = [];

function addFitter(fit) {
    fitters.push(fit);
}

function fitGameScreen() {
    fitters.forEach((fit) => fit());
    fitHandPanel();
}

addEventListener("resize", () => requestAnimationFrame(fitGameScreen));

// The score row: in the status bar, or on a landscape screen, first in the game screen's element place (Tic-tac-toe,
// Backgammon and FiveDice), which gives the board or the dice their full size and the scores the room left.
function placeScores(place) {
    // A TV's scores stay in their panel (see setUpTvPanels).
    if (tvDisplay) return fitScores();
    const scores = $("scores");
    if (landscapeScreen.matches) {
        if (scores.parentElement !== place) place.prepend(scores);
    } else if (scores.parentElement !== $("status-bar")) {
        $("status-bar").append(scores);
    }
    fitScores();
}

// The session's chat, for everyone with the page open (players and watchers): 💬 in the session bar opens it, on the
// side of the page (the whole screen on phones). While it is closed, each message from someone else adds to the unread
// count on 💬, makes it flash, shows the message in a pop-up for a few seconds and plays a short sound. While it is
// open, new messages only appear in it (and the sound plays if the tab is hidden). The chat and the sound follow the
// user's settings (see userSettings), which the chat's Chat and Sound boxes change too: with the chat off, 💬 is hidden
// and nothing is shown or played. ⋯ on someone else's message calls report(message), to report it or block its sender. Browsers play sound only once the user has tapped or pressed a key on the page.
const CHAT_MAX_LENGTH = 300;

function startChat(sessionId, view, report) {
    const seenKey = `chatSeen:${sessionId}`;
    const messages = new Map();
    // The messages received while the page enters the session: the answer may have been made before them.
    let arrived = new Map();
    let seen = Number(sessionStorage.getItem(seenKey) ?? 0);
    let audio = null;
    let toastTimer = 0;

    const button = el("button", "session-menu-button chat-button", "💬");
    button.type = "button";
    button.hidden = true;
    button.setAttribute("aria-haspopup", "dialog");
    button.setAttribute("aria-expanded", "false");
    const badge = el("span", "chat-badge");
    badge.hidden = true;
    button.append(badge);

    const close = el("button", "chat-close", "✕");
    close.type = "button";
    close.title = t("Close the chat");
    close.setAttribute("aria-label", t("Close the chat"));
    // The chat's own errors: the page's float over the bottom of the chat, where the message is written.
    const error = el("p", "error chat-error");
    error.setAttribute("role", "alert");
    const setting = (key, text) => {
        const box = el("input");
        box.type = "checkbox";
        box.name = key;
        box.addEventListener("change", async () => {
            box.disabled = true;
            error.textContent = "";
            if (!(await saveSettings({ [key]: box.checked }))) {
                box.checked = !box.checked;
                error.textContent = t("Something went wrong");
            }
            box.disabled = false;
        });
        return el("label", "chat-setting", box, text);
    };
    const empty = el("p", "hint chat-empty", t("No messages yet. Say hello!"));
    const list = el("ol", "chat-messages");
    list.setAttribute("aria-live", "polite");
    const body = el("div", "chat-body", empty, list);
    const input = el("input");
    input.type = "text";
    input.maxLength = CHAT_MAX_LENGTH;
    input.autocomplete = "off";
    input.placeholder = t("Write a message…");
    input.setAttribute("aria-label", t("Write a message…"));
    const send = el("button", "small", t("Send"));
    send.type = "submit";
    const form = el("form", "chat-form", input, send);
    const panel = el("aside", "chat-panel",
        el("div", "chat-head", el("h2", null, t("Chat")), close),
        el("div", "chat-settings", setting("chat", t("Chat")), setting("sound", t("Sound"))),
        body,
        error,
        form);
    panel.hidden = true;
    panel.setAttribute("role", "dialog");
    panel.setAttribute("aria-label", t("Chat"));
    const toast = el("button", "chat-toast");
    toast.type = "button";
    toast.hidden = true;
    document.body.append(panel, toast);

    const isOpen = () => !panel.hidden;
    const chatOn = () => userSettings().chat;
    const soundOn = () => chatOn() && userSettings().sound;
    const fromOthers = (message) => message.playerId !== view.playerId;

    function updateBadge() {
        const unread = [...messages.values()].filter((m) => m.number > seen && fromOthers(m)).length;
        badge.textContent = unread > 99 ? "99+" : String(unread);
        badge.hidden = unread === 0 || !chatOn();
        const label = badge.hidden ? t("Open the chat") : t("Chat: {n} new messages", { n: unread });
        button.title = label;
        button.setAttribute("aria-label", label);
    }

    function markSeen() {
        seen = Math.max(seen, 0, ...messages.keys());
        sessionStorage.setItem(seenKey, String(seen));
        updateBadge();
    }

    function messageItem(message) {
        const time = new Date(message.time).toLocaleTimeString(language.locale, { hour: "2-digit", minute: "2-digit" });
        const item = el("li", fromOthers(message) ? "chat-message" : "chat-message mine",
            iconElement(message.icon, "chat-icon"),
            el("div", "chat-text",
                el("span", "chat-meta", el("strong", null, message.name), " ", el("time", null, time)),
                el("p", null, message.text)));
        if (fromOthers(message)) {
            const more = el("button", "chat-report", "⋯");
            more.type = "button";
            more.title = t("Report or block");
            more.setAttribute("aria-label", t("Report or block"));
            more.addEventListener("click", () => report(message));
            item.append(more);
        }
        return item;
    }

    function render() {
        const sorted = [...messages.values()].sort((a, b) => a.number - b.number);
        list.replaceChildren(...sorted.map(messageItem));
        empty.hidden = sorted.length > 0;
        body.scrollTop = body.scrollHeight;
    }

    // A short two-note chime, made in the browser so no sound file is needed.
    function chime() {
        if (!soundOn()) return;
        try {
            audio ??= new AudioContext();
            audio.resume().catch(() => {});
            const start = audio.currentTime;
            [880, 1320].forEach((frequency, i) => {
                const at = start + i * 0.12;
                const tone = audio.createOscillator();
                const volume = audio.createGain();
                tone.frequency.value = frequency;
                volume.gain.setValueAtTime(0.0001, at);
                volume.gain.exponentialRampToValueAtTime(0.2, at + 0.02);
                volume.gain.exponentialRampToValueAtTime(0.0001, at + 0.15);
                tone.connect(volume).connect(audio.destination);
                tone.start(at);
                tone.stop(at + 0.16);
            });
        } catch {
            // No sound on this browser.
        }
    }

    // Browsers allow sound only after the user has interacted with the page, so it is prepared on the first tap or key.
    const unlockSound = () => {
        try {
            audio ??= new AudioContext();
            audio.resume().catch(() => {});
        } catch {
            // No sound on this browser.
        }
    };
    document.addEventListener("pointerdown", unlockSound, { once: true });
    document.addEventListener("keydown", unlockSound, { once: true });

    function notify(message) {
        if (!chatOn()) return;
        button.classList.remove("flash");
        void button.offsetWidth;
        button.classList.add("flash");
        toast.replaceChildren(iconElement(message.icon, "chat-icon"),
            el("span", null, el("strong", null, message.name), `: ${message.text}`));
        toast.hidden = false;
        clearTimeout(toastTimer);
        toastTimer = setTimeout(() => { toast.hidden = true; }, 5000);
        chime();
    }

    function show(open) {
        panel.hidden = !open;
        button.setAttribute("aria-expanded", String(open));
        if (open) {
            toast.hidden = true;
            markSeen();
            body.scrollTop = body.scrollHeight;
            if (matchMedia("(hover: hover)").matches) input.focus();
        }
    }

    button.addEventListener("click", () => show(!isOpen()));
    close.addEventListener("click", () => show(false));
    toast.addEventListener("click", () => show(true));
    document.addEventListener("keydown", (event) => {
        if (event.key === "Escape" && isOpen()) show(false);
    });
    // A refused message stays, to be corrected; its error goes once it is.
    input.addEventListener("input", () => { error.textContent = ""; });
    form.addEventListener("submit", async (event) => {
        event.preventDefault();
        const text = input.value.trim();
        if (!text) return;
        send.disabled = true;
        error.textContent = "";
        try {
            await ready;
            await connection.invoke("SendChatMessage", sessionId, text);
            input.value = "";
        } catch (err) {
            error.textContent = errorText(err);
        } finally {
            send.disabled = false;
            input.focus();
        }
    });

    // Public games have no chat (the server refuses it); available stays false until the session's state is known.
    let available = false;

    // With the chat off, or in a public game, 💬 and the chat are hidden. The boxes in the chat show the current settings.
    function applySettings() {
        const { chat, sound } = userSettings();
        panel.querySelector('[name="chat"]').checked = chat;
        panel.querySelector('[name="sound"]').checked = sound;
        button.hidden = !chat || !available;
        if (button.hidden) {
            show(false);
            toast.hidden = true;
        }
        updateBadge();
    }
    addEventListener(SETTINGS_EVENT, applySettings);
    accountReady.then(applySettings);

    return {
        button,
        // Whether the session has a chat: private games only.
        setAvailable(on) {
            if (available === on) return;
            available = on;
            applySettings();
        },
        // The page starts to enter the session (see load).
        entering() {
            arrived = new Map();
        },
        // The messages from entering the session (again, after reconnecting): no notifications, only the unread count. Those
        // that arrived meanwhile are kept, except from the blocked players.
        load(history, blocked) {
            messages.clear();
            toast.hidden = true;
            history.forEach((m) => messages.set(m.number, m));
            [...arrived.values()].filter((m) => !blocked.has(m.playerId)).forEach((m) => messages.set(m.number, m));
            render();
            if (isOpen()) markSeen(); else updateBadge();
        },
        // Those who wrote the messages shown: { playerId, name, icon }.
        get authors() {
            return [...messages.values()].filter(fromOthers).map(({ playerId, name, icon }) => ({ playerId, name, icon }));
        },
        // Messages an admin removed, or this user reported.
        remove(numbers) {
            numbers.forEach((number) => {
                messages.delete(number);
                arrived.delete(number);
            });
            toast.hidden = true;
            render();
            updateBadge();
        },
        receive(message) {
            if (messages.has(message.number)) return;
            messages.set(message.number, message);
            arrived.set(message.number, message);
            render();
            if (isOpen()) {
                markSeen();
                if (document.hidden && fromOthers(message)) chime();
            } else {
                updateBadge();
                if (fromOthers(message)) notify(message);
            }
        },
    };
}

// A set option's value lists the choices turned off, separated by commas.
const turnedOff = (value) => (value ?? "").split(",").filter(Boolean);
// Whether two sets of chosen values are the same, whatever the order of the choices turned off in a set.
const sameOptions = (options, a, b) => options.every(({ key }) => turnedOff(a[key]).sort().join() === turnedOff(b[key]).sort().join());
// Whether an option applies, given the chosen values and all the options (e.g. card options only in Advanced mode): the
// option it depends on has one of its values and applies too.
const applies = (option, values, options) => !option.shownWhen
    || (option.shownWhen.values.includes(values[option.shownWhen.key])
        && applies(options.find((o) => o.key === option.shownWhen.key) ?? {}, values, options));

// A session's chosen options, one text per option that applies, e.g. ["Mode: Advanced", "Challenge cards: 5 of 6"].
function optionLines(state) {
    return state.optionList
        .filter((option) => applies(option, state.options, state.optionList))
        .map((option) => {
            const label = optionText(option.label, option, state.options);
            if (option.kind === "Set") {
                const on = option.choices.length - turnedOff(state.options[option.key]).length;
                return `${label}: ${on === option.choices.length ? t("all") : t("{on} of {total}", { on, total: option.choices.length })}`;
            }
            return `${label}: ${optionText(option.choices.find((c) => c.value === state.options[option.key])?.label, option, state.options) ?? ""}`;
        });
}

// The text of an option (its name, a choice or a hint) in the chosen language. A game can word its options by the chosen
// values, as Rummy does with tiles.
let optionText = (text, option, values) => translateServerText(text);

// The chosen options as "Game options:" and a bulleted list, one option per line, aligned to the start (shown on the
// session lobby's options button, and during a game in #game-options, see startSessionPage), then `more` lines. Nothing
// without any line.
function optionsList(state, ...more) {
    const lines = [...optionLines(state), ...more];
    if (lines.length === 0) {
        return [];
    }
    return [el("strong", "options-title", t("Game options:")), el("ul", "options-lines", ...lines.map((line) => el("li", null, line)))];
}

/**
 * Runs a session page. The page URL is <page>?session=CODE. Anyone can watch; logged-in users can take seats.
 * While the session is in its lobby, the shared session lobby (#session-lobby) is shown; while a game is being
 * played, the game screen (#game-screen) is shown and render(game, state, view) is called on every update.
 * view.mySeats lists the seats this tab's user holds; view.isMe(seat) tells whether they hold a seat.
 * view.private is this user's private game information (e.g. their cards), for games that have it, or null.
 * The session bar shows "Watching" to an observer. While a game is on, the status bar under it shows #status; while the
 * game waits for disconnected players, its players see a "Waiting for …" pop-up (see updateWaiting), and a user watching
 * it without a seat is offered their seats as soon as there are any (see updateSeatOffer), each with its name from
 * seatRole(seat, state) (by default its name in state.seatNames, such as "North", or "Seat 2").
 * view.changed(name, value) tells a page whether something it shows with a sound or an animation (e.g. the cards on
 * the pile) changed since the last update: never on the first update when the page opens during a game, but always on
 * the first one after the lobby (the start of a game). When the status bar turns gold for the user, a short chime
 * plays: softer and lower if the page sets view.turnSound to "soft" (the two-player board games, whose every move has
 * its own sound), none if it sets it to false (it plays its own).
 */
function startSessionPage(gameType, render, seatRole = (seat, state) => seatTitle(state, seat)) {
    const sessionId = (params.get("session") ?? "").toUpperCase();
    let lastState = null;
    const seen = new Map();
    let afterLobby = false;
    let wasActing = null;

    const view = {
        sessionId,
        playerId: null,
        private: null,
        mySeats: [],
        turnSound: true,
        get isPlayer() { return this.mySeats.length > 0; },
        isMe(seat) { return this.mySeats.includes(seat); },
        refresh() { if (lastState) update(lastState); },
        changed(name, value) {
            const now = JSON.stringify(value);
            const before = seen.has(name) ? seen.get(name) : afterLobby ? undefined : now;
            seen.set(name, now);
            return before !== now;
        },
    };

    if (!sessionId) {
        location.replace("/");
        return view;
    }

    // Cards are drawn in the user's card style, known only once the user is.
    addEventListener(SETTINGS_EVENT, () => view.refresh());

    const joinUrl = `${location.origin}/join/${sessionId}`;
    $("session-code").textContent = sessionId;

    const act = (method, ...args) => call(method, sessionId, ...args).catch(() => {});

    // The one empty seat shown in the lobby: the next available one, or -1 if there is none (state.maxSeats is the number
    // of seats the chosen options allow).
    const nextSeat = (state) => state.seats.slice(0, state.maxSeats).findIndex((s) => !s);

    const holderName = (state, seat) => state.seats[seat]?.name ?? t("Empty seat");

    // The game's moments (see showMoments): those already there when the page opens during a game are not shown.
    const seenMoments = new Set();
    let momentsPrimed = false;

    function noticeMoments(state) {
        const fresh = state.moments.filter((moment) => !seenMoments.has(`${state.gameNumber}:${moment.key}`));
        fresh.forEach((moment) => seenMoments.add(`${state.gameNumber}:${moment.key}`));
        if (momentsPrimed) showMoments(state, view, fresh);
        momentsPrimed = true;
    }

    // The results (see resultTitle) once the game has a result, in one of two places, so their buttons are on the screen
    // once: the results screen over the game screen, or, after See the board, the results bar along the bottom of the
    // screen, which leaves the game as it ended in view, until Results opens the results screen again. Both have Play
    // again and Back to the lobby for players once the game is over, or Next round in a game that goes on game after game
    // (Rich Man, Poor Man). The results screen celebrates once per result in this tab, and not for a result already there
    // when the page opens. Once a game is over, guests also see the sign-up card under its buttons (counted once per
    // result in this tab, see reportSignUpCard): "Create a free account" shows the results bar and opens the profile at
    // creating an account, and the bar stays after the page reloads with the new account (COLLAPSED_RESULT_KEY). A TV
    // shows the results screen without the bar or any buttons.
    const results = el("dialog", "dialog results-dialog");
    const resultsBar = el("div", "results-bar");
    resultsBar.hidden = true;
    document.body.append(results, resultsBar);
    const COLLAPSED_RESULT_KEY = "collapsedResult";
    let collapsedResult = sessionStorage.getItem(COLLAPSED_RESULT_KEY);
    sessionStorage.removeItem(COLLAPSED_RESULT_KEY);
    let resultsOpened = false;
    let resultsState = null;

    // The page keeps room for the results bar under the game (the body's bottom padding, which fitHandPanel reads).
    function showResultsBar(shown) {
        resultsBar.hidden = !shown;
        document.body.classList.toggle("has-results-bar", shown);
        document.body.style.setProperty("--results-bar-height", shown ? `${resultsBar.offsetHeight}px` : "0px");
        fitGameScreen();
    }
    new ResizeObserver(() => {
        if (!resultsBar.hidden) document.body.style.setProperty("--results-bar-height", `${resultsBar.offsetHeight}px`);
    }).observe(resultsBar);

    function updateResults(state) {
        const opening = !resultsOpened;
        resultsOpened = true;
        resultsState = state;
        const key = state.result ? `${sessionId}:${state.gameNumber}:${JSON.stringify(state.result)}` : null;
        if (!key) {
            if (results.open) results.close();
            if (!resultsBar.hidden) showResultsBar(false);
            return;
        }
        const { title, effect } = resultTitle(state, view, state.result);
        const button = (text, className, onClick, arrow = "") => {
            const b = el("button", className, t(text) + arrow);
            b.type = "button";
            b.addEventListener("click", onClick);
            return b;
        };
        const collapse = () => {
            collapsedResult = key;
            results.close();
            updateResults(resultsState);
        };
        const playerActions = () => (view.isPlayer && state.phase === "Over"
            ? [button("Play again", "", () => act("NewGame", state.gameNumber)), button("Back to the lobby", "secondary", () => act("ReturnToLobby"))]
            : view.isPlayer && state.phase === "Playing"
                ? [button("Next round", "", () => act("NextRound", state.game.gameNumber))]
                : []);

        if (key === collapsedResult && !tvDisplay) {
            if (results.open) results.close();
            resultsBar.replaceChildren(
                el("strong", "results-bar-title", title),
                el("div", "results-bar-actions", ...playerActions(), button("Results", "secondary", () => {
                    collapsedResult = null;
                    updateResults(resultsState);
                }, " ▴")));
            showResultsBar(true);
            return;
        }
        if (!resultsBar.hidden) showResultsBar(false);
        const actions = [...playerActions(), ...(tvDisplay ? [] : [button("See the board", "secondary", collapse, " ▾")])];
        const stored = `result:${key}`;
        const showSignUpCard = !tvDisplay && state.phase === "Over" && account?.kind === "Guest";
        if (showSignUpCard && !sessionStorage.getItem(stored)) reportSignUpCard("Shown");
        const signUpCard = showSignUpCard ? el("section", "signup-card",
            el("h3", "signup-card-title", t("Make GamesLane yours")),
            el("ul", "signup-card-benefits",
                el("li", null, t("Start your own games")),
                el("li", null, t("Set and save game options")),
                el("li", null, t("Show favorite games first")),
                el("li", null, t("Save games to finish later")),
                el("li", null, t("Watch your games on a TV")),
                el("li", null, t("Use one profile on every device"))),
            el("div", "actions signup-card-actions",
                button("Create a free account", "small", () => {
                    sessionStorage.setItem(COLLAPSED_RESULT_KEY, key);
                    sessionStorage.setItem(SIGN_UP_CARD_TAPPED_KEY, "1");
                    reportSignUpCard("Tapped");
                    collapse();
                    openProfileDialog({ signUp: true });
                })),
            el("p", "hint", t("No email needed"))) : null;
        results.replaceChildren(
            el("h2", "results-title", title),
            ...(state.result.places.length > 0 ? [el("ol", "result-lines", ...state.result.places.map((place) => resultLine(state, view, place)))] : []),
            ...(actions.length > 0 ? [el("div", "actions results-actions", ...actions)] : []),
            ...(signUpCard ? [signUpCard] : []));
        if (!results.open) results.showModal();
        if (!sessionStorage.getItem(stored)) {
            sessionStorage.setItem(stored, "1");
            if (!opening) celebrateResult(effect, results);
        }
    }
    // Esc collapses the results screen into the bar.
    results.addEventListener("cancel", (event) => {
        event.preventDefault();
        if (!tvDisplay) results.querySelector(".results-actions button:last-child")?.click();
    });

    // While the game waits for disconnected players (state.waitingSeats), its players see a pop-up "Waiting for …" with
    // Skip player where the game can skip them (state.canSkipWaiting), otherwise End game and Leave game. It closes by
    // itself once the game no longer waits, e.g. when the player comes back.
    const waiting = el("dialog", "dialog waiting-dialog");
    waiting.addEventListener("cancel", (event) => event.preventDefault());
    document.body.append(waiting);
    const leaveLink = document.querySelector("[data-leave]");

    function updateWaiting(state) {
        const seats = state.phase === "Playing" && view.isPlayer ? state.waitingSeats : [];
        if (seats.length === 0) {
            if (waiting.open) waiting.close();
            return;
        }
        const button = el("button", state.canSkipWaiting ? "" : "danger", t(state.canSkipWaiting ? "Skip player" : "End game"));
        button.type = "button";
        button.addEventListener("click", () => {
            if (state.canSkipWaiting) {
                act("SkipPlayer", seats[0]);
            } else if (confirm(t("End the game? Its progress is lost, and everyone goes back to the lobby"))) {
                act("EndGame");
            }
        });
        const actions = [button];
        if (!state.canSkipWaiting && leaveLink) {
            const leave = el("button", "secondary", t("Exit to main lobby"));
            leave.type = "button";
            leave.addEventListener("click", () => openLeaveDialog(leaveLink));
            actions.push(leave);
        }
        waiting.replaceChildren(
            el("h2", null, t("Waiting for {name}", { name: seats.map((seat) => holderName(state, seat)).join(", ") }),
                reconnectingSpinner(t("Away"))),
            el("p", "hint", t(state.canSkipWaiting
                ? "This player is disconnected. Wait for them to come back, or skip their turn"
                : "This player is disconnected. Wait for them to come back, or end the game")),
            el("div", "actions center", ...actions));
        if (!waiting.open) waiting.showModal();
    }

    // A user watching a game without a seat is offered the disconnected players' seats as soon as there are any
    // (state.seatOffers): they take one, or choose Watch, until they open the game or reconnect again. A seat taken by
    // someone else, or whose player comes back, leaves the list; with none left, the offer closes.
    let declined = false;
    const offer = el("dialog", "dialog seat-offer");
    offer.addEventListener("cancel", (event) => {
        event.preventDefault();
        declineSeatOffer();
    });
    document.body.append(offer);

    function declineSeatOffer() {
        declined = true;
        if (offer.open) offer.close();
        call("DeclineSeatOffer", sessionId).catch(() => {});
    }

    function updateSeatOffer(state) {
        const offered = Boolean(view.playerId) && (state.seatOffers ?? []).includes(view.playerId);
        if (!offered) declined = false;
        const seats = offered && !declined && state.phase === "Playing" && !view.isPlayer ? state.absentSeats : [];
        if (seats.length === 0) {
            if (offer.open) offer.close();
            return;
        }
        const watch = el("button", "secondary", t("Watch"));
        watch.type = "button";
        watch.addEventListener("click", declineSeatOffer);
        offer.replaceChildren(
            el("h2", null, t("Join this game?")),
            el("p", "hint", t("These players are disconnected. Take one of their seats to play on in their place, or watch the game")),
            el("ul", "seat-offer-list", ...seats.map((seat) => {
                const take = el("button", "small", t("Take this seat"));
                take.type = "button";
                take.addEventListener("click", () => act("TakeOfferedSeat", seat));
                const info = state.seats[seat];
                return el("li", null, iconElement(info?.icon ?? "+"),
                    el("span", "seat-offer-name", `${seatRole(seat, state)} · ${holderName(state, seat)}`), take);
            })),
            el("div", "actions center", watch));
        if (!offer.open) offer.showModal();
    }

    // The session bar's menu (☰): how many players are seated and how many watch, during a game, Your cards, for players, Fast play, Leave my seat and (during
    // a game) End game for everyone, for saved users in a private game, Save game (or Remove from saved games), Report or
    // block a player when there are others, and Send feedback when the server can post comments.
    const menuButton = el("button", "session-menu-button", "☰");
    menuButton.type = "button";
    menuButton.title = t("Game menu");
    menuButton.setAttribute("aria-label", t("Game menu"));
    menuButton.setAttribute("aria-haspopup", "true");
    menuButton.setAttribute("aria-expanded", "false");
    const menuAction = (text, className) => {
        const button = el("button", `session-menu-action ${className}`, text);
        button.type = "button";
        button.hidden = true;
        return button;
    };
    const playerCount = el("span");
    const observerCount = el("span");
    const standUp = menuAction(t("Leave my seat (watch)"), "secondary");
    const endGame = menuAction(t("End game for everyone"), "danger");
    const yourCards = menuAction(t("Your cards"), "secondary");
    yourCards.addEventListener("click", () => {
        showMenu(false);
        openGameCardsDialog();
    });
    const fastPlaySwitch = el("input");
    fastPlaySwitch.type = "checkbox";
    fastPlaySwitch.setAttribute("role", "switch");
    const fastPlay = el("label", "switch", el("span", "", t("Fast play"),
        el("small", "hint", t("A tap moves a checker at once, by the outlined die. Tap the dice to switch"))), fastPlaySwitch);
    fastPlay.hidden = true;
    fastPlaySwitch.addEventListener("change", async () => {
        fastPlaySwitch.disabled = true;
        const saved = await saveSettings({ fastPlay: fastPlaySwitch.checked });
        fastPlaySwitch.disabled = false;
        fastPlaySwitch.checked = Boolean(userSettings().fastPlay);
        showError(saved ? "" : t("Something went wrong"));
    });
    const feedback = menuAction(t("Send feedback"), "secondary");
    accountReady.then(() => { feedback.hidden = !account.feedback; });
    // Whether this game is in the user's Saved games, or null until known (and for guests).
    let savedGame = null;
    const saveGame = menuAction(t("Save game"), "secondary");
    const updateSaveGame = () => {
        saveGame.hidden = savedGame === null || !lastState || lastState.isPublic;
        saveGame.textContent = t(savedGame ? "Remove from saved games" : "Save game");
    };
    saveGame.addEventListener("click", async () => {
        showMenu(false);
        try {
            await call(savedGame ? "RemoveSavedGame" : "SaveGame", sessionId);
            savedGame = !savedGame;
        } catch {
            // call shows the error, e.g. that the saved games limit is reached.
        }
        updateSaveGame();
    });
    feedback.addEventListener("click", () => {
        showMenu(false);
        openFeedbackDialog();
    });
    const reportPlayer = menuAction(t("Report or block a player"), "secondary");
    reportPlayer.addEventListener("click", () => {
        showMenu(false);
        openPlayersDialog();
    });
    const menu = el("div", "session-menu",
        el("div", "session-menu-row", playerCount, observerCount),
        el("div", "session-menu-actions", yourCards, fastPlay, standUp, endGame, saveGame, reportPlayer, feedback));
    menu.hidden = true;
    menu.setAttribute("role", "menu");
    const showMenu = (open) => {
        menu.hidden = !open;
        menuButton.setAttribute("aria-expanded", String(open));
    };
    menuButton.addEventListener("click", () => showMenu(menu.hidden));
    document.addEventListener("click", (event) => {
        if (!menu.contains(event.target) && event.target !== menuButton) showMenu(false);
    });
    document.addEventListener("keydown", (event) => {
        if (event.key === "Escape") showMenu(false);
    });
    const showInvite = tvDisplay ? null : setUpLobby(sessionId, joinUrl);
    // In the lobby, the GamesLane name is in the session bar in the code's place, as the code is in the invite.
    const sessionLogo = Object.assign(el("img", "session-logo"), { src: "images/name.png", alt: "GamesLane", hidden: true });
    $("session-code").closest(".code").after(sessionLogo, menuButton);
    $("session-info").closest(".session-bar").append(menu);
    const chat = startChat(sessionId, view, (message) => reportOrBlock(message, message));
    menuButton.before(chat.button);

    // The players this user blocked, by player ID: the server leaves out their chat messages, and the page shows them
    // without their name and icon, wherever the state has them.
    const blockedPlayers = new Set();

    function hideBlocked(state) {
        const people = [...state.seats, ...(state.game?.joinRequests ?? [])];
        // The notice is about a player who left, who no longer has a seat.
        if (state.notice && blockedPlayers.has(state.noticePlayerId)) state.notice = `${t("Blocked player")} left the game`;
        for (const person of people.filter((p) => p && blockedPlayers.has(p.playerId))) {
            person.name = t("Blocked player");
            person.icon = "🚫";
        }
        return state;
    }

    // The others this user can report or block: those seated or asking to join, and those who wrote in the chat.
    function otherPlayers() {
        const people = [...(lastState?.seats ?? []), ...(lastState?.game?.joinRequests ?? []), ...chat.authors]
            .filter((p) => p && p.playerId !== view.playerId && !blockedPlayers.has(p.playerId));
        return [...new Map(people.map((p) => [p.playerId, p])).values()];
    }

    function reportOrBlock(player, message = null) {
        openReportDialog(sessionId, player, message, (blocked) => {
            if (message) chat.remove([message.number]);
            // Entering again gets the game without the blocked player's messages.
            if (blocked) {
                blockedPlayers.add(player.playerId);
                enter();
            }
        });
    }

    function openPlayersDialog() {
        const dialog = createDialog(`
            <h2 tabindex="-1" autofocus>${t("Report or block a player")}</h2>
            <ul class="blocked-list"></ul>
            <div class="actions center"><button type="button" class="secondary" data-close>${t("Cancel")}</button></div>`);
        dialog.querySelector("ul").append(...otherPlayers().map((player) => {
            const choose = smallButton(t("Report or block"), () => {
                dialog.close();
                reportOrBlock(player);
            });
            return el("li", null, iconElement(player.icon), el("span", "blocked-name", player.name), choose);
        }));
        dialog.addEventListener("close", () => dialog.remove());
        dialog.showModal();
    }

    // On a phone turned sideways, the top bar and the session bar are hidden to leave room for the game (see .masthead in
    // styles.css); a small tab under the top of the page shows them, and hides them again.
    const masthead = document.querySelector(".masthead");
    const mastheadToggle = el("button", "masthead-toggle");
    mastheadToggle.type = "button";
    const showMasthead = (shown) => {
        masthead.classList.toggle("expanded", shown);
        mastheadToggle.textContent = shown ? "▴" : "▾";
        mastheadToggle.title = shown ? t("Hide the top bars") : t("Show the top bars");
        mastheadToggle.setAttribute("aria-label", mastheadToggle.title);
        mastheadToggle.setAttribute("aria-expanded", String(shown));
        fitHomeLink();
        fitSessionInfo();
    };
    mastheadToggle.addEventListener("click", () => showMasthead(!masthead.classList.contains("expanded")));
    masthead.append(mastheadToggle);
    showMasthead(false);

    // The session bar's "👁 Watching", for a user without a seat, and in its menu, how many players are seated and how many
    // connections watch.
    function updateSessionInfo(state) {
        $("session-info").replaceChildren(...(view.isPlayer ? [] : [el("span", "session-fact", `👁 ${t("Watching")}`)]));
        fitSessionInfo();
        playerCount.textContent = t("Players: {count}", { count: state.seats.filter(Boolean).length });
        observerCount.textContent = t("Observers: {count}", { count: state.observerCount });
    }

    // Keep the game name in full when possible: leave out "Watching" first, then on a non-TV page the key, or in the lobby
    // the GamesLane name. On a TV, shrink the name and the code together, down to half their size.
    function fitSessionInfo() {
        const info = $("session-info");
        const name = info.closest(".session-bar").querySelector(".session-name");
        const key = $("session-code").closest(".code").querySelector("span");
        info.style.display = "";
        key.style.display = "";
        sessionLogo.style.display = "";
        if (name.scrollWidth > name.clientWidth) info.style.display = "none";
        if (!tvDisplay && name.scrollWidth > name.clientWidth) key.style.display = sessionLogo.style.display = "none";
        if (tvDisplay) fitTvTitle(name, [name, key, $("session-code")]);
    }
    addEventListener("resize", fitSessionInfo);
    // On a TV the room for the name also changes when the bar appears after the lobby and when the QR code loads.
    if (tvDisplay) {
        const resized = new ResizeObserver(fitSessionInfo);
        resized.observe(document.querySelector(".session-bar"));
        resized.observe($("session-code").closest(".code"));
    }

    function fitTvTitle(name, texts) {
        const resize = (size) => texts.forEach((text) => text.style.fontSize = size);
        resize("");
        const full = parseFloat(getComputedStyle(name).fontSize);
        for (let size = full - 1; size >= full / 2 && name.scrollWidth > name.clientWidth; size--) {
            resize(`${size}px`);
        }
    }

    // A seat tile: a big icon, the name, and a note such as "Seat 2 · You" (or the seat's name, such as "North"). The
    // user's own seat is a button to leave it; an empty seat is a button to sit there (the server gives the next available
    // seat, which is this one, or with named seats this very seat). A user already seated is asked first, as they then
    // hold one more seat; with named seats, a user holding one seat can instead move to the empty seat. In a public game,
    // leaving a seat leaves the game, and no empty seat is shown: players join from the main screen, which the lobby's
    // status says it waits for.
    const namedSeats = (state) => !state.isPublic && state.seatNames.length > 0;

    function takeSeat(state, seat) {
        if (view.mySeats.length > 0 && !confirm(t("You already have a seat. Take this seat too, to play for one more player on this device?"))) {
            return;
        }
        if (namedSeats(state)) {
            act("ChooseSeat", seat);
        } else {
            act("TakeSeat");
        }
    }

    function seatActions(state, seat) {
        if (tvDisplay) return [];
        const info = state.seats[seat];
        if (view.isMe(seat)) {
            return [state.isPublic ? { text: t("Exit to main lobby"), run: leaveGame } : { text: t("Leave seat"), run: () => act("LeaveSeat", seat) }];
        }
        if (info || state.isPublic) {
            return [];
        }
        if (namedSeats(state) && view.mySeats.length === 1) {
            return [{ text: t("Move here"), run: () => act("MoveSeat", view.mySeats[0], seat) },
                { text: t("Sit here too"), run: () => takeSeat(state, seat), secondary: true }];
        }
        return [{ text: t("Sit here"), run: () => takeSeat(state, seat) }];
    }

    function seatItem(state, seat) {
        const info = state.seats[seat];
        const actions = seatActions(state, seat);
        const action = actions.length === 1 ? actions[0] : null;

        const tile = document.createElement(action ? "button" : "div");
        tile.className = "seat";
        tile.classList.toggle("empty", !info);
        tile.classList.toggle("mine", view.isMe(seat));
        tile.classList.toggle("away", Boolean(info && info.status !== "Present"));

        const avatar = iconElement(info ? info.icon : tvDisplay ? "" : "+", "seat-avatar");
        const name = document.createElement("span");
        name.className = "seat-name";
        name.textContent = info ? info.name : t("Empty seat");
        const note = document.createElement("span");
        note.className = "seat-note";
        note.textContent = [seatTitle(state, seat),
            state.isPublic && info && info.playerId === state.hostPlayerId && t("Creator"), info?.status === "Away" && t("Away"),
            info?.status === "Reconnecting" && t("Reconnecting…")]
            .filter(Boolean)
            .join(" · ");
        if (info?.status === "Reconnecting") {
            note.append(reconnectingSpinner());
        }
        tile.append(avatar, name, ...(view.isMe(seat) ? [youText()] : []), note);

        if (action) {
            tile.type = "button";
            const label = document.createElement("span");
            label.className = "seat-action";
            label.textContent = action.text;
            tile.append(label);
            tile.addEventListener("click", action.run);
        } else if (actions.length > 1) {
            tile.append(el("span", "seat-actions", ...actions.map((choice) => {
                const button = el("button", `seat-action${choice.secondary ? " secondary" : ""}`, choice.text);
                button.type = "button";
                button.addEventListener("click", choice.run);
                return button;
            })));
        }

        const item = document.createElement("li");
        item.append(tile);
        return item;
    }

    // Saved users in the session choose the options for the next game; in a public game, only its creator (others only
    // see them). Guests only see them, with a button that opens creating an account. The server saves a user's changes in
    // a game they created, and games they create start with them. In someone else's game, or applied without a change,
    // the options replace the user's saved ones only if they agree.
    // Under them, everyone chooses their own cards, which are not an option of the game (see fillGameCards).
    function openOptionsDialog() {
        const state = lastState;
        const creatorOnly = state.isPublic && !isHost(state);
        const isGuest = account?.kind === "Guest";
        const canChange = !creatorOnly && !isGuest;
        const hasSaved = account?.signedIn && !isGuest;
        const dialog = createDialog(`
            <form>
                <h2 tabindex="-1" autofocus>${t("Game options")}</h2>
                <fieldset class="option-list"></fieldset>
                <p class="hint" data-note role="status"></p>
                <div class="actions" ${!creatorOnly && isGuest ? "" : "hidden"}>
                    <button type="button" class="secondary small" data-sign-up>${t("Log in or create account")}</button>
                </div>
                <div class="own-cards" hidden><div class="option"></div><p class="hint">${t("Only you see this choice")}</p></div>
                <p class="error" role="alert"></p>
                <div class="actions"><button type="submit">${t("Apply")}</button><button type="button" class="secondary" data-close>${t("Cancel")}</button></div>
            </form>`);
        const form = dialog.querySelector("form");
        const note = form.querySelector("[data-note]");
        const error = form.querySelector(".error");
        form.querySelector(".option-list").disabled = !canChange;
        form.querySelector('[type="submit"]').hidden = !canChange && !choosesCards();
        const ownCards = form.querySelector(".own-cards");
        ownCards.hidden = !choosesCards();
        if (choosesCards()) fillGameCards(ownCards.querySelector(".option"), t("Your cards"));
        const chosenCards = () => ownCards.querySelector("select")?.value;
        const openedCards = chosenCards();
        if (creatorOnly) {
            note.textContent = t("The game's creator chooses the options");
        } else if (isGuest) {
            note.textContent = t("Log in or create an account to change the options");
            form.querySelector("[data-sign-up]").addEventListener("click", () => {
                dialog.close();
                openProfileDialog({ signUp: true });
            });
        }

        // One question per option. A choice is a list showing only the chosen answer, with that answer's hint under it.
        // A set shows how many of its choices are on, and opens to their tick boxes; a choice with a picture (e.g. a
        // card) shows it before the text, its box hidden behind the picture.
        form.querySelector(".option-list").replaceChildren(...state.optionList.map((option) => {
            const question = translateServerText(option.label);
            if (option.kind !== "Set") {
                const select = Object.assign(document.createElement("select"), { name: option.key });
                select.append(...option.choices.map((choice) => Object.assign(document.createElement("option"), {
                    value: choice.value, textContent: translateServerText(choice.label),
                })));
                const label = el("label", "option-question", el("span", "option-label", question), select);
                const item = el("div", "option", label, el("small", "option-hint"));
                item.dataset.key = option.key;
                return item;
            }
            const details = el("details", "option option-set", el("summary", null,
                el("span", "option-label", question), el("span", "option-count")));
            details.dataset.key = option.key;
            details.append(...option.choices.map((choice) => {
                const label = document.createElement("label");
                label.className = "option-choice";
                const input = document.createElement("input");
                input.type = "checkbox";
                input.name = option.key;
                input.value = choice.value;
                const text = document.createElement("span");
                text.className = "option-text";
                text.append(Object.assign(document.createElement("strong"), { textContent: translateServerText(choice.label) }));
                if (choice.hint) {
                    text.append(Object.assign(document.createElement("small"), { textContent: translateServerText(choice.hint) }));
                }
                if (choice.image) {
                    const picture = document.createElement("span");
                    picture.className = "option-picture";
                    picture.append(Object.assign(document.createElement("img"), { className: "option-image", src: choice.image, alt: "" }), input);
                    label.append(picture);
                } else {
                    label.append(input);
                }
                label.append(text);
                return label;
            }));
            return details;
        }));

        const item = (option) => form.querySelector(`.option[data-key="${option.key}"]`);
        const inputs = (option) => [...item(option).querySelectorAll("input")];
        // An option's default, which may depend on the value of another option (e.g. each style's own timer).
        const defaultOf = (option, values) => option.defaultBy?.values[values[option.defaultBy.key]] ?? option.default;
        const chosen = () => state.optionList.reduce((values, option) => ({
            ...values,
            [option.key]: option.kind === "Set"
                ? inputs(option).filter((i) => !i.checked).map((i) => i.value).join(",")
                : item(option).querySelector("select").value || defaultOf(option, values),
        }), {});
        // Shows only the options that apply to the current choices, each chosen answer's hint and each set's count.
        const update = () => {
            const values = chosen();
            state.optionList.forEach((option) => {
                item(option).hidden = !applies(option, values, state.optionList);
                if (option.kind === "Set") {
                    const on = inputs(option).filter((i) => i.checked).length;
                    item(option).querySelector(".option-count").textContent = on === option.choices.length
                        ? t("all") : t("{on} of {total}", { on, total: option.choices.length });
                } else {
                    const hint = option.choices.find((c) => c.value === values[option.key])?.hint;
                    item(option).querySelector(".option-label").textContent = optionText(option.label, option, values);
                    [...item(option).querySelector("select").options].forEach((choice, i) => {
                        choice.textContent = optionText(option.choices[i].label, option, values);
                    });
                    item(option).querySelector(".option-hint").textContent = hint ? optionText(hint, option, values) : "";
                }
            });
        };
        let shown = {};
        const fill = (values) => {
            state.optionList.forEach((option) => {
                const value = values[option.key] ?? defaultOf(option, values);
                if (option.kind === "Set") {
                    inputs(option).forEach((input) => { input.checked = !turnedOff(value).includes(input.value); });
                } else {
                    item(option).querySelector("select").value = value;
                }
            });
            shown = chosen();
            update();
        };
        // When the option an option's default depends on changes, an option still at the earlier default takes the new one;
        // an option the user changed keeps its value.
        form.addEventListener("change", () => {
            const now = chosen();
            state.optionList.filter((option) => option.defaultBy && now[option.defaultBy.key] !== shown[option.defaultBy.key])
                .forEach((option) => {
                    if (shown[option.key] === defaultOf(option, shown)) {
                        item(option).querySelector("select").value = defaultOf(option, now);
                    }
                });
            shown = chosen();
            update();
        });
        fill(state.options);
        const opened = chosen();

        // Offers to save the options applied, when those shown are not the ones the user's new games start with. Returns
        // an error, or null when there is nothing more to do.
        const offerToSave = async (values) => {
            const url = `/api/options/${state.gameType}`;
            const failed = (response) => t(response ? "Something went wrong" : "Could not reach the server. Check your connection and try again");
            const current = await authFetch(url).catch(() => null);
            if (!current?.ok) return failed(current);
            const shownOptions = state.optionList.filter((option) => applies(option, values, state.optionList));
            if (sameOptions(shownOptions, values, (await current.json()).options)
                || !confirm(t("Start your new games with these options? They replace the options saved for this game"))) return null;
            const saved = await authFetch(url, {
                method: "PUT", headers: { "Content-Type": "application/json" }, body: JSON.stringify(values),
            }).catch(() => null);
            return saved?.ok ? null : failed(saved);
        };

        form.addEventListener("submit", (event) => {
            event.preventDefault();
            withBusyButton(form.querySelector('[type="submit"]'), t("Applying…"), async () => {
                error.textContent = "";
                const values = chosen();
                const changed = !sameOptions(state.optionList, values, opened);
                if (changed) {
                    try {
                        await connection.invoke("SetOptions", sessionId, values);
                    } catch (err) {
                        error.textContent = errorText(err);
                        return;
                    }
                }
                const cardsChanged = chosenCards() !== openedCards;
                if (cardsChanged && !(await saveSettings({ gameCards: { [PAGE_GAME]: chosenCards() } }))) {
                    error.textContent = t("Something went wrong");
                    return;
                }
                const offers = hasSaved && canChange && (changed ? !isHost(state) : !cardsChanged);
                error.textContent = (offers && await offerToSave(values)) || "";
                if (!error.textContent) dialog.close();
            });
        });
        dialog.addEventListener("close", () => dialog.remove());
        dialog.showModal();
    }

    function lobbyStatus(state, taken) {
        if (taken < state.minSeats) {
            return t("Waiting for players ({taken}/{needed} needed)…", { taken, needed: state.minSeats });
        }
        if (state.isPublic) {
            const host = state.seats.find((s) => s && s.playerId === state.hostPlayerId);
            const more = nextSeat(state) >= 0;
            return isHost(state) ? t(more ? "Start now, or wait for more players to join" : "Ready to start")
                : more ? t("Waiting for more players to join, or for {name} to start the game", { name: host?.name ?? "" })
                    : t("Waiting for {name} to start the game", { name: host?.name ?? "" });
        }
        return t("Ready to start");
    }

    // Whether this user creates the public game: they alone choose its options and start it.
    const isHost = (state) => Boolean(view.playerId) && state.hostPlayerId === view.playerId;

    // Leaving a public game gives up the user's seats and goes back to the main screen, since nobody watches it.
    let leaving = false;
    let openingLeaveDialog = false;
    async function leaveGame() {
        leaving = true;
        await call("LeaveSession", sessionId).catch(() => {});
        location.href = "/";
    }

    function update(state) {
        lastState = hideBlocked(state);
        view.mySeats = state.seats.flatMap((s, i) => (s && s.playerId === view.playerId ? [i] : []));
        // The server sends the state to everyone just before it answers EnterSession, so until then (no playerId yet)
        // the user's seats are not known. A TV watches a public game as any game.
        if (state.isPublic && !view.isPlayer && !tvDisplay) {
            if (view.playerId && !leaving) location.replace("/?left=1");
            return;
        }
        if (view.isPlayer) registerForNotifications(true);
        keepScreenAwakeFor(state.phase);
        chat.setAvailable(!state.isPublic);
        const inLobby = state.phase === "Lobby";
        const taken = state.seats.filter(Boolean).length;

        $("session-lobby").hidden = !inLobby;
        $("game-screen").hidden = inLobby;
        help.setLobby(inLobby);
        $("status-bar").hidden = inLobby;
        document.documentElement.classList.toggle("tv-lobby", tvDisplay && inLobby);
        $("session-code").closest(".code").hidden = state.isPublic || (inLobby && !tvDisplay);
        sessionLogo.hidden = !inLobby || tvDisplay;
        if ($("tv-invite")) $("tv-invite").hidden = state.isPublic;
        updateSessionInfo(state);
        standUp.textContent = state.isPublic ? t("Exit to main lobby") : t("Leave my seat (watch)");
        standUp.hidden = !view.isPlayer;
        yourCards.hidden = inLobby || !choosesCards();
        fastPlay.hidden = inLobby || !view.isPlayer || !choosesFastPlay();
        if (!fastPlaySwitch.disabled) fastPlaySwitch.checked = Boolean(userSettings().fastPlay);
        endGame.hidden = inLobby || !view.isPlayer || state.phase === "Over";
        updateSaveGame();
        reportPlayer.hidden = tvDisplay || !view.playerId || otherPlayers().length === 0;

        updateWaiting(state);
        updateSeatOffer(state);
        if (inLobby) {
            $("lobby-status").textContent = sentences([translateServerText(state.notice), lobbyStatus(state, taken)]);
            $("seat-count").textContent = `${taken} / ${state.maxSeats}`;
            // With named seats, every seat the options allow, so users choose theirs; otherwise the next empty one only.
            const next = state.isPublic ? -1 : nextSeat(state);
            const shown = (info, seat) => info || seat === next || (namedSeats(state) && seat < state.maxSeats);
            $("seats").replaceChildren(...state.seats.flatMap((info, seat) => (shown(info, seat) ? [seatItem(state, seat)] : [])));
            $("options-summary").replaceChildren(...optionsList(state, ...(choosesCards() ? [`${t("Your cards")}: ${gameCardsText()}`] : [])));
            $("lobby-options").hidden = $("options-summary").childElementCount === 0;
            $("start-game").hidden = !(view.isPlayer && taken >= state.minSeats && (!state.isPublic || isHost(state)));
            $("start-game").textContent = t(state.gameNumber > 0 ? "New game" : "Start");
            showInvite?.(state.isPublic, !$("start-game").hidden, taken >= state.maxSeats);
            seen.clear();
            afterLobby = true;
            wasActing = false;
            seenMoments.clear();
            momentsPrimed = true;
            collapsedResult = null;
            updateResults(state);
            return;
        }

        const gameOptions = $("game-options");
        if (gameOptions) {
            gameOptions.replaceChildren(...optionsList(state));
            gameOptions.hidden = gameOptions.childElementCount === 0;
        }
        render(state.game, state, view);
        noticeMoments(state);
        updateResults(state);
        afterLobby = false;
        // Games mark their status with 👉 (the user has to act) or ⏳ (waiting for others). The marks only choose the
        // bar's color (gold or grey) and are not shown. A primary button shown in the game's .game-actions also turns the
        // bar gold. When 👉 comes, the turn chime plays. Only the status's text is changed, so elements in it (e.g. Final
        // Card's colors) stay.
        const status = $("status");
        const myTurn = status.textContent.includes("👉");
        const mustAct = myTurn
            || [...$("game-screen").querySelectorAll(".game-actions button")].some((b) => !b.hidden && !b.classList.contains("secondary"));
        [...status.childNodes].filter((node) => node.nodeType === Node.TEXT_NODE)
            .forEach((node) => { node.textContent = node.textContent.replace(/[👉⏳]\uFE0F?\s*/gu, ""); });
        if (status.firstChild?.nodeType === Node.TEXT_NODE) status.firstChild.textContent = status.firstChild.textContent.trimStart();
        if (status.lastChild?.nodeType === Node.TEXT_NODE) status.lastChild.textContent = status.lastChild.textContent.trimEnd();
        $("status-bar").classList.toggle("act", mustAct);
        if (myTurn && wasActing === false && view.turnSound) {
            vibrateForTurn();
            playGameSound(view.turnSound === "soft" ? "softTurn" : "turn");
        }
        wasActing = myTurn;
        fitGameScreen();
    }

    async function enter() {
        let entry;
        showBusy(t("Opening the game…"));
        chat.entering();
        try {
            entry = await call("EnterSession", sessionId);
        } catch {
            $("session").hidden = true;
            if (tvDisplay) parent.postMessage({ tvGameNotFound: sessionId }, location.origin);
            return;
        } finally {
            hideBusy();
        }

        if (entry.state.gameType !== gameType) {
            location.replace(`${GAME_PAGES[entry.state.gameType]}${location.search}`);
            return;
        }

        view.playerId = entry.playerId ?? null;
        view.private = entry.private ?? null;
        declined = false;
        blockedPlayers.clear();
        (entry.blockedPlayers ?? []).forEach((playerId) => blockedPlayers.add(playerId));
        chat.load(entry.chat ?? [], blockedPlayers);
        update(entry.state);

        await accountReady;
        if (account.signedIn && account.kind !== "Guest" && !entry.state.isPublic) {
            const saved = await connection.invoke("SavedGames").catch(() => null);
            savedGame = saved ? saved.games.some((game) => game.sessionId === sessionId) : null;
            updateSaveGame();
        }
    }

    // The server sends the public state to everyone, then each player's private state to them only.
    // Private state that no longer matches the user's seats is dropped.
    connection.on("StateUpdated", (state) => {
        const seats = state.seats.flatMap((s, i) => (s && s.playerId === view.playerId ? [i] : []));
        if (seats.length === 0) {
            view.private = null;
        }
        update(state);
    });
    connection.on("PrivateStateUpdated", (privateState) => {
        view.private = privateState;
        view.refresh();
    });
    connection.on("ChatMessageReceived", (message) => {
        chat.receive(message);
        reportPlayer.hidden = tvDisplay || !view.playerId || otherPlayers().length === 0;
    });
    connection.on("ChatMessagesRemoved", (numbers) => chat.remove(numbers));
    // A player this user blocked opened the game.
    connection.on("PlayersBlocked", (playerIds) => playerIds.forEach((playerId) => blockedPlayers.add(playerId)));
    addEventListener(RECONNECTED_EVENT, enter);
    addEventListener(BLOCKS_EVENT, enter);

    endGame.addEventListener("click", () => {
        showMenu(false);
        if (confirm(t("End the game? Its progress is lost, and everyone goes back to the lobby"))) {
            act("EndGame");
        }
    });
    $("start-game").addEventListener("click", () => act("NewGame", lastState?.gameNumber ?? 0));
    $("lobby-options").addEventListener("click", openOptionsDialog);
    standUp.addEventListener("click", () => {
        showMenu(false);
        if (lastState?.isPublic) {
            leaveGame();
            return;
        }
        view.mySeats.forEach((seat) => act("LeaveSeat", seat));
    });

    // Going back to the main screen gives up this user's seats. The page waits for the server at most LEAVE_WAIT_MS (the
    // connection may be broken without the page knowing yet, e.g. after the phone was locked); without an answer by then,
    // the main screen gives them up instead (?leave=<code>, see home.js).
    async function leaveToMain(link) {
        if (leaving) return false;
        leaving = true;
        let left = false;
        const leave = call("LeaveSession", sessionId).then(() => { left = true; }, () => {});
        await Promise.race([leave, new Promise((resolve) => setTimeout(resolve, LEAVE_WAIT_MS))]);
        const url = new URL(link.href);
        if (!left) url.searchParams.set("leave", sessionId);
        location.href = url.href;
        return true;
    }

    function showReplaceSavedGameDialog(dialog, link, saved) {
        const candidates = saved.games.filter((game) => game.canOpen && game.sessionId !== sessionId);
        const rows = candidates.map((game) => {
            const replace = el("button", "secondary small", t("Replace"));
            replace.type = "button";
            replace.addEventListener("click", () => withBusyButton(replace, t("Saving…"), async () => {
                try {
                    await call("ReplaceSavedGame", sessionId, game.sessionId);
                } catch {
                    return false;
                }
                savedGame = true;
                updateSaveGame();
                dialog.close();
                return await leaveToMain(link);
            }));
            const phase = { Lobby: "In the lobby", Playing: "Game in progress", Over: "Game over" }[game.phase] ?? "";
            const details = [phase && t(phase), game.players.join(", ")].filter(Boolean).join(" · ");
            const title = GAME_TITLES[game.gameType] ?? game.gameType;
            return el("li", "saved-game",
                el("span", "saved-info", el("strong", null, `${title ? `${t(title)} · ` : ""}${game.sessionId}`),
                    el("span", "saved-details", details)),
                replace);
        });
        const leave = el("button", "secondary", t("Exit without saving"));
        leave.type = "button";
        leave.addEventListener("click", () => {
            dialog.close();
            leaveToMain(link);
        });
        const cancel = el("button", "secondary", t("Cancel"));
        cancel.type = "button";
        cancel.addEventListener("click", () => dialog.close());
        dialog.replaceChildren(
            el("h2", null, t("Save game")),
            el("p", "hint", t("Choose a saved game to replace with this one")),
            ...(rows.length ? [el("ul", "saved-list", ...rows)] : [el("p", "hint", t("None of your saved games can be replaced"))]),
            el("div", "actions center", leave, cancel));
    }

    async function saveAndLeave(dialog, link, button) {
        return withBusyButton(button, t("Saving…"), async () => {
            let saved;
            try {
                saved = await call("SavedGames");
            } catch {
                return false;
            }
            if (saved.games.some((game) => game.sessionId === sessionId)) {
                savedGame = true;
                updateSaveGame();
                dialog.close();
                return await leaveToMain(link);
            }
            const canOpen = saved.games.filter((game) => game.canOpen);
            if (canOpen.length >= saved.limit) {
                showReplaceSavedGameDialog(dialog, link, saved);
                return false;
            }
            try {
                await call("SaveGame", sessionId);
            } catch (error) {
                if (errorText(error) === t("You reached your saved games limit. Please delete one of your existing saved games to save a new one")) {
                    try {
                        saved = await call("SavedGames");
                    } catch {
                        return false;
                    }
                    if (saved.games.some((game) => game.sessionId === sessionId)) {
                        savedGame = true;
                        updateSaveGame();
                        dialog.close();
                        return await leaveToMain(link);
                    }
                    if (saved.games.filter((game) => game.canOpen).length >= saved.limit) {
                        showReplaceSavedGameDialog(dialog, link, saved);
                        return false;
                    }
                    showError(t("You reached your saved games limit. Please delete one of your existing saved games to save a new one"));
                }
                return false;
            }
            savedGame = true;
            updateSaveGame();
            dialog.close();
            return await leaveToMain(link);
        });
    }

    async function openLeaveDialog(link) {
        if (openingLeaveDialog || leaving) return;
        openingLeaveDialog = true;
        try {
            await accountReady;
            const canCheckSaved = account.signedIn && account.kind !== "Guest" && lastState && !lastState.isPublic;
            if (canCheckSaved) {
                try {
                    const saved = await call("SavedGames");
                    savedGame = saved.games.some((game) => game.sessionId === sessionId);
                    updateSaveGame();
                } catch {
                    // call already shows the error; use the last known save status.
                }
                if (savedGame === true) {
                    await leaveToMain(link);
                    return;
                }
            }
            const canSave = Boolean(canCheckSaved && savedGame === false);
            const dialog = createDialog("");
            const actions = [];
            if (canSave) {
                const save = el("button", null, t("Save game"));
                save.type = "button";
                save.addEventListener("click", () => saveAndLeave(dialog, link, save));
                actions.push(save);
            }
            const leave = el("button", "secondary", t(canSave ? "Exit without saving" : "Exit to main lobby"));
            leave.type = "button";
            leave.addEventListener("click", () => {
                dialog.close();
                leaveToMain(link);
            });
            const cancel = el("button", "secondary", t("Cancel"));
            cancel.type = "button";
            cancel.addEventListener("click", () => dialog.close());
            actions.push(leave, cancel);
            dialog.append(
                el("h2", null, t("Exit to main lobby")),
                ...(canSave ? [el("p", "hint", t("Save this game before leaving?"))] : []),
                el("div", "actions center", ...actions));
            dialog.addEventListener("close", () => dialog.remove());
            dialog.showModal();
        } finally {
            openingLeaveDialog = false;
        }
    }

    document.querySelectorAll("[data-leave]").forEach((link) => {
        link.addEventListener("click", (event) => {
            event.preventDefault();
            if (leaving) return;
            if (lastState?.phase === "Lobby" || lastState?.phase === "Over") {
                leaveToMain(link);
            } else {
                openLeaveDialog(link);
            }
        });
    });

    setUpInviteButton(sessionId, joinUrl);
    if (tvDisplay) setUpTvInvite(sessionId, joinUrl);
    showBusy(t("Opening the game…"));
    ready.then((ok) => (ok ? enter() : hideBusy()));
    return view;
}
