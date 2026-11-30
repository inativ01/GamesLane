"use strict";

// Tile Rummy: each player in turn changes the table (sets of 3 or more tiles: runs of one color, groups of one number)
// with tiles from their rack, and may move tiles between sets once they have made their first play. Their changes show
// to everyone as they make them (the draft), until they end their turn; or they draw a tile. Each player's own rack
// comes in view.private. On the user's turn, a tile is tapped (in the rack or on the table) to pick it up, then a set,
// New set or the rack to put it there. Tiles are text such as "R7-1" (color letter K, B, R or O; number; copy) or "J-2".

const NEW_SET = -1;
const TO_RACK = -2;
const TABLE_SHOWN_KEY = "rummy.tableShown";
const SORT_KEY = "rummy.sort";
const TABLE_IDS = { head: "rummy-round", toggle: "rummy-toggle-table", body: "rummy-table-body", players: "rummy-scores" };
const COLORS = { K: "black", B: "blue", R: "red", O: "orange" };
const COLOR_ORDER = "KBRO";

// The tile picked up by the user: its seat and tile.
let picked = { seat: null, tile: null };
let currentGame = null;
let countdown = 0;

const playerOf = (game, seat) => game.players.find((p) => p.seat === seat);
const myHands = (game, view) => (view.private?.hands ?? []).filter((h) => playerOf(game, h.seat));
const parseTile = (text) => (text.startsWith("J") ? { joker: true, number: 0, color: "" } : { joker: false, number: Number(text.slice(1).split("-")[0]), color: text[0] });

function send(method, ...args) {
    picked = { seat: null, tile: null };
    call(method, rummy.sessionId, ...args).catch(() => {});
}

// A tile: its number in its color, or the joker's face.
function rummyTile(text) {
    const tile = parseTile(text);
    const face = el("span", `rummy-tile ${tile.joker ? "joker" : COLORS[tile.color]}`, tile.joker ? "☺" : String(tile.number));
    face.setAttribute("role", "img");
    face.setAttribute("aria-label", tile.joker ? t("Joker") : text.split("-")[0]);
    return face;
}

// The hand to play now, if the user holds it.
const handToPlay = (game, view) => (game.phase === "Playing" ? myHands(game, view).find((h) => h.seat === game.turn) ?? null : null);

function pick(hand, tile) {
    picked = picked.tile === tile ? { seat: null, tile: null } : { seat: hand.seat, tile };
    rummy.refresh();
}

function place(hand, target) {
    if (picked.tile && picked.seat === hand.seat) send("MoveRummyTile", hand.seat, picked.tile, target);
}

// The status line: 👉 when the viewer must act, ⏳ while they wait, 🏁 after a round and 🏆 for the winners.
function statusText(game, state, view) {
    if (game.phase === "GameOver") {
        return `🏆 ${game.winners.map((seat) => aboutSeat(state, view, seat, "You win!", "{name} wins!")).join(" ")}`;
    }
    if (game.phase === "RoundOver") {
        return `🏁 ${t("Round {n} is over.", { n: game.roundNumber })}`;
    }
    const hand = handToPlay(game, view);
    if (!hand) {
        return `⏳ ${t("Waiting for {name}", { name: trickPlayerName(state, game.turn) })}`;
    }
    const prefix = view.mySeats.length > 1 ? `${trickPlayerName(state, hand.seat)}: ` : "";
    const action = picked.tile ? t("Tap a set, New set or your rack to put the tile there.")
        : game.changed ? t("Change the table, then end your turn.")
        : game.pool > 0 ? t("Play tiles from your rack, or draw a tile.")
        : t("Play tiles from your rack, or pass.");
    return `👉 ${prefix}${action}`;
}

// What the player to play is doing, or what happened in the last turn, in a sentence.
function messageText(game, state, view) {
    if (game.phase !== "Playing") return "";
    if (game.changed && !view.isMe(game.turn)) {
        return t("{name} is changing the table…", { name: trickPlayerName(state, game.turn) });
    }
    const action = game.lastAction;
    if (!action) return "";
    const say = (you, other, values) => aboutSeat(state, view, action.seat, you, other, values);
    switch (action.kind) {
        case "Played": return say("You played {n} tiles.", "{name} played {n} tiles.", { n: action.tiles });
        case "Drew": return say("You drew a tile.", "{name} drew a tile.");
        case "Passed": return say("You passed.", "{name} passed.");
        case "TimedOut": return say("Your time ran out: you drew {n} tiles.", "{name}'s time ran out: they drew {n} tiles.", { n: action.tiles });
        default: return say("Your turn was skipped.", "{name}'s turn was skipped.");
    }
}

// The sound of tiles set down for every turn ended with a play or a draw, once (not when the page opens).
function noticeAction(game, state, view) {
    if (view.changed("action", [state.gameNumber, game.roundNumber, game.actions]) && game.lastAction
        && ["Played", "Drew", "TimedOut"].includes(game.lastAction.kind)) {
        playGameSound("checker");
    }
}

// The pool, the first play needed, and the turn timer (counting down every second).
function renderInfo(game) {
    const parts = [t("Pool: {n}", { n: game.pool })];
    const turnPlayer = playerOf(game, game.turn);
    if (game.phase === "Playing" && game.opening > 0 && turnPlayer && !turnPlayer.opened) {
        parts.push(t("First play: {n} of {total} points", { n: game.draftValue, total: game.opening }));
    }
    const ends = game.phase === "Playing" && game.turnEndsAt ? Date.parse(game.turnEndsAt) : null;
    const tick = () => {
        const left = ends === null ? null : Math.max(0, Math.ceil((ends - Date.now()) / 1000));
        const timer = left === null ? [] : [`⏱ ${Math.floor(left / 60)}:${String(left % 60).padStart(2, "0")}`];
        $("rummy-info").textContent = [...parts, ...timer].join(" · ");
        $("rummy-info").classList.toggle("hurry", left !== null && left <= 10);
    };
    clearInterval(countdown);
    tick();
    if (ends !== null) countdown = setInterval(tick, 1000);
}

// The players: name, tiles in rack, whether they have made their first play, and whose turn it is.
function renderPlayers(game, state, view) {
    $("rummy-players").replaceChildren(...game.players.map((p) => {
        const item = el("div", "trick-player", seatLabel(state, p.seat, view), el("span", "rp-tag", `🀫 ${p.tileCount}`),
            ...(p.opened || game.opening === 0 ? [] : [el("span", "rp-tag", t("Not opened"))]));
        item.classList.toggle("turn", game.phase === "Playing" && game.turn === p.seat);
        item.dataset.seat = String(p.seat);
        return item;
    }));
}

// The sets on the table: tiles played this turn are marked (from the rack, during the draft; after a turn, those it
// played), and unfinished sets outlined. On the user's turn, each tile is a button to pick it up and each set a place
// to put the picked tile, with New set after them.
function renderTable(game, state, view) {
    const hand = handToPlay(game, view);
    const marked = new Set(game.changed ? game.played : game.lastPlayed);
    const sets = game.table.map((set, index) => {
        const tiles = set.tiles.map((tile) => {
            const face = rummyTile(tile);
            face.classList.toggle("new", marked.has(tile));
            face.classList.toggle("picked", picked.tile === tile);
            if (!hand) return face;
            const button = el("button", "rummy-tile-button", face);
            button.type = "button";
            button.setAttribute("aria-label", t("Pick up {card}", { card: tile }));
            button.addEventListener("click", (event) => {
                event.stopPropagation();
                if (picked.tile && picked.tile !== tile) place(hand, index); else pick(hand, tile);
            });
            return button;
        });
        const row = el("div", "rummy-set", ...tiles);
        row.classList.toggle("invalid", !set.valid);
        if (hand && picked.tile) {
            row.classList.add("target");
            row.addEventListener("click", () => place(hand, index));
        }
        return row;
    });
    if (hand && picked.tile) {
        sets.push(trickButton(`＋ ${t("New set")}`, () => place(hand, NEW_SET), "small rummy-new-set"));
    }
    if (sets.length === 0) sets.push(el("p", "rummy-empty", t("No sets on the table yet.")));
    $("rummy-table").replaceChildren(...sets);
}

// The user's rack, sorted by number or by color as they choose (remembered on this device).
function sortedRack(tiles) {
    const byColor = localStorage.getItem(SORT_KEY) === "color";
    const key = (text) => {
        const tile = parseTile(text);
        return tile.joker ? [9, 99] : byColor ? [COLOR_ORDER.indexOf(tile.color), tile.number] : [tile.number, COLOR_ORDER.indexOf(tile.color)];
    };
    return [...tiles].sort((a, b) => key(a)[0] - key(b)[0] || key(a)[1] - key(b)[1] || a.localeCompare(b));
}

// One of the user's racks: its tiles (on its turn, buttons to pick up; tapping the rack with a table tile picked puts it
// back, if it came from the rack this turn), the sort buttons, and on its turn Undo, Reset, Draw (or Pass) and End turn.
function handPanel(game, state, view, hand) {
    const myTurn = game.phase === "Playing" && game.turn === hand.seat;
    const tiles = sortedRack(hand.tiles).map((tile) => {
        const face = rummyTile(tile);
        face.classList.toggle("picked", picked.seat === hand.seat && picked.tile === tile);
        if (!myTurn) return face;
        const button = el("button", "rummy-tile-button", face);
        button.type = "button";
        button.setAttribute("aria-label", t("Pick up {card}", { card: tile }));
        button.addEventListener("click", (event) => {
            event.stopPropagation();
            pick(hand, tile);
        });
        return button;
    });
    const rack = el("div", "rummy-rack", ...tiles);
    const fromTable = picked.seat === hand.seat && picked.tile && !hand.tiles.includes(picked.tile);
    if (myTurn && fromTable) {
        rack.classList.add("target");
        rack.addEventListener("click", () => place(hand, TO_RACK));
    }
    const byColor = localStorage.getItem(SORT_KEY) === "color";
    const sort = trickButton(byColor ? t("Sort by number") : t("Sort by color"), () => {
        localStorage.setItem(SORT_KEY, byColor ? "number" : "color");
        rummy.refresh();
    }, "secondary small");
    const panel = el("div", `my-hand domino-hand rummy-hand${myTurn ? " my-turn" : ""}`, rack);
    const foot = [sort];
    if (myTurn) {
        if (game.canUndo) foot.push(trickButton(t("Undo"), () => send("UndoRummyMove", hand.seat), "secondary"));
        if (game.canUndo) foot.push(trickButton(t("Reset"), () => send("ResetRummyTurn", hand.seat), "secondary"));
        if (hand.canDraw) foot.push(trickButton(t("Draw a tile"), () => send("DrawRummyTile", hand.seat)));
        if (hand.canPass) foot.push(trickButton(t("Pass"), () => send("DrawRummyTile", hand.seat)));
        if (game.changed) foot.push(trickButton(t("End turn"), () => send("EndRummyTurn", hand.seat)));
    }
    panel.append(el("div", "trick-hand-foot", ...foot));
    return panel;
}

// After a round: each player's tiles left with what they count for, who played their last tile (Rummy!) or had the
// lowest after the pool ran out, the points gained or lost and the score.
function renderResult(game, state, view) {
    const result = game.lastResult;
    const shown = game.phase !== "Playing" && result && result.round === game.roundNumber;
    $("rummy-result").hidden = !shown;
    $("rummy-result").replaceChildren(...(shown ? trickResult(result.players.map((p) => ({
        who: [seatLabel(state, p.seat, view), el("span", "rummy-row small", ...p.tiles.map(rummyTile)),
            el("span", "rp-tag", t("Left: {n}", { n: p.penalty }))],
        tags: [
            ...(result.winnerSeat === p.seat ? [[t("Rummy!"), "finished"]] : []),
            ...(result.blocked && p.points > 0 ? [[t("Lowest tiles"), "finished"]] : []),
            ...(game.winners.includes(p.seat) ? [[`🏆 ${t("Winner")}`, "finished"]] : []),
        ],
        points: `${p.points > 0 ? "+" : ""}${p.points} · ${t("{n} points", { n: p.score })}`,
    }))) : []));
}

// The players' table: its head (the round and the target), then a line per player: their tiles and score.
function renderScores(game, state, view) {
    const head = [t("Round {n}", { n: game.roundNumber }), t("To {n} points", { n: game.target })].join(" · ");
    renderTrickTable(view, TABLE_SHOWN_KEY, TABLE_IDS, head, game.players.map((p) => {
        const item = el("li", null, el("span", "rp-start", seatLabel(state, p.seat, view)),
            el("span", "rp-end", el("span", "rp-count", `🀫 ${p.tileCount}`), el("strong", "trick-player-score", t("{n} points", { n: p.score }))));
        item.classList.toggle("turn", game.phase === "Playing" && game.turn === p.seat);
        return item;
    }));
}

// Confetti for the user's success: winning a round (playing every tile) or the game.
function noticeSuccess(game, state, view) {
    if (game.phase === "GameOver" && game.winners.some((seat) => view.isMe(seat))) {
        celebrate(state, "won");
    } else if (game.phase === "RoundOver" && game.lastResult?.winnerSeat != null && view.isMe(game.lastResult.winnerSeat)) {
        celebrate(state, `round-${game.roundNumber}`);
    }
}

const rummy = startSessionPage("TileRummy", (game, state, view) => {
    currentGame = game;
    const hand = handToPlay(game, view);
    const reachable = hand && (hand.tiles.includes(picked.tile) || game.table.some((s) => s.tiles.includes(picked.tile)));
    if (!reachable) picked = { seat: null, tile: null };
    $("status").textContent = statusText(game, state, view);
    noticeSuccess(game, state, view);
    noticeAction(game, state, view);
    renderPlayers(game, state, view);
    renderInfo(game);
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
