"use strict";

// Dominoes: each player adds a tile matching an open end. Each player's own tiles come in view.private. On top, the
// board; below, the user's hands; at the bottom, the players' table (players can hide it).

const TABLE_SHOWN_KEY = "dominoes.tableShown";
const TABLE_IDS = { head: "dominoes-round", toggle: "dominoes-toggle-table", body: "dominoes-table-body", players: "dominoes-sides" };
// Which of the 3 × 3 spots of a tile's half have a pip.
const PIP_SPOTS = { 0: [], 1: [4], 2: [0, 8], 3: [0, 4, 8], 4: [0, 2, 6, 8], 5: [0, 2, 4, 6, 8], 6: [0, 2, 3, 5, 6, 8],
    7: [0, 2, 3, 4, 5, 6, 8], 8: [0, 1, 2, 3, 5, 6, 7, 8], 9: [0, 1, 2, 3, 4, 5, 6, 7, 8] };

// The tile chosen in a hand that can go to more than one place: its seat and tile.
let chosen = { seat: null, tile: null };
let suppressClick = false;
let currentGame = null;
let currentState = null;
let currentView = null;
let currentLayout = null;

const ends = (text) => text.split("-").map(Number);
const playerOf = (game, seat) => game.players.find((p) => p.seat === seat);
const myHands = (game, view) => (view.private?.hands ?? []).filter((h) => playerOf(game, h.seat));
const sideSeats = (game, side) => game.sideScores[side].seats;
const sideNames = (state, game, side) => sideSeats(game, side).map((seat) => trickPlayerName(state, seat)).join(" & ");

function send(method, ...args) {
    chosen = { seat: null, tile: null };
    call(method, dominoes.sessionId, ...args).catch(() => {});
}

// A tile, its two halves side by side, each with its pips (or its number above 6).
function dominoTile(text) {
    const tile = el("span", "domino", ...ends(text).map((value) => {
        if (!PIP_SPOTS[value]) {
            return el("span", "domino-half number", String(value));
        }
        return el("span", "domino-half", ...Array.from({ length: 9 }, (_, i) => el("span", PIP_SPOTS[value].includes(i) ? "domino-pip on" : "domino-pip")));
    }));
    tile.classList.toggle("double", ends(text)[0] === ends(text)[1]);
    tile.setAttribute("role", "img");
    tile.setAttribute("aria-label", text);
    return tile;
}

// The places the chosen tile of a hand can go, if it is the one chosen.
const chosenTargets = (hand) => (chosen.seat === hand.seat ? hand.moves.filter((m) => m.tile === chosen.tile).map((m) => m.target) : []);

function pickTile(hand, tile) {
    const targets = [...new Set(hand.moves.filter((m) => m.tile === tile).map((m) => m.target))];
    if (targets.length === 1) {
        send("PlayTile", hand.seat, tile, targets[0]);
        return;
    }
    chosen = chosen.seat === hand.seat && chosen.tile === tile ? { seat: null, tile: null } : { seat: hand.seat, tile };
    dominoes.refresh();
}

// The hand to play now, if the user holds it.
const handToPlay = (game, view) => (game.phase === "Playing" ? myHands(game, view).find((h) => h.seat === game.turn) ?? null : null);

// A target button for the chosen tile: "Left end", "Right end" or "Play here".
const targetNames = ["Left end", "Right end", "North end", "South end"];
const targetArrows = ["◀", "▶", "▲", "▼"];
const targetSide = (target, rotated) => rotated ? [2, 3, 1, 0][target] : target;

// The status line: 👉 when the viewer must act, ⏳ while they wait, 🏁 after a round and 🏆 for the winners.
function statusText(game, state, view) {
    if (game.phase === "GameOver") {
        const mine = game.winners.some((side) => sideSeats(game, side).some((seat) => view.isMe(seat)));
        return `🏆 ${game.teams ? (mine ? t("Your team wins the game!") : t("{names} win the game!", { names: game.winners.map((s) => sideNames(state, game, s)).join(", ") }))
            : game.winners.map((side) => aboutSeat(state, view, sideSeats(game, side)[0], "You win!", "{name} wins!")).join(" ")}`;
    }
    if (game.phase === "RoundOver") {
        return `🏁 ${t("Round {n} is over", { n: game.roundNumber })}`;
    }
    const hand = handToPlay(game, view);
    if (!hand) {
        return `⏳ ${t("Waiting for {name}", { name: trickPlayerName(state, game.turn) })}`;
    }
    const prefix = view.mySeats.length > 1 ? `${trickPlayerName(state, hand.seat)}: ` : "";
    const action = hand.moves.length > 0 ? (chosenTargets(hand).length > 0 ? t("Choose where to play {tile}", { tile: chosen.tile }) : t("Play a tile"))
        : hand.canDraw ? t("You cannot play: draw a tile") : t("You cannot play: pass");
    return `👉 ${prefix}${action}`;
}

// What happened in the last action, in a sentence.
function messageText(game, state, view) {
    const action = game.lastAction;
    if (!action || game.phase !== "Playing") return "";
    const say = (you, other, values) => aboutSeat(state, view, action.seat, you, other, values);
    switch (action.kind) {
        case "Played":
            return action.points > 0
                ? say("You played {tile} and scored {n}", "{name} played {tile} and scored {n}", { tile: action.tile, n: action.points })
                : say("You played {tile}", "{name} played {tile}", { tile: action.tile });
        case "Drew": return say("You drew a tile", "{name} drew a tile");
        case "Passed": return say("You passed", "{name} passed");
        default: return say("Your turn was skipped", "{name}'s turn was skipped");
    }
}

// What the last action did, for everyone, once (not when the page opens): a tile played slides from its player to its
// place on the board, and a tile drawn flies face down from the board to its player, each with the sound of a tile set
// down.
const TILE_MOVE_MS = 450;
let placed = { seat: null, tile: null, at: -Infinity };
let drawnBy = null;

function noticeAction(game, state, view) {
    const action = game.lastAction;
    if (!view.changed("action", [state.gameNumber, game.roundNumber, game.actions]) || !action) return;
    if (action.kind === "Played") {
        playGameSound("checker");
        placed = { seat: action.seat, tile: action.tile, at: performance.now() };
    } else if (action.kind === "Drew") {
        playGameSound("checker");
        drawnBy = action.seat;
    }
}

// The tile just played slides in from its player while its move lasts (the board is redrawn on every update).
function slidePlaced(view, board) {
    const age = animationAge(placed.at, TILE_MOVE_MS);
    if (age === null) return;
    const key = (tile) => ends(tile).sort((a, b) => a - b).join("-");
    const tile = [...board.children].find((item) => key(item.dataset.tile) === key(placed.tile));
    flyFrom(tile, seatSpot(view, placed.seat, "dominoes-hands", "dominoes-sides"), age, TILE_MOVE_MS);
}

// The tile drawn flies, face down, from the board to its player.
function flyDrawn(view) {
    if (drawnBy === null) return;
    const back = el("span", "domino face-down", el("span", "domino-half"), el("span", "domino-half"));
    flyCard($("dominoes-board"), seatSpot(view, drawnBy, "dominoes-hands", "dominoes-sides"), back);
    drawnBy = null;
}

function renderBoard(game, state, view, layout) {
    const hand = handToPlay(game, view);
    const targets = hand ? chosenTargets(hand) : [];
    const board = el("div", "domino-layout");
    board.style.setProperty("--columns", layout.width);
    board.style.setProperty("--rows", layout.height);
    for (const tile of layout.tiles) {
        const face = dominoTile(tile.tile);
        const slot = el("div", "domino-board-tile", face);
        const available = tile.targets.filter((target) => targets.includes(target));
        slot.dataset.tile = tile.tile;
        slot.dataset.dominoTargets = available.join(",");
        slot.dataset.dominoRotated = String(Boolean(layout.rotated));
        slot.classList.toggle("available", available.length > 0);
        slot.style.setProperty("--x", tile.x);
        slot.style.setProperty("--y", tile.y);
        slot.style.setProperty("--tile-width", tile.rotation % 180 ? 2 : 4);
        slot.style.setProperty("--tile-height", tile.rotation % 180 ? 4 : 2);
        face.style.transform = `translate(-50%, -50%) rotate(${tile.rotation}deg)`;
        if (available.length === 1) {
            slot.setAttribute("role", "button");
            slot.setAttribute("tabindex", "0");
            slot.setAttribute("aria-label", t(targetNames[targetSide(available[0], layout.rotated)]));
            const play = () => send("PlayTile", hand.seat, chosen.tile, available[0]);
            slot.addEventListener("click", play);
            slot.addEventListener("keydown", (event) => {
                if (event.key === "Enter" || event.key === " ") {
                    event.preventDefault();
                    play();
                }
            });
        } else if (available.length > 1) {
            for (const target of available) {
                const side = targetSide(target, layout.rotated);
                const button = el("button", `domino-place domino-place-${side}`, targetArrows[side]);
                button.type = "button";
                button.setAttribute("aria-label", t(targetNames[side]));
                button.addEventListener("click", () => send("PlayTile", hand.seat, chosen.tile, target));
                slot.append(button);
            }
        }
        board.append(slot);
    }
    $("dominoes-board").replaceChildren(board);
    slidePlaced(view, board);
}

function fitDominoesBoard() {
    const screen = $("game-screen");
    let board = $("dominoes-board").firstElementChild;
    if (screen.hidden || !board) return;
    screen.style.removeProperty("zoom");
    const boardRect = board.getBoundingClientRect();
    const bottom = (tvDisplay ? screen : $("dominoes-hands")).getBoundingClientRect().bottom;
    const below = Math.max(0, bottom - boardRect.bottom) + 8;
    const width = $("dominoes-board").clientWidth;
    const height = tvDisplay ? Math.max(1, $("dominoes-board").clientHeight - 16) : Math.max(1, screenBottom() - boardRect.top - below);
    const layout = layoutDominoes(currentGame.line, currentGame.spinner, currentGame.north, currentGame.south, width, height);
    if (JSON.stringify(layout) !== JSON.stringify(currentLayout)) {
        currentLayout = layout;
        renderBoard(currentGame, currentState, currentView, layout);
        board = $("dominoes-board").firstElementChild;
    }
    const widthUnit = width / layout.width;
    const unit = Math.max(tvDisplay ? Math.min(12, widthUnit) : 0,
        Math.min(28, widthUnit, height / layout.height));
    board.style.setProperty("--domino-unit", `${unit}px`);
    if (tvDisplay) {
        const rect = screen.getBoundingClientRect();
        const scale = Math.min(1, (screenBottom() - rect.top) / rect.height);
        if (scale > 0) screen.style.zoom = String(scale);
    }
}

addFitter(fitDominoesBoard);

function renderEndSum(game) {
    $("dominoes-end-sum").hidden = game.style !== "AllFives";
    $("dominoes-end-sum").textContent = t("Open ends: {n}", { n: game.openEndSum });
}

// After a round: for each side, its players' tiles left with their pips, who played their last tile (Domino!) or had the
// fewest pips after a block, the points gained and the score.
function renderResult(game, state, view) {
    const result = game.lastResult;
    const shown = game.phase !== "Playing" && result && result.round === game.roundNumber;
    $("dominoes-result").hidden = !shown;
    $("dominoes-result").replaceChildren(...(shown ? trickResult(game.sideScores.map((side) => {
        const players = result.players.filter((p) => side.seats.includes(p.seat));
        const domino = players.some((p) => p.seat === result.dominoSeat);
        return {
            who: players.flatMap((p) => [seatLabel(state, p.seat, view), el("span", "domino-row small", ...p.tiles.map(dominoTile)),
                el("span", "rp-tag", t("Pips: {n}", { n: p.pips }))]),
            tags: [
                ...(domino ? [[t("Domino!"), "finished"]] : []),
                ...(result.blocked && result.points[side.side] > 0 ? [[t("Fewest pips"), "finished"]] : []),
                ...(game.winners.includes(side.side) ? [[`🏆 ${t("Winner")}`, "finished"]] : []),
            ],
            points: `+${result.points[side.side]} · ${t("{n} points", { n: result.scores[side.side] })}`,
        };
    })) : []));
}

function wireTileDrag(button, face, hand, tile) {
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
            ghost?.remove();
        };
        const move = (e) => {
            if (e.pointerId !== pointerId) return;
            if (!dragging && Math.hypot(e.clientX - startX, e.clientY - startY) < 8) return;
            if (!dragging) {
                dragging = true;
                const rect = face.getBoundingClientRect();
                ghost = face.cloneNode(true);
                ghost.classList.add("domino-drag-ghost");
                Object.assign(ghost.style, { left: `${rect.left}px`, top: `${rect.top}px`, fontSize: getComputedStyle(face).fontSize });
                document.body.append(ghost);
                chosen = { seat: hand.seat, tile };
                dominoes.refresh();
            }
            ghost.style.transform = `translate(${e.clientX - startX}px, ${e.clientY - startY}px)`;
            e.preventDefault();
        };
        const cancel = (e) => {
            if (e.pointerId !== pointerId) return;
            cleanup();
            if (dragging) {
                chosen = { seat: null, tile: null };
                dominoes.refresh();
            }
        };
        const up = (e) => {
            if (e.pointerId !== pointerId) return;
            cleanup();
            if (!dragging) return;
            suppressClick = true;
            setTimeout(() => { suppressClick = false; }, 0);
            const slot = document.elementFromPoint(e.clientX, e.clientY)?.closest("[data-domino-targets]");
            const targets = slot?.dataset.dominoTargets.split(",").filter(Boolean).map(Number) ?? [];
            if (targets.length === 0) {
                chosen = { seat: null, tile: null };
                dominoes.refresh();
                return;
            }
            const rect = slot.getBoundingClientRect();
            const distances = [Math.abs(e.clientX - rect.left), Math.abs(e.clientX - rect.right),
                Math.abs(e.clientY - rect.top), Math.abs(e.clientY - rect.bottom)];
            const rotated = slot.dataset.dominoRotated === "true";
            const target = targets.reduce((best, candidate) =>
                distances[targetSide(candidate, rotated)] < distances[targetSide(best, rotated)] ? candidate : best);
            send("PlayTile", hand.seat, tile, target);
        };
        addEventListener("pointermove", move, { passive: false });
        addEventListener("pointerup", up);
        addEventListener("pointercancel", cancel);
    });
}

// One of the user's hands: its tiles (on its turn, those it can play are buttons; the chosen one is raised), and under
// them Draw or Pass on its turn when it cannot play.
function handPanel(game, state, view, hand) {
    const myTurn = game.phase === "Playing" && game.turn === hand.seat;
    const playable = new Set(hand.moves.map((m) => m.tile));
    const isDrawn = drawnMarker(hand.drawn);
    const tiles = hand.tiles.map((tile) => {
        const face = dominoTile(tile);
        face.classList.toggle("just-drawn", isDrawn(tile));
        face.classList.toggle("chosen", chosen.seat === hand.seat && chosen.tile === tile);
        if (!myTurn) return face;
        if (!playable.has(tile)) {
            face.classList.add("unplayable");
            return face;
        }
        const button = el("button", "domino-button", face);
        button.type = "button";
        button.setAttribute("aria-label", t("Play {card}", { card: tile }));
        wireTileDrag(button, face, hand, tile);
        button.addEventListener("click", () => { if (!suppressClick) pickTile(hand, tile); });
        return button;
    });
    const panel = el("div", `my-hand domino-hand${myTurn ? " my-turn" : ""}`, el("div", "domino-row", ...tiles));
    const foot = [];
    if (myTurn && hand.canDraw) foot.push(trickButton(t("Draw a tile"), () => send("DrawTile", hand.seat)));
    if (myTurn && hand.canPass) foot.push(trickButton(t("Pass"), () => send("PassTurn", hand.seat), "secondary"));
    if (foot.length > 0) panel.append(el("div", "trick-hand-foot", ...foot));
    return panel;
}

// The players' table: its head (the round, target and boneyard), then a line per
// side (a player, or a team): its names, its tiles in hand and its score; the side to play is outlined.
function renderTable(game, state, view) {
    const head = [
        t("Round {n}", { n: game.roundNumber }),
        t("To {n} points", { n: game.target }),
        t("Boneyard: {n}", { n: game.boneyard }),
    ].join(" · ");
    renderTrickTable(view, TABLE_SHOWN_KEY, TABLE_IDS, head, game.sideScores.map((side) => {
        const who = game.teams ? el("span", "seat-label", sideNames(state, game, side.side)) : seatLabel(state, side.seats[0], view);
        const tiles = side.seats.reduce((sum, seat) => sum + playerOf(game, seat).tileCount, 0);
        const item = el("li", null, el("span", "rp-start", who),
            el("span", "rp-end", el("span", "rp-count", `🁢 ${tiles}`), el("strong", "trick-player-score", t("{n} points", { n: side.score }))));
        item.classList.toggle("turn", game.phase === "Playing" && side.seats.includes(game.turn));
        return item;
    }));
}

// Confetti for the user's success: winning a round (playing out) or the game.
function noticeSuccess(game, state, view) {
    const mine = (sides) => sides.some((side) => sideSeats(game, side).some((seat) => view.isMe(seat)));
    if (game.phase === "GameOver" && mine(game.winners)) {
        celebrate(state, "won");
    } else if (game.phase === "RoundOver" && game.lastResult?.dominoSeat != null && view.isMe(game.lastResult.dominoSeat)) {
        celebrate(state, `round-${game.roundNumber}`);
    }
}

if (tvDisplay) setUpTvPanels(document.querySelector("#game-screen > .rp-table"), document.querySelector("#game-screen > .rp-top"));

const dominoes = startSessionPage("Dominoes", (game, state, view) => {
    currentGame = game;
    currentState = state;
    currentView = view;
    currentLayout = game.board;
    const hand = handToPlay(game, view);
    if (!hand || chosenTargets(hand).length === 0) chosen = { seat: null, tile: null };
    $("status").textContent = statusText(game, state, view);
    noticeSuccess(game, state, view);
    noticeAction(game, state, view);
    renderEndSum(game);
    renderBoard(game, state, view, currentLayout);
    const message = messageText(game, state, view);
    $("dominoes-message").textContent = message;
    $("dominoes-message").hidden = !message;
    renderResult(game, state, view);
    $("dominoes-hands").replaceChildren(...myHands(game, view).map((h) => handPanel(game, state, view, h)));
    flyDrawn(view);
    renderTable(game, state, view);
    $("next-round").hidden = !(view.isPlayer && game.phase === "RoundOver");
});

$("next-round").addEventListener("click", () => send("NextRound", currentGame?.roundNumber ?? 0));
wireTrickTable(TABLE_SHOWN_KEY, TABLE_IDS.toggle, () => dominoes.refresh());
