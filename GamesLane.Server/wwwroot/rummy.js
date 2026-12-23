"use strict";

// Tile Rummy and Classic Rummy, which share this page, each at its own address (GAME_PAGES), with playing cards, or in
// Tile Rummy with tiles (the "Play with" option, game.tiles), side by side. Sets of 3 or more cards (runs of one suit in
// a row, the ace low, or also high with the option; groups of one rank) lie on the table with the cards overlapping,
// each showing its corner. Tile Rummy: each player in turn changes the table with cards from their hand, and may move
// cards between sets once they have made their first play; or they draw a card. Classic Rummy: each player draws from
// the deck or takes the discard pile's top card, lays down sets and adds to the sets on the table, then discards. The changes of the player to play show to everyone as they make them (the
// draft). Each player's own hand comes in view.private. On the user's turn, a card can be dragged from the hand to a
// set, or from the table to another set (in Classic, from the hand onto the discard pile to discard it); tapping a card
// and then its destination works too. Cards are text such as
// "7♥#2" or "JOKER#1": the card (drawn by pieceElement) and its copy.

const NEW_SET = -1;
const TO_HAND = -2;
const DISCARD = "discard";
const TABLE_SHOWN_KEY = "rummy.tableShown";
const SORT_KEY = "rummy.sort";
const TABLE_IDS = { head: "rummy-round", toggle: "rummy-toggle-table", body: "rummy-table-body", players: "rummy-scores" };
const RANKS = { A: 1, J: 11, Q: 12, K: 13 };
const SUITS = "♣♦♥♠";
// The page's game, from its address. The page is written for Tile Rummy; Classic Rummy changes its name and picture.
const RUMMY_TYPE = location.pathname === GAME_PAGES.ClassicRummy ? "ClassicRummy" : "TileRummy";
if (RUMMY_TYPE === "ClassicRummy") {
    document.title = `${GAME_TITLES.ClassicRummy} - GamesLane`;
    document.querySelector(".session-name").textContent = t(GAME_TITLES.ClassicRummy);
    document.querySelector(".session-art").src = "images/games/classic-rummy.svg";
}

// The card picked up by the user: its seat and card.
let picked = { seat: null, card: null };
let suppressClick = false;
let currentGame = null;
let countdown = 0;
// The last second of the turn timer that ticked, so each ticks once.
let tickedSecond = null;

const playerOf = (game, seat) => game.players.find((p) => p.seat === seat);
const myHands = (game, view) => (view.private?.hands ?? []).filter((h) => playerOf(game, h.seat));
const faceOf = (card) => card.split("#")[0];
const isJoker = (card) => faceOf(card) === "JOKER";
const rankOf = (card) => RANKS[faceOf(card).slice(0, -1)] ?? Number(faceOf(card).slice(0, -1));
// What a tile shows for a card: J, Q, K and A as letters, or with the "Numbers 11, 12, 13" option (game.values "Tile") as 11, 12, 13
// and 1.
const tileRank = (card) => (currentGame?.values === "Tile" ? String(rankOf(card)) : faceOf(card).slice(0, -1));
const cardName = (card) => (isJoker(card) ? t("Joker") : currentGame?.tiles ? `${tileRank(card)}${faceOf(card).slice(-1)}` : faceOf(card));
const isClassic = (game) => game.style === "Classic";

function send(method, ...args) {
    picked = { seat: null, card: null };
    call(method, rummy.sessionId, ...args).catch(() => {});
}

// A text that says "card", saying "tile" instead. English swaps the word; the other languages have the whole text again,
// under "Tiles: " and the text with cards (a text without one there does not say "card" in that language).
function tileText(text, values) {
    const table = TRANSLATIONS[language.code];
    if (!table) return t(text.replace(/\{\w+\}|\bcard|\bCard/g, (word) => ({ card: "tile", Card: "Tile" })[word] ?? word), values);
    return t(table[`Tiles: ${text}`] ? `Tiles: ${text}` : text, values);
}

// A game text, in tiles when the game shows tiles.
const words = (text, values) => (currentGame?.tiles ? tileText(text, values) : t(text, values));

// A text from the server (an error, or an option's) in tiles, e.g. "14 cards" as "14 tiles".
function tileServerText(text) {
    const count = /^(\d+) cards$/.exec(text ?? "");
    if (count) return tileText("{n} cards", { n: count[1] });
    const table = TRANSLATIONS[language.code];
    return !text || (table && !table[`Tiles: ${text}`]) ? translateServerText(text) : tileText(text);
}

serverMessageText = (text) => (currentGame?.tiles ? tileServerText(text) : translateServerText(text));

// The options follow the look chosen in them (Tile Rummy); the look's own choices always say what they are.
optionText = (text, option, values) => (values.look === "Tiles" && option.key !== "look" ? tileServerText(text) : translateServerText(text));

// A card as the game shows it: a playing card, or a tile with its number or letter (tileRank) over its suit, in the suit's
// color. Without a face, a face-down one.
function pieceElement(face) {
    if (!currentGame?.tiles) return cardElement(face);
    const tile = el("span", "card rummy-tile");
    if (!face) {
        tile.classList.add("empty");
        return tile;
    }
    tile.setAttribute("role", "img");
    tile.setAttribute("aria-label", cardName(face));
    if (isJoker(face)) {
        tile.append(el("span", "joker-logo"));
        return tile;
    }
    const suit = face.slice(-1);
    tile.classList.add(SUIT_CLASSES[suit]);
    tile.append(el("span", "rummy-tile-number", tileRank(face)), suitShape(suit, "rummy-tile-suit"));
    return tile;
}

// Cards overlapping in a row (tiles: side by side), each showing its corner and the last one in full; `button(card, face)` may make a card
// a button.
function cardRow(className, cards, { marked = new Set(), drawn = new Set(), button = null } = {}) {
    return el("div", `rummy-cards ${className}${currentGame?.tiles ? " tiles" : ""}`, ...cards.map((card) => {
        const face = pieceElement(faceOf(card));
        face.classList.toggle("rummy-new", marked.has(card));
        face.classList.toggle("just-drawn", drawn.has(card));
        face.classList.toggle("chosen", picked.card === card);
        return el("span", "rummy-slot", button ? button(card, face) : face);
    }));
}

// A copy of a dragged card, over the page where the card is, which follows the pointer until the card is dropped.
function dragGhost(face) {
    const rect = face.getBoundingClientRect();
    const ghost = face.cloneNode(true);
    ghost.classList.remove("chosen");
    ghost.classList.add("rummy-drag-ghost");
    Object.assign(ghost.style, { left: `${rect.left}px`, top: `${rect.top}px`, fontSize: getComputedStyle(face).fontSize });
    document.body.append(ghost);
    return ghost;
}

// A card the user can pick up by a tap or drag to a set, a new set, their hand or (Classic) the discard pile.
function cardButton(card, face, hand, onPick) {
    const button = el("button", "rp-card", face);
    button.type = "button";
    button.setAttribute("aria-label", t("Pick up {card}", { card: cardName(card) }));
    button.addEventListener("pointerdown", (event) => {
        if (event.button !== 0 || !event.isPrimary) return;

        const pointerId = event.pointerId;
        const startX = event.clientX;
        const startY = event.clientY;
        let dragging = false;
        let ghost = null;
        const cleanup = () => {
            removeEventListener("pointermove", move);
            removeEventListener("pointerup", up);
            removeEventListener("pointercancel", cancel);
            button.classList.remove("rummy-dragging-card");
            ghost?.remove();
        };
        const move = (e) => {
            if (e.pointerId !== pointerId) return;
            if (!dragging && Math.hypot(e.clientX - startX, e.clientY - startY) < 8) return;
            if (!dragging) {
                dragging = true;
                picked = { seat: hand.seat, card };
                button.classList.add("rummy-dragging-card");
                ghost = dragGhost(face);
            }
            ghost.style.transform = `translate(${e.clientX - startX}px, ${e.clientY - startY}px)`;
            e.preventDefault();
        };
        const cancel = (e) => {
            if (e.pointerId !== pointerId) return;
            cleanup();
            if (dragging) {
                picked = { seat: null, card: null };
                rummy.refresh();
            }
        };
        const up = (e) => {
            if (e.pointerId !== pointerId) return;
            cleanup();
            if (!dragging) return;

            suppressClick = true;
            setTimeout(() => { suppressClick = false; }, 0);
            const target = document.elementFromPoint(e.clientX, e.clientY)?.closest("[data-rummy-target]");
            const destination = target?.dataset.rummyTarget;
            const discarding = destination === DISCARD && hand.cards.includes(card);
            if (destination === undefined || (destination === DISCARD && !discarding)) {
                picked = { seat: null, card: null };
                rummy.refresh();
                return;
            }
            if (discarding) send("DiscardRummyCard", hand.seat, card);
            else send("MoveRummyCard", hand.seat, card, Number(destination));
        };

        addEventListener("pointermove", move, { passive: false });
        addEventListener("pointerup", up);
        addEventListener("pointercancel", cancel);
    });
    button.addEventListener("click", (event) => {
        event.stopPropagation();
        if (suppressClick) {
            event.preventDefault();
            event.stopImmediatePropagation();
            suppressClick = false;
            return;
        }
        onPick(card);
    });
    return button;
}

document.addEventListener("click", (event) => {
    if (!suppressClick || event.detail === 0) return;
    event.preventDefault();
    event.stopImmediatePropagation();
    suppressClick = false;
}, true);

// The hand to play now, if the user holds it.
const handToPlay = (game, view) => (game.phase === "Playing" ? myHands(game, view).find((h) => h.seat === game.turn) ?? null : null);

// Whether the hand to play may change the table now (in Classic, once it has drawn).
const canChange = (game, hand) => Boolean(hand) && (!isClassic(game) || game.hasDrawn);

function pick(hand, card) {
    picked = picked.card === card ? { seat: null, card: null } : { seat: hand.seat, card };
    rummy.refresh();
}

function place(hand, target) {
    if (picked.card && picked.seat === hand.seat) send("MoveRummyCard", hand.seat, picked.card, target);
}

// The status line: 👉 when the viewer must act, ⏳ while they wait, 🏁 after a round and 🏆 for the winners.
function statusText(game, state, view) {
    if (game.phase === "GameOver") {
        return `🏆 ${game.winners.map((seat) => aboutSeat(state, view, seat, "You win!", "{name} wins!")).join(" ")}`;
    }
    if (game.phase === "RoundOver") {
        return `🏁 ${t("Round {n} is over", { n: game.roundNumber })}`;
    }
    const hand = handToPlay(game, view);
    if (!hand) {
        return `⏳ ${t("Waiting for {name}", { name: trickPlayerName(state, game.turn) })}`;
    }
    const prefix = view.mySeats.length > 1 ? `${trickPlayerName(state, hand.seat)}: ` : "";
    const action = isClassic(game)
        ? (!game.hasDrawn ? words("Draw from the deck, or take the top card of the discard pile")
            : picked.card ? words("Tap a set or New set to play the card, or the discard pile to discard it")
            : words("Lay down sets or add to them, then discard a card"))
        : picked.card ? words("Tap a set, New set or your hand to put the card there")
        : game.changed ? t("Change the table, then end your turn")
        : game.deck > 0 ? words("Play cards from your hand, or draw a card")
        : words("Play cards from your hand, or pass");
    return `👉 ${prefix}${action}`;
}

// What the player to play is doing, or what happened in the last turn, in a sentence.
function messageText(game, state, view) {
    if (game.phase !== "Playing") return "";
    const name = trickPlayerName(state, game.turn);
    if (!view.isMe(game.turn) && game.changed) return t("{name} is changing the table…", { name });
    if (!view.isMe(game.turn) && game.hasDrawn) {
        return game.tookDiscard ? words("{name} took {card} from the discard pile", { name, card: cardName(game.tookDiscard) })
            : words("{name} drew a card", { name });
    }
    const action = game.lastAction;
    if (!action) return "";
    const say = (you, other, values) => aboutSeat(state, view, action.seat, you, other, values, words);
    const values = { n: action.cards, card: action.discard ? cardName(action.discard) : "" };
    switch (action.kind) {
        case "Played": return plays(say, action, values, "You played", "{name} played");
        case "Drew": return say("You drew a card", "{name} drew a card");
        case "Passed": return say("You passed", "{name} passed");
        case "Discarded": return action.cards > 0
            ? plays(say, action, values, "You played", "{name} played", " and discarded {card}")
            : say("You discarded {card}", "{name} discarded {card}", values);
        case "TimedOut": return timedOutText(action, say, values);
        default: return say("Your turn was skipped", "{name}'s turn was skipped");
    }
}

// A sentence about the cards a player played: "<you> {n} cards<rest>", with "1 card" when there is one.
function plays(say, action, values, you, other, rest = "") {
    const cards = action.cards === 1 ? "1 card" : "{n} cards";
    return say(`${you} ${cards}${rest}`, `${other} ${cards}${rest}`, values);
}

// A timed-out turn: the play kept and the card discarded, or the card taken.
function timedOutText(action, say, values) {
    if (action.cards > 0 && action.discard) {
        return plays(say, action, values, "Your time ran out: you played", "{name}'s time ran out: they played", " and discarded {card}");
    }
    if (action.cards > 0) return plays(say, action, values, "Your time ran out: you played", "{name}'s time ran out: they played");
    if (action.discard) return say("Your time ran out: you discarded {card}", "{name}'s time ran out: they discarded {card}", values);
    if (action.drawn > 0) return say("Your time ran out: you drew a card", "{name}'s time ran out: they drew a card");
    return say("Your time ran out", "{name}'s time ran out");
}

// The sound of a card for every turn ended and every card drawn, once (not when the page opens).
function noticeAction(game, state, view) {
    if (view.changed("action", [state.gameNumber, game.roundNumber, game.actions]) && game.phase === "Playing") {
        playGameSound("card");
    }
}

// The deck, the first play needed, and the turn timer (counting down every second, or with ⏸ while it is paused: the
// player to play is disconnected). On the user's turn, each of its last 10 seconds ticks, a little higher each time.
function renderInfo(game, myTurn) {
    const parts = [t("Deck: {n}", { n: game.deck })];
    const turnPlayer = playerOf(game, game.turn);
    if (game.phase === "Playing" && game.opening > 0 && turnPlayer && !turnPlayer.opened) {
        parts.push(t("First play: {n} of {total} points", { n: game.draftValue, total: game.opening }));
    }
    if (game.phase === "Playing" && game.openingRequiresRun && turnPlayer && !turnPlayer.opened) {
        parts.push(t("Your first play must include a run"));
    }
    const ends = game.phase === "Playing" && game.turnEndsAt ? Date.parse(game.turnEndsAt) : null;
    const paused = game.phase === "Playing" ? game.turnPausedSeconds ?? null : null;
    const tick = () => {
        const left = paused ?? (ends === null ? null : Math.max(0, Math.ceil((ends - Date.now()) / 1000)));
        const clock = left === null ? "" : `${Math.floor(left / 60)}:${String(left % 60).padStart(2, "0")}`;
        const timer = left === null ? [] : [`${paused === null ? "⏱" : "⏸"} ${clock}`];
        $("rummy-info").textContent = [...parts, ...timer].join(" · ");
        $("rummy-info").classList.toggle("hurry", paused === null && left !== null && left <= 10);
        const second = `${ends}:${left}`;
        if (myTurn && paused === null && left >= 1 && left <= 10 && second !== tickedSecond) {
            tickedSecond = second;
            playSound((audio, at) => GAME_SOUNDS.tick(audio, at, 10 - left));
        }
    };
    clearInterval(countdown);
    tick();
    if (ends !== null) countdown = setInterval(tick, 1000);
}

// Classic: the deck (face down, with its count) and the discard pile's top card. On the user's turn before drawing,
// both are buttons to draw from; with a card picked from the hand, the discard pile is a button to discard it, and once
// the user has drawn, a card can be dragged from the hand onto it.
function renderPiles(game, view) {
    const piles = $("rummy-piles");
    piles.hidden = !isClassic(game) || game.phase !== "Playing";
    if (piles.hidden) return;
    const hand = handToPlay(game, view);
    const pile = (face, label, enabled, onTap) => {
        const button = el("button", "rummy-pile", face, el("span", "rummy-pile-label", label));
        button.type = "button";
        button.disabled = !enabled;
        button.addEventListener("click", onTap);
        return button;
    };
    const discarding = hand?.canDiscard && picked.card && hand.cards.includes(picked.card);
    const top = game.discard ? pieceElement(faceOf(game.discard)) : el("span", "card yaniv-no-card");
    const discardPile = pile(top, discarding ? t("Discard {card}", { card: cardName(picked.card) }) : t("Discard pile"),
        Boolean(hand?.canTakeDiscard || discarding),
        () => (discarding ? send("DiscardRummyCard", hand.seat, picked.card) : send("DrawRummyCard", hand.seat, true)));
    if (hand?.canDiscard) discardPile.dataset.rummyTarget = DISCARD;
    piles.replaceChildren(
        pile(pieceElement(), t("Deck: {n}", { n: game.deck }), Boolean(hand?.canDraw), () => send("DrawRummyCard", hand.seat, false)),
        discardPile);
}

// The cards on the table to outline: those played in the current draft, or until the player to play does something (changes
// the table, or draws), those the turn before played.
function markedCards(game) {
    if (game.changed) return game.played;
    const acted = game.phase === "Playing" && game.hasDrawn;
    const action = game.lastAction;
    return !acted && action?.cards > 0 && action.kind !== "Drew" ? game.lastPlayed : [];
}

// The sets on the table, each a row of overlapping cards: the cards just played are outlined in gold (markedCards), and
// unfinished sets in red. While the user may change the table, each card is a button to pick it up, and with a card
// picked each set is a place to put it, with New set after them.
function renderTable(game, state, view) {
    const hand = handToPlay(game, view);
    const changing = canChange(game, hand);
    const marked = new Set(markedCards(game));
    const drawn = new Set(myHands(game, view).flatMap((playerHand) => playerHand.drawn));
    const sets = game.table.map((set, index) => {
        const button = changing
            ? (card, face) => cardButton(card, face, hand, (tapped) => (picked.card && picked.card !== tapped ? place(hand, index) : pick(hand, tapped)))
            : null;
        const row = cardRow("rummy-set", set.cards, { marked, drawn, button });
        row.classList.toggle("invalid", !set.valid);
        if (changing) row.dataset.rummyTarget = String(index);
        if (changing && picked.card) {
            row.classList.add("target");
            row.addEventListener("click", () => place(hand, index));
        }
        return row;
    });
    if (changing) $("rummy-table").dataset.rummyTarget = String(NEW_SET);
    else delete $("rummy-table").dataset.rummyTarget;
    if (changing && picked.card) {
        const newSet = trickButton(`＋ ${t("New set")}`, () => place(hand, NEW_SET), "small rummy-new-set");
        newSet.dataset.rummyTarget = String(NEW_SET);
        sets.push(newSet);
    }
    if (sets.length === 0) sets.push(el("p", "rummy-empty", t("No sets on the table yet")));
    $("rummy-table").replaceChildren(...sets);
}

// The user's hand, sorted by rank or by suit as they choose (remembered on this device).
function sortedHand(cards) {
    const bySuit = localStorage.getItem(SORT_KEY) === "suit";
    const key = (card) => {
        if (isJoker(card)) return [99, 99];
        const suit = SUITS.indexOf(faceOf(card).slice(-1));
        return bySuit ? [suit, rankOf(card)] : [rankOf(card), suit];
    };
    return [...cards].sort((a, b) => key(a)[0] - key(b)[0] || key(a)[1] - key(b)[1] || a.localeCompare(b));
}

// A secondary button with its `label`, and the `icon` it shows instead when the hand's buttons do not fit on one line
// with their names (see fitRummyButtons); the label stays its name for screen readers and in its tooltip.
function iconButton(icon, label, onClick, className = "secondary") {
    const button = trickButton("", onClick, `${className} rummy-icon-button`);
    button.replaceChildren(el("span", "rummy-button-icon", icon), el("span", "rummy-button-text", label));
    button.setAttribute("aria-label", label);
    button.title = label;
    return button;
}

// One of the user's hands: its cards, overlapping (on its turn, buttons to pick up; tapping the hand with a table card
// picked puts it back, if it came from the hand this turn), the sort button, and on its turn the turn's buttons. Sort
// (↕♠ to sort by suit, ↕7 by rank), Undo (↶) and Reset (⟲) show their icons only when the names do not fit.
function handPanel(game, state, view, hand) {
    const myTurn = game.phase === "Playing" && game.turn === hand.seat;
    const button = myTurn && (canChange(game, hand) || hand.canDiscard) ? (card, face) => cardButton(card, face, hand, (tapped) => pick(hand, tapped)) : null;
    const drawn = new Set(hand.drawn);
    const cards = cardRow("rummy-hand-cards", sortedHand(hand.cards), { drawn, button });
    if (canChange(game, hand)) cards.dataset.rummyTarget = String(TO_HAND);
    if (myTurn && picked.seat === hand.seat && picked.card && !hand.cards.includes(picked.card)) {
        cards.classList.add("target");
        cards.addEventListener("click", () => place(hand, TO_HAND));
    }
    const bySuit = localStorage.getItem(SORT_KEY) === "suit";
    const sort = iconButton(bySuit ? "↕7" : "↕♠", bySuit ? t("Sort by rank") : t("Sort by suit"), () => {
        localStorage.setItem(SORT_KEY, bySuit ? "rank" : "suit");
        rummy.refresh();
    }, "secondary small");
    const panel = el("div", `my-hand rp-hand rummy-hand${myTurn ? " my-turn" : ""}`, cards);
    const foot = [sort];
    if (myTurn) {
        if (game.canUndo) foot.push(iconButton("↶", t("Undo"), () => send("UndoRummyMove", hand.seat)));
        if (game.canUndo) foot.push(iconButton("⟲", t("Reset"), () => send("ResetRummyTurn", hand.seat)));
        if (!isClassic(game) && hand.canDraw) foot.push(trickButton(words("Draw a card"), () => send("DrawRummyCard", hand.seat, false)));
        if (hand.canPass) foot.push(trickButton(t("Pass"), () => send("DrawRummyCard", hand.seat, false)));
        if (hand.canEndTurn) foot.push(trickButton(t("End turn"), () => send("EndRummyTurn", hand.seat)));
    }
    panel.append(el("div", "trick-hand-foot", ...foot));
    return panel;
}

// After a round: each player's cards left with what they count for, who went out (Rummy!) or had the lowest after
// the cards ran out, the points gained or lost and the score.
function renderResult(game, state, view) {
    const result = game.lastResult;
    const shown = game.phase !== "Playing" && result && result.round === game.roundNumber;
    $("rummy-result").hidden = !shown;
    $("rummy-result").replaceChildren(...(shown ? trickResult(result.players.map((p) => ({
        who: [seatLabel(state, p.seat, view), el("span", "card-row small", ...p.cards.map((c) => pieceElement(faceOf(c)))),
            el("span", "rp-tag", t("Left: {n}", { n: p.penalty }))],
        tags: [
            ...(result.winnerSeat === p.seat ? [[t("Rummy!"), "finished"]] : []),
            ...(result.blocked && p.points > 0 ? [[words("Lowest cards"), "finished"]] : []),
            ...(game.winners.includes(p.seat) ? [[`🏆 ${t("Winner")}`, "finished"]] : []),
        ],
        points: `${p.points > 0 ? "+" : ""}${p.points} · ${t("{n} points", { n: p.score })}`,
    }))) : []));
}

// The players' table: its head (the round and the target, or One round), then a line per player: their cards and score,
// the player to play outlined.
function renderScores(game, state, view) {
    const head = [t("Round {n}", { n: game.roundNumber }), game.target ? t("To {n} points", { n: game.target }) : t("One round")].join(" · ");
    renderTrickTable(view, TABLE_SHOWN_KEY, TABLE_IDS, head, game.players.map((p) => {
        const item = el("li", null, el("span", "rp-start", seatLabel(state, p.seat, view)),
            el("span", "rp-end", el("span", "rp-count", tvDisplay ? words(p.cardCount === 1 ? "1 card" : "{n} cards", { n: p.cardCount }) : `${game.tiles ? "🁢" : "🂠"} ${p.cardCount}`), el("strong", "trick-player-score", t("{n} points", { n: p.score }))));
        item.classList.toggle("turn", game.phase === "Playing" && game.turn === p.seat);
        return item;
    }));
}

// On every screen, the table and the user's first hand with its buttons (for observers, the table and the players'
// lines under it) fit: all the cards shrink together (--rummy-fit on the game screen, down to half their size) until no
// set, pile or hand is wider than its place and the bottom of the hand (or of the players' lines) is above the bottom
// of the screen. Below half, the page scrolls. A TV's cards start twice as large (see .tv-display .rummy-cards in
// styles.css), so they shrink down to a quarter.
const RUMMY_MIN_FIT = 0.5;
const RUMMY_TV_MIN_FIT = 0.25;

// The hand's buttons keep their names while they fit at this size or more; below it, the icons replace the names.
const RUMMY_NAMES_MIN_FIT = 0.85;

// The largest factor, from 1 down to `min`, set as `property` on `element`, at which `fits()`. Returns whether one did;
// otherwise `min` is set.
function shrinkToFit(element, property, fits, min = RUMMY_MIN_FIT) {
    element.style.removeProperty(property);
    if (fits()) return true;
    let low = min;
    let high = 1;
    element.style.setProperty(property, String(low));
    if (!fits()) return false;
    while (high - low > 0.02) {
        const fit = (low + high) / 2;
        element.style.setProperty(property, String(fit));
        if (fits()) low = fit; else high = fit;
    }
    element.style.setProperty(property, String(low));
    return true;
}

// Each hand's buttons stay on one line, no wider than the hand: with their names, shrinking a little (--rummy-foot-fit,
// down to RUMMY_NAMES_MIN_FIT); if they still do not fit, Sort, Undo and Reset show their icons instead (class
// `icons`), and the buttons shrink as much as needed, down to RUMMY_MIN_FIT.
function fitRummyButtons() {
    document.querySelectorAll("#rummy-hands .trick-hand-foot").forEach((foot) => {
        const fits = () => {
            const line = foot.getBoundingClientRect();
            return [...foot.children].every((button) => {
                const place = button.getBoundingClientRect();
                return place.left >= line.left - 0.5 && place.right <= line.right + 0.5;
            });
        };
        foot.classList.remove("icons");
        if (shrinkToFit(foot, "--rummy-foot-fit", fits, RUMMY_NAMES_MIN_FIT)) return;
        foot.classList.add("icons");
        shrinkToFit(foot, "--rummy-foot-fit", fits);
    });
}

function fitRummy() {
    const screen = $("game-screen");
    if (screen.hidden) return;
    const bottom = screen.querySelector(".rummy-hand") ?? $("rummy-scores");
    const rows = [$("rummy-piles"), $("rummy-table"), ...screen.querySelectorAll(".rummy-hand-cards")];
    // On a TV the table fills the part of the screen beside the players' column, and must fit in it.
    const top = screen.querySelector(".rp-top");
    const fitsHeight = () => tvDisplay ? top.scrollHeight <= top.clientHeight + 1 : bottom.getBoundingClientRect().bottom + scrollY <= screenBottom() - 4;
    shrinkToFit(screen, "--rummy-fit", () => rows.every((row) => row.scrollWidth <= row.clientWidth + 1) && fitsHeight(),
        tvDisplay ? RUMMY_TV_MIN_FIT : RUMMY_MIN_FIT);
}

addFitter(fitRummyButtons);
addFitter(fitRummy);

if (tvDisplay) setUpTvPanels(document.querySelector("#game-screen > .rp-table"), document.querySelector("#game-screen > .rp-top"));

const rummy = startSessionPage(RUMMY_TYPE, (game, state, view) => {
    currentGame = game;
    const hand = handToPlay(game, view);
    const reachable = hand && (hand.cards.includes(picked.card) || game.table.some((s) => s.cards.includes(picked.card)));
    if (!reachable) picked = { seat: null, card: null };
    $("status").textContent = statusText(game, state, view);
    noticeAction(game, state, view);
    renderInfo(game, Boolean(hand));
    renderPiles(game, view);
    renderTable(game, state, view);
    const message = messageText(game, state, view);
    $("rummy-message").textContent = message;
    $("rummy-message").hidden = !message;
    renderResult(game, state, view);
    $("rummy-hands").replaceChildren(...myHands(game, view).map((h) => handPanel(game, state, view, h)));
    renderScores(game, state, view);
    $("next-round").hidden = !(view.isPlayer && game.phase === "RoundOver");
});

$("next-round").addEventListener("click", () => send("NextRound", currentGame?.roundNumber ?? 0));
wireTrickTable(TABLE_SHOWN_KEY, TABLE_IDS.toggle, () => rummy.refresh());
