"use strict";

// Shared by the trick-taking games (loaded after common.js): the table with the four players around the trick, the
// user's hand, the players' table under it, and texts about seats. A game's state has `trick` (the trick in progress:
// { cards: [{ seat, card }] }) and `lastTrick` (the last trick completed in this hand, with its `winnerSeat`, or null).

const trickPlayerName = (state, seat) => state.seats[seat]?.name ?? t("Seat {n}", { n: seat + 1 });
const trickNarrowScreen = matchMedia("(max-width: 600px)");

// A text about a seat: its "you" form for the viewer (unless they hold several seats), otherwise with its name.
function aboutSeat(state, view, seat, you, other, values = {}, say = t) {
    return view.isMe(seat) && view.mySeats.length === 1 ? say(you, values) : say(other, { name: trickPlayerName(state, seat), ...values });
}

// The seats around the table from the viewer's place: their own (first) seat at the bottom (the first seat for
// watchers), then in turn order, clockwise: on the left, at the top and on the right.
function tableSeats(view) {
    const me = view.mySeats[0] ?? 0;
    return [0, 1, 2, 3].map((i) => (me + i) % 4);
}

// The trick on the table: the one being played; between tricks, the last one completed (its winner's card outlined),
// until the next card is played.
function shownTrick(game) {
    return game.trick.cards.length > 0 || !game.lastTrick ? game.trick : game.lastTrick;
}

// Between tricks, who won the last one; otherwise "".
function lastTrickText(game, state, view) {
    return game.trick.cards.length === 0 && game.lastTrick
        ? aboutSeat(state, view, game.lastTrick.winnerSeat, "You won the trick", "{name} won the trick")
        : "";
}

// The card just played to the trick shown, as { seat, at } (when it was played, see animateSince), or null when the
// page first opens. A new card plays the card's sound.
const TRICK_ARRIVE_MS = 450;
let trickArrived = null;

function trickArrival(game, view) {
    const trick = shownTrick(game);
    const newest = trick.cards.at(-1);
    if (view.changed("trick", [game.handNumber, trick.cards]) && newest) {
        playGameSound("card");
        trickArrived = { seat: newest.seat, at: performance.now() };
    }
    return trickArrived;
}

// A breaking glass when the trump or penalty suit is broken (Hearts' hearts, Spades' spades): a sharp crack of noise,
// then shards ringing high.
function playGlassBreak() {
    playSound((audio, start) => {
        const length = 0.3;
        const buffer = audio.createBuffer(1, Math.floor(audio.sampleRate * length), audio.sampleRate);
        const data = buffer.getChannelData(0);
        for (let i = 0; i < data.length; i++) {
            data[i] = (Math.random() * 2 - 1) * (1 - i / data.length) ** 4;
        }
        const crack = audio.createBufferSource();
        crack.buffer = buffer;
        const filter = audio.createBiquadFilter();
        filter.type = "highpass";
        filter.frequency.value = 2200;
        const volume = audio.createGain();
        volume.gain.value = 0.6;
        crack.connect(filter).connect(volume).connect(audio.destination);
        crack.start(start);
        for (let i = 0; i < 10; i++) {
            const at = start + 0.02 + Math.random() * 0.5;
            const ring = 0.08 + Math.random() * 0.2;
            const shard = audio.createOscillator();
            const gain = audio.createGain();
            shard.frequency.value = 2500 + Math.random() * 5000;
            gain.gain.setValueAtTime(0.0001, at);
            gain.gain.exponentialRampToValueAtTime(0.1, at + 0.004);
            gain.gain.exponentialRampToValueAtTime(0.0001, at + ring);
            shard.connect(gain).connect(audio.destination);
            shard.start(at);
            shard.stop(at + ring + 0.02);
        }
    });
}

// The table, on felt: each player at their place (bottom, left, top, right) with their name, what `facts(seat)` gives
// (e.g. tricks won) and the card they played to the trick shown; the player whose turn it is (`turn`, or null) is
// outlined. The card of `arrived` (see trickArrival) slides in from its player's side.
function trickTable(game, state, view, { turn = null, facts = () => [], arrived = null } = {}) {
    const trick = shownTrick(game);
    const places = ["trick-bottom", "trick-left", "trick-top", "trick-right"];
    return el("div", "trick-table", ...tableSeats(view).map((seat, i) => {
        const played = trick.cards.find((c) => c.seat === seat);
        const card = played ? cardElement(played.card) : el("span", "card trick-no-card");
        card.classList.toggle("won", played !== undefined && trick.winnerSeat === seat);
        if (played && arrived?.seat === seat) animateSince(card, "arrive", arrived.at, TRICK_ARRIVE_MS);
        const player = el("div", "trick-player", seatLabel(state, seat, view), ...facts(seat));
        player.classList.toggle("turn", turn === seat);
        return el("div", `trick-place ${places[i]}`, player, card);
    }));
}

// The table (see styles.css) is as high as the room above the bottom of the user's first hand allows (for observers,
// above the bottom of the screen), at least one card high and at most as high as it is wide; its cards are as large as
// that height allows, at most half as wide as a quarter of the table, between 16 and 40 pixels (their font size). The
// left and right players' names go above their cards when there is room, otherwise beside them, and run further
// towards the middle when they pass under the top player's card and name (roomy); when a name does not fit, every name
// is left out.
const TRICK_CARD_HEIGHT = 3.9;

// On a TV, the height the trick's table can take: its panel's, less what else is in the panel.
function tvTrickRoom(table) {
    const panel = table.closest(".rp-top");
    const size = (element, ...properties) => {
        const style = getComputedStyle(element);
        return properties.reduce((sum, property) => sum + (parseFloat(style[property]) || 0), 0);
    };
    // The table's own element in the panel counts only for what it adds around the table.
    const others = [...panel.children].filter((child) => child.offsetHeight > 0).reduce((sum, child) =>
        sum + child.offsetHeight - (child.contains(table) ? table.offsetHeight : 0) + size(child, "marginTop", "marginBottom"), 0);
    return panel.clientHeight - size(panel, "paddingTop", "paddingBottom") - others;
}

function fitTrickTable() {
    const table = document.querySelector("#game-screen .trick-table");
    if (!table || $("game-screen").hidden) return;
    table.classList.remove("names-above", "roomy", "icons-only");
    const below = document.querySelector("#game-screen .rp-hand") ?? table.closest(".rp-top");
    const room = tvDisplay ? tvTrickRoom(table) : table.offsetHeight + screenBottom() - 4 - (below.getBoundingClientRect().bottom + scrollY);
    const size = Math.max(16, Math.min(40, room / TRICK_CARD_HEIGHT, table.clientWidth / 8 / 2.6));
    const height = Math.max(TRICK_CARD_HEIGHT * size, Math.min(room, table.clientWidth));
    table.style.setProperty("--trick-card", `${size}px`);
    table.style.setProperty("--trick-height", `${height}px`);
    const names = [...table.querySelectorAll(".trick-player")];
    const nameHeight = Math.max(0, ...names.map((name) => name.offsetHeight));
    const above = (height - TRICK_CARD_HEIGHT * size) / 2 - nameHeight - 6;
    if (above >= 0) table.classList.add("names-above");
    if (above >= Math.max(TRICK_CARD_HEIGHT * size, nameHeight) + 4) table.classList.add("roomy");
    const cut = names.some((name) => name.scrollWidth > name.clientWidth
        || [...name.querySelectorAll(".seat-label-name")].some((label) => label.scrollWidth > label.clientWidth));
    if (cut) table.classList.add("icons-only");
}

addFitter(fitTrickTable);

// On a TV the table has what the rest of its panel leaves, so it is fitted again when the rest changes size.
if (tvDisplay) {
    const observer = new ResizeObserver(() => requestAnimationFrame(fitTrickTable));
    for (const part of document.querySelectorAll("#game-screen > .rp-top, #game-screen > .rp-top > :not([id$='-table'])")) observer.observe(part);
}

// One of the user's hands, in a box as in Rich Man, Poor Man that glows while `myTurn`: its `cards` (by default the
// hand's, sorted by the server; while `active`, those `canPick(card)` allows are buttons calling `onPick(card)`, and the
// others are greyed; the `chosen` ones are raised and those the hand lists as `drawn` starred), and under them `foot`
// (e.g. buttons).
function trickHand(state, view, hand, { cards = hand.cards, myTurn = false, active = false, canPick = () => false, chosen = [], onPick = () => {}, foot = [] }) {
    const isDrawn = drawnMarker(hand.drawn);
    const slots = cards.map((card) => {
        const face = cardElement(card);
        face.classList.toggle("chosen", chosen.includes(card));
        face.classList.toggle("just-drawn", isDrawn(card));
        if (!active) {
            return el("span", "rp-slot", face);
        }
        if (!canPick(card)) {
            face.classList.add("unplayable");
            return el("span", "rp-slot", face);
        }
        const button = el("button", "rp-card", face);
        button.type = "button";
        button.setAttribute("aria-pressed", String(chosen.includes(card)));
        button.addEventListener("click", () => onPick(card));
        return el("span", "rp-slot", button);
    });
    const panel = el("div", `my-hand rp-hand trick-hand${myTurn ? " my-turn" : ""}`, el("div", "card-row rp-cards", ...slots));
    if (foot.length > 0) {
        panel.append(el("div", "trick-hand-foot", ...foot));
    }
    return panel;
}

// After a hand: a line per player (or team) with `who` (e.g. seat labels), `tags` ([text, class] pairs such as
// ["🏆 Winner", "finished"]) and `points` (e.g. "+5 · 32").
function trickResult(rows) {
    return rows.map((row) => el("div", "trick-result-row",
        el("span", "trick-result-who", ...row.who),
        el("span", "trick-result-tags", ...(row.tags ?? []).map(([text, className]) => el("span", `rp-tag ${className}`, text))),
        el("span", "trick-result-points", row.points)));
}

// The players' table under the hands: until a player shows or hides it (remembered on this device under `key`), hidden
// on phones and shown on computers. Observers always see it.
function trickTableShown(key) {
    const saved = localStorage.getItem(key);
    return saved === null ? !trickNarrowScreen.matches : saved === "1";
}

// Fills the players' table: `head` (e.g. the hand number) and its Show / Hide table button, then `items` (the players'
// lines), shown as `trickTableShown` says. `ids` are the elements' ids: { head, toggle, body, players }.
function renderTrickTable(view, key, ids, head, items) {
    const shown = !view.isPlayer || trickTableShown(key);
    $(ids.head).textContent = head;
    $(ids.toggle).hidden = !view.isPlayer;
    $(ids.toggle).textContent = t(shown ? "Hide table" : "Show table");
    $(ids.body).hidden = !shown;
    $(ids.players).replaceChildren(...items);
}

// Shows or hides the players' table on this device, then redraws the page with `refresh`.
function wireTrickTable(key, toggleId, refresh) {
    $(toggleId).addEventListener("click", () => {
        localStorage.setItem(key, trickTableShown(key) ? "0" : "1");
        refresh();
    });
    trickNarrowScreen.addEventListener("change", refresh);
}

// A button for a hand's foot.
function trickButton(text, onClick, className = "") {
    const button = el("button", className, text);
    button.type = "button";
    button.addEventListener("click", onClick);
    return button;
}
