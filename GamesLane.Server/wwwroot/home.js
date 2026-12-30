"use strict";

// Main screen: a tab of private games (create one, or join one by its code) and a tab of public games (create one, or
// join a random one waiting for players), then a saved user's Saved games when they have any. Choosing to create or join
// a game shows the list of games.

function goToSession(gameType, sessionId) {
    location.href = `${GAME_PAGES[gameType]}?session=${sessionId}`;
}

async function findSession(code) {
    const response = await fetch(`/api/sessions/${encodeURIComponent(code)}`).catch(() => null);
    if (response?.status === 404) {
        showError(t("No game with code {code} was found", { code: code.toUpperCase() }));
        return null;
    }
    if (!response?.ok) {
        showError(t(response ? "Something went wrong" : "Could not reach the server. Check your connection and try again"));
        return null;
    }
    return response.json();
}

// Guests log in or create an account before creating a game. Returns true if the profile opened for that; once logged
// in, the page reloads and shows the list of games for `createPick`.
async function needsAccountToCreate(createPick) {
    await accountReady;
    if (account?.kind !== "Guest") return false;
    openProfileDialog({ createPick });
    return true;
}

// Creates a game and opens its page. The overlay stays up until the game's page has loaded.
async function startGame(gameType, isPublic) {
    if (await needsAccountToCreate(isPublic ? "public-create" : "private-create")) return;
    showBusy(t("Starting your game…"), 0);
    try {
        const sessionId = await call("CreateSession", gameType, isPublic);
        goToSession(gameType, sessionId);
    } catch {
        hideBusy();
    }
}

// The name of a game, as shown in the list.
const gameTitle = (gameType) => document.querySelector(`[data-create="${gameType}"] .game-title`)?.textContent ?? gameType;

// Joins a random public game of this type that is waiting for players. If there is none, offers to create one.
async function joinPublicGame(gameType) {
    showBusy(t("Finding a game…"), 0);
    let sessionId;
    try {
        sessionId = await call("JoinPublicGame", gameType);
    } catch {
        hideBusy();
        return;
    }
    if (sessionId) {
        goToSession(gameType, sessionId);
        return;
    }
    hideBusy();

    const dialog = createDialog(`
        <h2>${t("No game to join")}</h2>
        <p></p>
        <div class="actions">
            <button type="button" data-create-new>${t("Start a new game")}</button>
            <button type="button" class="secondary" data-close>${t("Back to the main menu")}</button>
        </div>`);
    dialog.querySelector("p").textContent = t("No public {game} game is waiting for players right now", { game: gameTitle(gameType) });
    let creating = false;
    dialog.querySelector("[data-create-new]").addEventListener("click", () => {
        creating = true;
        dialog.close();
        startGame(gameType, true);
    });
    dialog.addEventListener("close", () => {
        dialog.remove();
        if (!creating) backToMenu();
    });
    dialog.showModal();
}

// What choosing a game in the list does, for each button that opens it.
const PICKS = {
    "public-create": { title: "Create a public game", run: (gameType) => startGame(gameType, true) },
    "public-join": { title: "Join a public game", run: joinPublicGame },
    "private-create": { title: "Create a private game", run: (gameType) => startGame(gameType, false) },
};
let pick = null;
let hasSavedGames = false;

// Shows the main menu, or the list of games for one of PICKS. The list is a step in the browser's history, so the
// Back button returns to the menu. Over the list, 🏠 Main Lobby takes the place of the GamesLane name in the top bar.
function showView(name) {
    pick = PICKS[name] ?? null;
    $("menu").hidden = Boolean(pick);
    $("saved-games").hidden = Boolean(pick) || !hasSavedGames;
    $("picker").hidden = !pick;
    $("home-logo").hidden = Boolean(pick);
    $("home-link").hidden = !pick;
    fitHomeLink();
    document.querySelector("main.home").scrollTo(0, 0);
    if (pick) {
        $("picker-title").textContent = t(pick.title);
    }
}

function openPicker(name) {
    history.pushState({ pick: name }, "");
    showView(name);
}

function backToMenu() {
    if (history.state?.pick) {
        history.back();
    } else {
        showView(null);
    }
}

addEventListener("popstate", () => showView(history.state?.pick));
showView(history.state?.pick);
document.querySelectorAll("[data-pick]").forEach((button) => {
    button.addEventListener("click", async () => {
        if (button.dataset.pick.endsWith("-create") && await needsAccountToCreate(button.dataset.pick)) return;
        openPicker(button.dataset.pick);
    });
});
accountReady.then(() => {
    const createPick = sessionStorage.getItem(CREATE_AFTER_LOGIN_KEY);
    sessionStorage.removeItem(CREATE_AFTER_LOGIN_KEY);
    if (createPick in PICKS && account?.kind !== "Guest") openPicker(createPick);
});

// The menu's two tabs, private games and public games. The tab last chosen in this browser is shown (private games at
// first). The arrow keys move between the tabs.
const MENU_TAB_KEY = "menuTab";
const menuTabs = [...document.querySelectorAll("[data-tab]")];

function showTab(name) {
    menuTabs.forEach((tab) => {
        const selected = tab.dataset.tab === name;
        tab.setAttribute("aria-selected", String(selected));
        tab.tabIndex = selected ? 0 : -1;
        $(tab.getAttribute("aria-controls")).hidden = !selected;
    });
}

menuTabs.forEach((tab, index) => {
    tab.addEventListener("click", () => {
        localStorage.setItem(MENU_TAB_KEY, tab.dataset.tab);
        showTab(tab.dataset.tab);
    });
    tab.addEventListener("keydown", (event) => {
        if (event.key !== "ArrowLeft" && event.key !== "ArrowRight") return;
        event.preventDefault();
        const other = menuTabs[(index + 1) % menuTabs.length];
        other.focus();
        other.click();
    });
});
showTab(menuTabs.some((tab) => tab.dataset.tab === localStorage.getItem(MENU_TAB_KEY)) ? localStorage.getItem(MENU_TAB_KEY) : "private");

// 🏠 Main Lobby goes from the list of games back to the main menu. It does not reload the page, since a reload keeps the
// history step of the list of games, which would show the list again.
$("home-link").addEventListener("click", (event) => {
    event.preventDefault();
    backToMenu();
});

// The background picture starts under the top bar (see styles.css), whose height changes with the screen.
new ResizeObserver(([entry]) => {
    document.documentElement.style.setProperty("--top-bar-height", `${entry.target.offsetHeight}px`);
}).observe(document.querySelector(".top"));

// The order of the games, the same whichever button opened the list, comes from the server (account.gameOrder): for a
// saved user, the games they like first, then the others, each by how often and how recently they played them; for
// guests, the games' sort priority. Saved users like or unlike a game with its heart, which saves their liked games and
// puts the games in the new order the server returns.
const gameList = $("game-list");
const gameTiles = () => [...gameList.querySelectorAll("[data-create]")];
const isSavedUser = () => account.signedIn && account.kind !== "Guest";
let likedGames = new Set();

// Each game tile is wrapped with its heart, a button of its own beside the tile's button.
const gameItems = gameTiles().map((tile) => {
    const item = el("div", "game-item");
    tile.before(item);
    item.append(tile);
    return item;
});

function applyGameOrder(order) {
    const rank = (type) => (order.includes(type) ? order.indexOf(type) : order.length);
    gameItems
        .sort((a, b) => rank(a.firstChild.dataset.create) - rank(b.firstChild.dataset.create))
        .forEach((item) => gameList.appendChild(item));
}

function showLike(heart, gameType) {
    const liked = likedGames.has(gameType);
    heart.textContent = liked ? "♥" : "♡";
    heart.classList.toggle("liked", liked);
    heart.setAttribute("aria-pressed", String(liked));
    heart.title = t(liked ? "Unlike this game" : "Like this game");
    heart.setAttribute("aria-label", heart.title);
}

async function toggleLike(heart, gameType) {
    const before = new Set(likedGames);
    likedGames.has(gameType) ? likedGames.delete(gameType) : likedGames.add(gameType);
    showLike(heart, gameType);
    const response = await authFetch("/api/liked-games", {
        method: "PUT",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify([...likedGames]),
    }).catch(() => null);
    const result = await response?.json().catch(() => null);
    if (!response?.ok) {
        likedGames = before;
        showLike(heart, gameType);
        showError(translateServerText(result?.error) ?? t("Your liked games could not be saved"));
        return;
    }
    if (Array.isArray(result?.gameOrder)) {
        applyGameOrder(result.gameOrder);
    }
}

function addHeart(item) {
    const gameType = item.firstChild.dataset.create;
    const heart = el("button", "game-like");
    heart.type = "button";
    showLike(heart, gameType);
    heart.addEventListener("click", () => toggleLike(heart, gameType));
    item.append(heart);
}

// The search of the list of games (see game-search.js): the button beside the title opens it, and each letter typed
// filters the list. It finds the games by their names and kinds, in every language whichever is chosen, by
// their other keywords, which the server sends when the search is first opened (asked again at the next letter if that
// fails), and by their numbers of players. The suggested keywords are added to the text, or removed from it, with a tap;
// only those that still find games are shown. Closing the search, or leaving the list, shows every game again.
const SEARCH_CATEGORIES = { cards: "Cards", tiles: "Tiles", boards: "Board", dice: "Dice" };
const SEARCH_SUGGESTIONS = [t("Cards"), t("Tiles"), t("Board"), t("Dice"), t("2 players")];
const searchText = $("search-text");
const hiddenGames = new Set();
let gameKeywords = null;
let loadingKeywords = false;

function searchEntries() {
    return gameItems.map((item) => item.firstChild).filter((tile) => !hiddenGames.has(tile.dataset.create)).map((tile) => {
        const gameType = tile.dataset.create;
        const keywords = gameKeywords?.[gameType] ?? [];
        return searchEntry(gameType, inEveryLanguage(GAME_TITLES[gameType]),
            [...keywords, ...keywords.flatMap((keyword) => inEveryLanguage(SEARCH_CATEGORIES[keyword.toLowerCase()] ?? ""))],
            tile.querySelector(".game-players").dataset.i18n);
    });
}

function searchGames() {
    const entries = searchEntries();
    const find = (text) => findGames(entries, text);
    const found = new Set(find(searchText.value));
    gameItems.forEach((item) => {
        item.hidden = !found.has(item.firstChild.dataset.create);
    });

    $("search-keywords").replaceChildren(...SEARCH_SUGGESTIONS
        .map((suggestion) => ({ suggestion, chosen: hasPhrase(searchText.value, suggestion), text: togglePhrase(searchText.value, suggestion) }))
        .filter(({ chosen, text }) => chosen || find(text).length > 0)
        .map(({ suggestion, chosen, text }) => {
            const button = el("button", "secondary small", suggestion);
            button.type = "button";
            button.setAttribute("aria-pressed", String(chosen));
            button.addEventListener("click", () => {
                setSearch(text);
                [...$("search-keywords").children].find((other) => other.textContent === suggestion)?.focus();
            });
            return button;
        }));

    // Without the keywords, a game that is not found may still exist.
    const message = gameKeywords ? t("No games match your search")
        : loadingKeywords ? t("Loading…") : t("Could not reach the server. Check your connection and try again");
    if (found.size > 0) {
        $("search-none").replaceChildren();
    } else if ($("search-none").hasChildNodes()) {
        const shown = $("search-none").firstChild;
        if (shown.textContent !== message) shown.textContent = message;
    } else {
        const clear = el("button", "secondary small", t("Clear the search"));
        clear.type = "button";
        clear.addEventListener("click", () => {
            setSearch("");
            searchText.focus();
        });
        $("search-none").append(el("span", null, message), clear);
    }
}

function setSearch(text) {
    searchText.value = text;
    searchGames();
}

async function loadGameKeywords() {
    if (gameKeywords || loadingKeywords) return;
    loadingKeywords = true;
    await accountReady;
    const response = await authFetch("/api/game-keywords").catch(() => null);
    const keywords = response?.ok ? await response.json().catch(() => null) : null;
    gameKeywords = keywords;
    loadingKeywords = false;
    searchGames();
}

function showSearch(open) {
    $("game-search").hidden = !open;
    $("search-button").setAttribute("aria-expanded", String(open));
    setSearch("");
    if (open) {
        searchText.focus();
        loadGameKeywords();
    }
}

$("search-button").addEventListener("click", () => showSearch($("game-search").hidden));
searchText.addEventListener("input", () => {
    loadGameKeywords();
    searchGames();
});
searchText.addEventListener("keydown", (event) => {
    if (event.key === "Escape") {
        event.preventDefault();
        showSearch(false);
        $("search-button").focus();
    }
});
addEventListener("popstate", () => {
    if (!pick) showSearch(false);
});

// The premium games (account.premiumGames, from the server) show in the list only to Premium and Admin users (the list
// is hidden in index.html until the user is known); others can still join one by its code or invite link. The server
// also enforces this rule.
accountReady.then(() => {
    const canSeePremiumGames = account.userLevel === "Premium" || account.userLevel === "Admin";
    gameItems.forEach((item) => {
        const gameType = item.firstChild.dataset.create;
        if (!canSeePremiumGames && (account.premiumGames ?? []).includes(gameType)) {
            hiddenGames.add(gameType);
        }
    });
    searchGames();
    gameList.hidden = false;
    applyGameOrder(Array.isArray(account.gameOrder) ? account.gameOrder : []);
    if (isSavedUser()) {
        likedGames = new Set(account.likedGames ?? []);
        gameItems.forEach(addHeart);
        gameList.classList.add("likeable");
    }
});

document.querySelectorAll("[data-create]").forEach((button) => {
    button.addEventListener("click", () => pick?.run(button.dataset.create));
});

const SAVED_PHASES = { Lobby: "In the lobby", Playing: "Game in progress", Over: "Game over" };

// The Saved games panel, below the menu when the user has saved games: how many of their limit (from the
// server, the user's own) they use, then each game with its code, state ("Waiting for you" when it waits for them, see
// WaitingGames), players and, in its last 30 days, when it will be deleted; with Open, and Remove. A game that can no
// longer be opened has only Remove.
function showSavedGames(games, limit, waitingIds) {
    hasSavedGames = games.length > 0;
    $("saved-games").hidden = Boolean(pick) || !hasSavedGames;
    $("saved-count").textContent = t("{count} of {limit}", { count: games.filter((game) => game.canOpen).length, limit });
    $("saved-list").replaceChildren(...games.map((game) => {
        const details = game.canOpen
            ? [t(waitingIds.has(game.sessionId) ? "Waiting for you" : SAVED_PHASES[game.phase]), game.players.join(", ")]
            : [t("This game can no longer be opened (GamesLane was updated)")];
        const info = el("span", "saved-info",
            el("strong", null, `${game.gameType ? gameTitle(game.gameType) : ""} · ${game.sessionId}`),
            el("span", "saved-details", details.filter(Boolean).join(" · ")));
        if (game.daysLeft) {
            info.append(el("span", "saved-expiry", game.daysLeft === 1
                ? t("This game will be deleted in 1 day")
                : t("This game will be deleted in {days} days", { days: game.daysLeft })));
        }
        const row = el("li", "saved-game", info);
        if (game.canOpen) {
            const open = el("button", "small", t("Open game"));
            open.type = "button";
            open.addEventListener("click", () => goToSession(game.gameType, game.sessionId));
            row.append(open);
        }
        const remove = el("button", "secondary small", t("Remove"));
        remove.type = "button";
        remove.addEventListener("click", async () => {
            try {
                await call("RemoveSavedGame", game.sessionId);
            } catch {
                return;
            }
            showSavedGames(games.filter((other) => other !== game), limit, waitingIds);
        });
        row.append(remove);
        return row;
    }));
}

// A game page that could not give up the user's seats in time (see LEAVE_WAIT_MS in common.js) passes its code as
// ?leave=<code>, and the main screen gives them up first. The ?leave is removed from the address, so reloading the page
// does not do it again.
const leftSessionId = params.get("leave");
if (leftSessionId) {
    const url = new URL(location.href);
    url.searchParams.delete("leave");
    history.replaceState(history.state, "", url.pathname + url.search);
}

// A user coming back to the main screen returns at once to a public game in progress that waits for them. Their saved
// games are shown first (see showSavedGames); other games with family and friends that wait for them are offered, with
// Return and Leave.
ready.then(async (ok) => {
    if (!ok) return;
    if (leftSessionId) {
        await connection.invoke("LeaveSession", leftSessionId).catch(() => {});
    }
    const [games, saved] = await Promise.all([
        connection.invoke("WaitingGames").catch(() => []),
        accountReady.then(() => (isSavedUser() ? connection.invoke("SavedGames").catch(() => null) : null)),
    ]);
    const publicGame = games.find((game) => game.isPublic);
    if (publicGame) {
        showBusy(t("Returning to your game…"), 0);
        goToSession(publicGame.gameType, publicGame.sessionId);
        return;
    }
    const savedGames = saved?.games ?? [];
    const savedIds = new Set(savedGames.map((game) => game.sessionId));
    showSavedGames(savedGames, saved?.limit ?? 0, new Set(games.map((game) => game.sessionId)));
    const others = games.filter((game) => !savedIds.has(game.sessionId));
    const box = $("waiting-games");
    box.replaceChildren(...others.map((game) => {
        const back = el("button", "small", t("Return"));
        back.type = "button";
        back.addEventListener("click", () => goToSession(game.gameType, game.sessionId));
        const leave = el("button", "secondary small", t("Leave"));
        leave.type = "button";
        const row = el("div", "waiting-game", el("span", null, t("You have a game in progress: {game}", { game: gameTitle(game.gameType) })), back, leave);
        leave.addEventListener("click", async () => {
            await call("LeaveSession", game.sessionId).catch(() => {});
            row.remove();
            box.hidden = box.children.length === 0;
        });
        return row;
    }));
    box.hidden = others.length === 0;
});

$("join-form").addEventListener("submit", async (event) => {
    event.preventDefault();
    const code = $("code").value.trim();
    if (!code) {
        showError(t("Enter a game code"));
        return;
    }
    showBusy(t("Finding the game…"));
    const session = await findSession(code);
    if (session) {
        goToSession(session.gameType, session.sessionId);
    } else {
        hideBusy();
    }
});

// The offer to install GamesLane as an app (see manifest.webmanifest), under the main menu. Browsers that can install
// it themselves (Chrome and Edge, on Android and on computers) tell the page so, and Install app opens their install
// dialog. On iPhone and iPad, only Safari's Share menu can install it, so Install app shows how. Not offered in the
// installed app (or the iPhone and Android apps, GamesLane.Mobile), once it is installed, or after Not now (remembered in this browser).
const INSTALL_DISMISSED_KEY = "installDismissed";
const isInstalledApp = matchMedia("(display-mode: standalone)").matches || navigator.standalone === true
    || window.Capacitor?.isNativePlatform?.() === true;
const isAppleMobile = /iPad|iPhone|iPod/.test(navigator.userAgent) || (navigator.platform === "MacIntel" && navigator.maxTouchPoints > 1);
let installPrompt = null;

function offerInstall(offered) {
    $("install-app").hidden = !offered || isInstalledApp || localStorage.getItem(INSTALL_DISMISSED_KEY) !== null;
}

function showAppleInstallSteps() {
    const dialog = createDialog(`
        <h2>${t("Install GamesLane")}</h2>
        <ol class="install-steps">
            <li>${t("Tap the Share button (the square with an arrow)")}</li>
            <li>${t("Scroll down and tap Add to Home Screen")}</li>
            <li>${t("Tap Add")}</li>
        </ol>
        <div class="actions"><button type="button" data-close>${t("Got it")}</button></div>`);
    dialog.addEventListener("close", () => dialog.remove());
    dialog.showModal();
}

addEventListener("beforeinstallprompt", (event) => {
    event.preventDefault();
    installPrompt = event;
    offerInstall(true);
});
addEventListener("appinstalled", () => {
    installPrompt = null;
    offerInstall(false);
});
$("install-app-button").addEventListener("click", async () => {
    if (!installPrompt) {
        showAppleInstallSteps();
        return;
    }
    // The browser's dialog can be opened only once per offer; the browser offers again later if it was declined.
    const prompt = installPrompt;
    installPrompt = null;
    offerInstall(false);
    await prompt.prompt();
});
$("install-app-later").addEventListener("click", () => {
    localStorage.setItem(INSTALL_DISMISSED_KEY, "1");
    offerInstall(false);
});
offerInstall(isAppleMobile);

function tvDeviceName({ userAgent, platform, mobile, model, maxTouchPoints }) {
    const isTablet = /iPad|Tablet/i.test(userAgent)
        || (/Android/i.test(userAgent) && !/Mobile/i.test(userAgent))
        || (/MacIntel/i.test(platform) && maxTouchPoints > 1);
    const isMobile = mobile === true
        || /iPhone|iPod/i.test(userAgent)
        || (/Android/i.test(userAgent) && /Mobile/i.test(userAgent));
    const type = isTablet ? "Tablet" : isMobile ? "Phone" : "PC";
    const platformAndAgent = `${platform} ${userAgent}`;
    let platformName;
    if (/iPad/i.test(userAgent) || (isTablet && /MacIntel/i.test(platform))) platformName = "iPad";
    else if (/iPhone/i.test(userAgent)) platformName = "iPhone";
    else if (/iPod/i.test(userAgent)) platformName = "iPod";
    else if (/Windows|Win32/i.test(platform)) platformName = "Windows";
    else if (/macOS|Mac/i.test(platform)) platformName = "Mac";
    else if (/Chrome OS|CrOS/i.test(platformAndAgent)) platformName = "Chrome OS";
    else if (/Android/i.test(platformAndAgent)) platformName = "Android";
    else if (/Linux/i.test(platformAndAgent)) platformName = "Linux";
    else platformName = platform || "Device";

    const device = (typeof model === "string" ? model.trim().replace(/\s+/g, " ") : "") || platformName;
    const translatedType = t(type);
    return t("{type} - {name}", {
        type: translatedType,
        name: device.slice(0, Math.max(0, 30 - translatedType.length - 3)).trimEnd(),
    });
}

async function runAsTvName() {
    const hints = navigator.userAgentData;
    let model = "";
    if (typeof hints?.getHighEntropyValues === "function") {
        try {
            model = (await hints.getHighEntropyValues(["model"])).model ?? "";
        } catch (error) {
            console.warn("Could not read the device model for the TV name.", error);
        }
    }
    return tvDeviceName({
        userAgent: navigator.userAgent,
        platform: hints?.platform || navigator.platform,
        mobile: hints?.mobile,
        model,
        maxTouchPoints: navigator.maxTouchPoints,
    });
}

// Run as a TV (the web TV app, tv.html), under the main menu, on a tablet or a computer: a screen wider than 600 pixels
// (as final-card.js's narrow screen), so a phone held sideways counts too. Shown in browsers and in the apps alike; the
// Android TV app opens tv.html by itself.
const tabletOrComputer = matchMedia("(min-width: 601px)");
const offerTv = () => { $("run-as-tv").hidden = !tabletOrComputer.matches; };
tabletOrComputer.addEventListener("change", offerTv);
offerTv();
$("run-as-tv-link").addEventListener("click", async (event) => {
    event.preventDefault();
    const name = await runAsTvName();
    location.href = `/tv.html?name=${encodeURIComponent(name)}`;
});

if (params.get("session")) {
    $("code").value = params.get("session");
}
if (params.get("notfound")) {
    showError(t("No game with code {code} was found. It may have ended", { code: params.get("session") ?? "" }));
}
if (params.get("signin") === "failed") {
    showError(t("Sign-in did not complete. Please try again"));
}
if (params.get("left")) {
    showError(t("You are no longer in this game"));
}
