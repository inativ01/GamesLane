"use strict";

const SIZE = 8;
const squares = [];
let selected = -1;
let selectedTurn = null;
let activeTargets = new Set();
let activeSeat = -1;
let lastGameNumber = null;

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
        if (lastGame.currentTurn === "Wolf") return;
        selected = -1;
        activeTargets.clear();
    } else if (squares[index].dataset.piece === lastGame.currentTurn) {
        selected = index;
        activeTargets = targetsFor(lastGame, index);
    }
    renderBoard(lastGame, lastState, lastView);
}

let lastGame;
let lastState;
let lastView;

// The seat playing `side` in the current game: in a match, the players change sides after each game.
const seatOfSide = (game, side) => (side === "Wolf" ? game.wolfSeat : 1 - game.wolfSeat);

// A piece moved knocks as it is set down, as Backgammon's checkers do (not when a new game is laid out).
let movedIn = null;

function renderBoard(game, state, view) {
    const gameKey = `${state.gameNumber}:${game.round}`;
    if (view.changed("board", [gameKey, game.board]) && movedIn === gameKey) playGameSound("checker");
    movedIn = gameKey;
    const side = game.currentTurn;
    activeSeat = seatOfSide(game, side);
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
        const wolfSource = side === "Wolf" && index === selected && piece === "Wolf";
        square.className = `wolf-square ${playable ? "dark" : "light"}`;
        square.classList.toggle("selected", index === selected && !wolfSource);
        square.classList.toggle("target", activeTargets.has(index));
        square.textContent = piece === "Wolf" ? "🐺" : piece === "Sheep" ? "🐑" : "";
        square.dataset.piece = piece;
        const pieceName = piece === "None" ? null : t(piece);
        square.setAttribute("aria-label", pieceName
            ? t("{piece} on square {n}", { piece: pieceName, n: index + 1 })
            : t("Empty square {n}", { n: index + 1 }));
        square.disabled = !playable || !canMove
            || wolfSource
            || (selected >= 0 && !activeTargets.has(index) && index !== selected && piece !== side)
            || (selected < 0 && piece !== side);
    });

    if (game.winner) {
        const winnerSeat = seatOfSide(game, game.winner);
        const winner = state.seats[winnerSeat]?.name ?? t(game.winner);
        $("status").textContent = view.isMe(winnerSeat) ? `🏆 ${t("You win!")}` : `🏆 ${t("{name} wins!", { name: winner })}`;
    } else if (view.isMe(activeSeat)) {
        $("status").textContent = `👉 ${t("Your turn")} — ${t(side)}`;
    } else {
        $("status").textContent = `⏳ ${t("Waiting for {name}", { name: state.seats[activeSeat]?.name ?? t(side) })}`;
    }

    $("next-round").hidden = !(view.isPlayer && game.winner && state.phase !== "Over");
    showScores(state, view, matchFacts(game), [0, 1].map((seat) => ({
        seat,
        before: el("span", "score-mark", t(seat === game.wolfSeat ? "Wolf" : "Sheep")),
        score: game.wins[seat],
        acting: !game.winner && seat === activeSeat,
    })));
}

for (let index = 0; index < SIZE * SIZE; index++) {
    const square = document.createElement("button");
    square.type = "button";
    square.className = `wolf-square ${(Math.floor(index / SIZE) + index % SIZE) % 2 ? "dark" : "light"}`;
    square.disabled = true;
    square.setAttribute("role", "gridcell");
    square.dataset.noTap = "";
    square.addEventListener("click", () => move(index));
    squares.push(square);
    $("board").appendChild(square);
}

if (tvDisplay) setUpTvScorePanels($("board"));

const wolfAndSheep = startSessionPage("WolfAndSheep", (game, state, view) => {
    if (lastGameNumber !== `${state.gameNumber}:${game.round}`) {
        selected = -1;
        activeTargets.clear();
        selectedTurn = null;
        lastGameNumber = `${state.gameNumber}:${game.round}`;
    }
    lastGame = game;
    lastState = state;
    lastView = view;
    renderBoard(game, state, view);
}, (seat, state) => t(seat === (state?.game?.wolfSeat ?? 0) ? "Wolf" : "Sheep"));
wolfAndSheep.turnSound = "soft";

$("next-round").addEventListener("click", () => {
    call("NextRound", wolfAndSheep.sessionId, lastGame.round).catch(() => {});
});
