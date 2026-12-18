"use strict";

const POINTS = [
    [0, 0], [3, 0], [6, 0], [6, 3], [6, 6], [3, 6], [0, 6], [0, 3],
    [1, 1], [3, 1], [5, 1], [5, 3], [5, 5], [3, 5], [1, 5], [1, 3],
    [2, 2], [3, 2], [4, 2], [4, 3], [4, 4], [3, 4], [2, 4], [2, 3],
];
const ADJACENT = [
    [1, 7], [0, 2, 9], [1, 3], [2, 4, 11], [3, 5], [4, 6, 13], [5, 7], [6, 0, 15],
    [9, 15], [8, 10, 1, 17], [9, 11], [10, 12, 3, 19], [11, 13], [12, 14, 5, 21], [13, 15], [14, 8, 7, 23],
    [17, 23], [16, 18, 9], [17, 19], [18, 20, 11], [19, 21], [20, 22, 13], [21, 23], [22, 16, 15],
];
const points = [];
let selected = -1;
let lastTurn = null;
let activeGame;
let activeState;
let activeView;

function choose(point) {
    const game = activeGame;
    const state = activeState;
    const view = activeView;
    if (game.mustRemove) {
        call("RemoveNineMensMorris", morris.sessionId, game.currentTurn, point).catch(() => {});
        selected = -1;
    } else if (game.phase === "Placing") {
        call("PlaceNineMensMorris", morris.sessionId, game.currentTurn, point).catch(() => {});
    } else if (selected < 0 || point === selected) {
        selected = point === selected ? -1 : point;
    } else if (game.board[point] === "None" && canMoveTo(game, selected, point)) {
        call("MoveNineMensMorris", morris.sessionId, game.currentTurn, selected, point).catch(() => {});
        selected = -1;
    } else if (game.board[point] === pieceFor(game.currentTurn)) {
        selected = point;
    }
    renderMorris(game, state, view);
}

function pieceFor(seat) {
    return seat === 0 ? "PlayerOne" : "PlayerTwo";
}

function canMoveTo(game, from, to) {
    return game.board.filter(piece => piece === pieceFor(game.currentTurn)).length === 3
        || ADJACENT[from].includes(to);
}

// A piece placed, moved or removed knocks, as Backgammon's checkers do (not when a new game is laid out).
let movedIn = null;

function renderMorris(game, state, view) {
    const gameKey = `${state.gameNumber}:${game.round}`;
    if (view.changed("board", [gameKey, game.board]) && movedIn === gameKey) playGameSound("checker");
    movedIn = gameKey;
    if (lastTurn !== game.currentTurn || game.mustRemove) selected = -1;
    lastTurn = game.currentTurn;
    const me = view.isMe(game.currentTurn) && game.winner === null && !game.isDraw;
    points.forEach((button, point) => {
        const piece = game.board[point];
        const ownPiece = piece === pieceFor(game.currentTurn);
        const opponentPiece = piece !== "None" && !ownPiece;
        const target = selected >= 0 && piece === "None" && canMoveTo(game, selected, point);
        button.dataset.piece = piece;
        button.className = "morris-point";
        button.classList.toggle("selected", selected === point);
        button.classList.toggle("target", target);
        const label = piece === "None" ? t("Empty") : t(piece === "PlayerOne" ? "White piece" : "Black piece");
        button.setAttribute("aria-label", t("Point {n}: {piece}", { n: point + 1, piece: label }));
        button.disabled = !me || (game.mustRemove ? !opponentPiece
            : game.phase === "Placing" ? piece !== "None"
                : selected >= 0 ? !(target || ownPiece || point === selected)
                    : !ownPiece);
    });

    const names = [state.seats[0]?.name ?? t("White"), state.seats[1]?.name ?? t("Black")];
    if (game.isDraw) {
        $("status").textContent = `🤝 ${t("Game drawn")}`;
    } else if (game.winner !== null) {
        $("status").textContent = view.isMe(game.winner) ? `🏆 ${t("You win!")}` : `🏆 ${t("{name} wins!", { name: names[game.winner] })}`;
    } else if (me) {
        const action = game.mustRemove ? t("Remove an opponent's piece")
            : game.phase === "Placing" ? t("Place a piece") : t("Move a piece");
        $("status").textContent = `👉 ${action}`;
    } else {
        $("status").textContent = `⏳ ${t("Waiting for {name}", { name: names[game.currentTurn] })}`;
    }

    $("next-round").hidden = !(view.isPlayer && (game.isDraw || game.winner !== null) && state.phase !== "Over");
    showScores(state, view, [...matchFacts(game), game.draws > 0 ? t("Draws: {n}", { n: game.draws }) : null], [0, 1].map(seat => ({
        seat,
        before: el("span", "score-mark", t(seat === 0 ? "White" : "Black")),
        score: game.wins[seat],
        extra: game.phase === "Placing" ? t("{n} to place", { n: game.piecesToPlace[seat] })
            : t("{n} on the board", { n: game.board.filter(piece => piece === pieceFor(seat)).length }),
        acting: game.winner === null && !game.isDraw && game.currentTurn === seat,
    })));
}

POINTS.forEach(([x, y], point) => {
    const button = document.createElement("button");
    button.type = "button";
    button.className = "morris-point";
    button.dataset.noTap = "";
    button.style.left = `${x * 100 / 6}%`;
    button.style.top = `${y * 100 / 6}%`;
    button.addEventListener("click", () => choose(point));
    points.push(button);
    $("points").appendChild(button);
});

if (tvDisplay) setUpTvScorePanels($("board"));

const morris = startSessionPage("NineMensMorris", (game, state, view) => {
    activeGame = game;
    activeState = state;
    activeView = view;
    renderMorris(game, state, view);
}, seat => t(seat === 0 ? "White" : "Black"));
morris.turnSound = "soft";

$("next-round").addEventListener("click", () => {
    call("NextRound", morris.sessionId, activeGame.round).catch(() => {});
});
