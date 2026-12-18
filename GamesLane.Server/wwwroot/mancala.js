"use strict";

const pitButtons = [[], []];
const pitCounts = [[], []];
const pitCells = [[], []];

const beadColors = [
    ["#fff1c1", "#ed9e18", "#713b0b"],
    ["#c4fff3", "#12a88e", "#07564e"],
    ["#e0d1ff", "#7548d5", "#30195f"],
    ["#ffc8e0", "#df367a", "#73183f"],
    ["#c5eaff", "#2187d1", "#124269"],
    ["#fff3b1", "#e7c125", "#725511"],
];

const beadDiameter = 0.36; // of the width inside the bowl's rim: about 30% of the bowl's own width
const beadCandidates = 40;

// Each bead goes to the best of a few random spots: the one farthest from the beads already placed,
// so beads use the whole bowl and stay apart (and countable) until it is too full.
function renderBeads(container, count, bowl, dropLast = false) {
    container.dataset.count = count;
    container.dataset.bowl = bowl;
    let randomState = (bowl + 1) * 104729;
    const random = () => {
        randomState = randomState * 48271 % 2147483647;
        return randomState / 2147483647;
    };
    const height = container.offsetWidth > 0 && container.offsetHeight > 0 ? container.offsetHeight / container.offsetWidth : 1 / 1.15;
    const radiusX = 0.5 - beadDiameter * 0.4;
    const radiusY = height / 2 - beadDiameter * 0.4;
    const placed = [];
    const beads = Array.from({ length: count }, () => {
        let best = null;
        let bestDistance = -1;
        for (let attempt = 0; attempt < beadCandidates; attempt++) {
            const angle = random() * 2 * Math.PI;
            const distance = Math.sqrt(random());
            const x = Math.cos(angle) * distance * radiusX;
            const y = Math.sin(angle) * distance * radiusY;
            const nearest = placed.reduce((least, other) => Math.min(least, Math.hypot(other.x - x, other.y - y)), Infinity);
            if (nearest > bestDistance) {
                best = { x, y };
                bestDistance = nearest;
            }
        }
        placed.push(best);
        const bead = document.createElement("i");
        bead.className = "mancala-bead";
        const color = beadColors[Math.floor(random() * beadColors.length)];
        bead.style.setProperty("--bead-light", color[0]);
        bead.style.setProperty("--bead-color", color[1]);
        bead.style.setProperty("--bead-dark", color[2]);
        bead.style.setProperty("--bead-x", `${(0.5 + best.x) * 100}%`);
        bead.style.setProperty("--bead-y", `${(height / 2 + best.y) / height * 100}%`);
        bead.style.setProperty("--bead-rotation", `${Math.round(random() * 360)}deg`);
        return bead;
    });
    container.style.setProperty("--bead-size", `${beadDiameter * 100}cqw`);
    container.replaceChildren(...beads);
    if (dropLast && beads.length > 0) beads[beads.length - 1].classList.add("dropped");
}

const dropInterval = 500;
let shownBowls = null;
let shownTurn = null;
let animation = null;

function showBowl(bowl, number, dropped = false) {
    const store = bowl === 6 ? $("south-store") : bowl === 13 ? $("north-store") : null;
    const seat = bowl < 7 ? 0 : 1;
    const pit = bowl - (seat === 0 ? 0 : 7);
    const beads = store ? store.querySelector(".mancala-beads") : pitButtons[seat][pit].querySelector(".mancala-beads");
    const count = store ? store.parentElement.querySelector(".mancala-count") : pitCounts[seat][pit];
    count.textContent = number;
    renderBeads(beads, number, bowl, dropped);
}

function showAllBowls(bowls) {
    bowls.forEach((number, bowl) => showBowl(bowl, number));
}

const sameBowls = (first, second) => first.every((number, bowl) => number === second[bowl]);

// The pit the player must have sown to turn the bowls `before` into `after` (the server sends only the result), with
// the bowls the seeds fall into in order.
function inferSow(before, seat, after) {
    for (let pit = 0; pit < 6; pit++) {
        const start = seat === 0 ? pit : 7 + pit;
        if (before[start] === 0) continue;
        const bowls = [...before];
        const path = [];
        let seeds = bowls[start];
        bowls[start] = 0;
        let index = start;
        while (seeds > 0) {
            index = (index + 1) % 14;
            if (index === (seat === 0 ? 13 : 6)) continue;
            bowls[index]++;
            path.push(index);
            seeds--;
        }
        const ownStore = seat === 0 ? 6 : 13;
        const ownPit = seat === 0 ? index < 6 : index > 6 && index < 13;
        if (ownPit && bowls[index] === 1 && bowls[12 - index] > 0) {
            bowls[ownStore] += bowls[12 - index] + 1;
            bowls[12 - index] = 0;
            bowls[index] = 0;
        }
        const sideEmpty = first => bowls.slice(first, first + 6).every(number => number === 0);
        if (sideEmpty(0) || sideEmpty(7)) {
            for (const [first, store] of [[0, 6], [7, 13]]) {
                for (let bowl = first; bowl < first + 6; bowl++) {
                    bowls[store] += bowls[bowl];
                    bowls[bowl] = 0;
                }
            }
        }
        if (sameBowls(bowls, after)) return { start, path };
    }
    return null;
}

function stopAnimation() {
    if (!animation) return;
    clearTimeout(animation.timer);
    animation = null;
    showAllBowls(shownBowls);
}

// Takes the seeds from the pit and drops them one by one, each with a pebble click, then shows the result (captures and
// the final sweep).
function startAnimation(move, target) {
    const display = [...shownBowls];
    display[move.start] = 0;
    showBowl(move.start, 0);
    let step = 0;
    animation = { target };
    const tick = () => {
        if (step < move.path.length) {
            const bowl = move.path[step++];
            display[bowl]++;
            showBowl(bowl, display[bowl], true);
            playGameSound("seed");
            animation.timer = setTimeout(tick, dropInterval);
            return;
        }
        animation = null;
        showAllBowls(target);
        mancala.refresh();
    };
    tick();
}

let boardRotated = innerHeight > innerWidth;

// A player's name by the side of the board their store is on: East and West on the board as it is, North and South
// when it is turned.
function playerLabel(seat) {
    return t(seat === 0 ? (boardRotated ? "South" : "East") : (boardRotated ? "North" : "West"));
}

function setBoardRotated(rotated) {
    if (rotated === boardRotated) return;
    boardRotated = rotated;
    mancala.refresh();
}

function fitBoardOrientation() {
    const main = document.querySelector("main.mancala");
    const area = document.querySelector(".mancala-board-area");
    const board = document.querySelector(".mancala-board");
    if ($("game-screen").hidden) {
        setBoardRotated(innerHeight > innerWidth);
        return;
    }
    const mainStyle = getComputedStyle(main);
    const pixels = value => parseFloat(value) || 0;
    const availableWidth = main.clientWidth - pixels(mainStyle.paddingLeft) - pixels(mainStyle.paddingRight);
    const actions = main.querySelector(".game-actions");
    const options = main.querySelector(".game-options");
    const names = main.querySelector(".mancala-tv-names");
    const reservedHeight = [actions, options, ...(names ? [names] : [])].reduce((total, element) => {
        const style = getComputedStyle(element);
        return total + (style.display === "none" ? 0 : element.getBoundingClientRect().height + pixels(style.marginTop) + pixels(style.marginBottom));
    }, 0);
    const availableHeight = screenBottom() - main.getBoundingClientRect().top - pixels(mainStyle.paddingTop) - pixels(mainStyle.paddingBottom) - reservedHeight;

    area.style.height = "";
    board.style.width = "";
    board.style.position = "";
    board.style.left = "";
    board.style.top = "";
    board.style.transform = "";

    const rotated = availableHeight > availableWidth;
    board.classList.toggle("rotated", rotated);
    const maxHeight = rotated ? availableWidth : availableHeight;
    let width = Math.min(rotated ? availableHeight : availableWidth, 1400);
    for (let attempt = 0; attempt < 3; attempt++) {
        board.style.width = `${width}px`;
        const height = board.offsetHeight;
        if (height <= maxHeight) break;
        width = Math.floor(width * maxHeight / height);
    }
    area.style.height = `${Math.max(availableHeight, rotated ? width : board.offsetHeight)}px`;
    if (rotated) {
        board.style.position = "absolute";
        board.style.left = "50%";
        board.style.top = "50%";
        board.style.transform = "translate(-50%, -50%) rotate(90deg)";
    }
    // Without room for both names, the icons stand for the players.
    board.classList.toggle("compact", rotated);
    if (!rotated) {
        board.classList.toggle("compact", [...board.querySelectorAll(".mancala-store-name")].some(name => name.scrollWidth > name.clientWidth));
    }
    for (const container of board.querySelectorAll(".mancala-beads[data-count]")) {
        renderBeads(container, Number(container.dataset.count), Number(container.dataset.bowl));
    }
    setBoardRotated(rotated);
}

function sow(seat, pit) {
    call("SowMancala", mancala.sessionId, seat, pit).catch(() => {});
}

function renderMancala(game, state, view) {
    const myTurn = view.isMe(game.currentTurn) && !game.isDraw && game.winner === null;
    const playerLabels = [playerLabel(0), playerLabel(1)];
    const bowls = [...game.bowls];
    if (animation && !sameBowls(bowls, animation.target)) stopAnimation();
    const move = !animation && shownBowls && shownTurn !== null && !sameBowls(shownBowls, bowls) ? inferSow(shownBowls, shownTurn, bowls) : null;
    if (move) {
        startAnimation(move, bowls);
    } else if (!animation) {
        showAllBowls(bowls);
    }
    shownBowls = bowls;
    shownTurn = game.currentTurn;
    for (let seat = 0; seat < 2; seat++) {
        for (let pit = 0; pit < 6; pit++) {
            const button = pitButtons[seat][pit];
            const bowl = seat === 0 ? pit : 7 + pit;
            const number = game.bowls[bowl];
            button.setAttribute("aria-label", t("Pit {n}, {seeds} seeds", { n: pit + 1, seeds: number }));
            button.disabled = animation !== null || !myTurn || seat !== game.currentTurn || number === 0;
            button.classList.toggle("acting", myTurn && seat === game.currentTurn);
        }
    }

    for (const [seat, id, bowl] of [[0, "south-store", 6], [1, "north-store", 13]]) {
        const store = $(id);
        const name = state.seats[seat]?.name ?? playerLabels[seat];
        const number = game.bowls[bowl];
        const storeWrap = store.parentElement;
        const info = state.seats[seat];
        const nameLabel = storeWrap.querySelector(".mancala-store-name");
        nameLabel.replaceChildren(...(info ? [iconElement(info.icon)] : []), el("span", "mancala-store-name-text", name));
        store.setAttribute("aria-label", t("{name}'s store: {seeds} seeds", { name, seeds: number }));
        store.classList.toggle("acting", !game.isDraw && game.winner === null && game.currentTurn === seat);
    }

    if (game.isDraw) {
        $("status").textContent = `🤝 ${t("Game drawn")}`;
    } else if (game.winner !== null) {
        const name = state.seats[game.winner]?.name ?? playerLabels[game.winner];
        $("status").textContent = view.isMe(game.winner) ? `🏆 ${t("You win!")}` : `🏆 ${t("{name} wins!", { name })}`;
    } else if (view.isMe(game.currentTurn)) {
        $("status").textContent = `👉 ${t("Your turn")}`;
    } else {
        const name = state.seats[game.currentTurn]?.name ?? playerLabels[game.currentTurn];
        $("status").textContent = `⏳ ${t("Waiting for {name}", { name })}`;
    }

    if (tvDisplay) {
        // Each name on its player's store's side.
        document.querySelector(".mancala-tv-names").replaceChildren(...[1, 0].map((seat) => {
            const info = state.seats[seat];
            return el("span", "mancala-tv-name", ...(info ? [iconElement(info.icon)] : []), el("bdi", null, info?.name ?? playerLabels[seat]));
        }));
    } else {
        showScores(state, view, [], [0, 1].map(seat => ({
            seat,
            before: el("span", "score-mark", playerLabels[seat]),
            score: game.bowls[seat === 0 ? 6 : 13],
            acting: !game.isDraw && game.winner === null && game.currentTurn === seat,
        })));
    }
}

for (let seat = 0; seat < 2; seat++) {
    const row = seat === 0 ? $("south-pits") : $("north-pits");
    for (let pit = 0; pit < 6; pit++) {
        const cell = document.createElement("div");
        cell.className = "mancala-pit-cell";
        const button = document.createElement("button");
        button.type = "button";
        button.className = "mancala-pit";
        button.dataset.noTap = "";
        button.innerHTML = `<div class="mancala-beads" aria-hidden="true"></div>`;
        const count = document.createElement("strong");
        count.className = "mancala-count";
        cell.append(button, count);
        button.addEventListener("click", () => sow(seat, pit));
        pitButtons[seat][pit] = button;
        pitCounts[seat][pit] = count;
        pitCells[seat][pit] = cell;
    }
    row.append(...(seat === 0 ? pitCells[seat] : [...pitCells[seat]].reverse()));
}

if (tvDisplay) document.querySelector(".mancala-board-area").after(el("div", "mancala-tv-names"));

addFitter(fitBoardOrientation);

const mancala = startSessionPage("Mancala", (game, state, view) => {
    renderMancala(game, state, view);
}, seat => playerLabel(seat));
mancala.turnSound = "soft";
