"use strict";

const SIZE = 8;
const squares = [];
const wolfImage = document.createElement("img");
wolfImage.src = "images/wolf-piece.svg";
wolfImage.alt = "";
wolfImage.className = "wolf-piece";
let selected = -1;
let selectedTurn = null;
let activeTargets = new Set();
let activeSeat = -1;
let lastGameNumber = 0;

const at = (row, column) => row * SIZE + column;
const inside = (row, column) => row >= 0 && row < SIZE && column >= 0 && column < SIZE;

function targetsFor(game, index) {
    const row = Math.floor(index / SIZE);
    const column = index % SIZE;
    const piece = game.board[index];
    const rowSteps = piece === "Wolf" ? [-1, 1] : [1];
    const targets = [];
    for (const rowStep of rowSteps) {
        for (const columnStep of [-1, 1]) {
            const nextRow = row + rowStep;
            const nextColumn = column + columnStep;
            if (inside(nextRow, nextColumn) && game.board[at(nextRow, nextColumn)] === "None") {
                targets.push(at(nextRow, nextColumn));
            }
        }
    }
    return new Set(targets);
}

function move(index) {
    if (selected >= 0 && activeTargets.has(index)) {
        const fromRow = Math.floor(selected / SIZE);
        const fromColumn = selected % SIZE;
        const toRow = Math.floor(index / SIZE);
        const toColumn = index % SIZE;
        call("MoveWolfAndSheep", wolfAndSheep.sessionId, activeSeat, fromRow, fromColumn, toRow, toColumn).catch(() => {});
        selected = -1;
        activeTargets.clear();
        return;
    }
    if (selected === index) {
        if (activeSeat === 0) return;
        selected = -1;
        activeTargets.clear();
        return;
    }
    if (squares[index].dataset.piece === (activeSeat === 0 ? "Wolf" : "Sheep")) {
        selected = index;
        activeTargets = targetsFor(lastGame, index);
    }
    renderBoard(lastGame, lastState, lastView);
}

let lastGame;
let lastState;
let lastView;

function renderBoard(game, state, view) {
    const side = game.currentTurn;
    activeSeat = side === "Wolf" ? 0 : 1;
    if (selectedTurn !== side) {
        selected = -1;
        activeTargets.clear();
        selectedTurn = side;
    }
    if (side === "Wolf" && view.isMe(activeSeat) && !game.winner) {
        selected = game.board.indexOf("Wolf");
        activeTargets = targetsFor(game, selected);
    }
    const canMove = view.isMe(activeSeat) && !game.winner;
    game.board.forEach((piece, index) => {
        const row = Math.floor(index / SIZE);
        const column = index % SIZE;
        const square = squares[index];
        const playable = (row + column) % 2 === 1;
        const wolfSource = activeSeat === 0 && index === selected && piece === "Wolf";
        square.className = `wolf-square ${playable ? "dark" : "light"}`;
        square.classList.toggle("selected", index === selected && !wolfSource);
        square.classList.toggle("target", activeTargets.has(index));
        if (piece === "Wolf") {
            if (square.firstElementChild !== wolfImage) square.replaceChildren(wolfImage);
        } else {
            const symbol = piece === "Sheep" ? "🐑" : "";
            if (square.firstElementChild || square.textContent !== symbol) square.textContent = symbol;
        }
        square.dataset.piece = piece;
        const pieceName = piece === "None" ? null : t(piece);
        square.setAttribute("aria-label", pieceName
            ? t("{piece} on square {n}", { piece: pieceName, n: index + 1 })
            : t("Empty square {n}", { n: index + 1 }));
        square.disabled = !playable || !canMove
            || wolfSource
            || (selected >= 0 && !activeTargets.has(index) && index !== selected && piece !== (activeSeat === 0 ? "Wolf" : "Sheep"))
            || (selected < 0 && piece !== (activeSeat === 0 ? "Wolf" : "Sheep"));
    });

    if (game.winner) {
        const winnerSeat = game.winner === "Wolf" ? 0 : 1;
        const winner = state.seats[winnerSeat]?.name ?? t(game.winner);
        $("status").textContent = view.isMe(winnerSeat) ? `🏆 ${t("You win!")}` : `🏆 ${t("{name} wins!", { name: winner })}`;
    } else if (view.isMe(activeSeat)) {
        $("status").textContent = `👉 ${t("Your turn")} — ${t(side)}`;
    } else {
        $("status").textContent = `⏳ ${t("Waiting for {name}", { name: state.seats[activeSeat]?.name ?? t(side) })}`;
    }

    showScores(state, view, [], ["Wolf", "Sheep"].map((piece, seat) => ({
        seat,
        before: el("span", "score-mark", t(piece)),
        score: game.board.filter(current => current === piece).length,
        acting: !game.winner && seat === activeSeat,
    })));
}

for (let index = 0; index < SIZE * SIZE; index++) {
    const square = document.createElement("button");
    square.type = "button";
    square.className = `wolf-square ${(Math.floor(index / SIZE) + index % SIZE) % 2 ? "dark" : "light"}`;
    square.disabled = true;
    square.setAttribute("role", "gridcell");
    square.addEventListener("click", () => move(index));
    squares.push(square);
    $("board").appendChild(square);
}

const wolfAndSheep = startSessionPage("WolfAndSheep", (game, state, view) => {
    if (lastGameNumber !== state.gameNumber) {
        selected = -1;
        activeTargets.clear();
        selectedTurn = null;
        lastGameNumber = state.gameNumber;
    }
    lastGame = game;
    lastState = state;
    lastView = view;
    renderBoard(game, state, view);
}, seat => t(seat === 0 ? "Wolf" : "Sheep"));
