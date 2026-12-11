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

function renderBeads(container, count, bowl) {
    let randomState = (bowl + 1) * 104729;
    const random = () => {
        randomState = randomState * 48271 % 2147483647;
        return randomState / 2147483647;
    };
    const beads = Array.from({ length: count }, () => {
        const bead = document.createElement("i");
        bead.className = "mancala-bead";
        const color = beadColors[Math.floor(random() * beadColors.length)];
        bead.style.setProperty("--bead-light", color[0]);
        bead.style.setProperty("--bead-color", color[1]);
        bead.style.setProperty("--bead-dark", color[2]);
        bead.style.setProperty("--bead-shift-x", `${(random() - 0.5) * 60}%`);
        bead.style.setProperty("--bead-shift-y", `${(random() - 0.5) * 60}%`);
        bead.style.setProperty("--bead-rotation", `${Math.round(random() * 360)}deg`);
        return bead;
    });
    container.dataset.dense = count > 8 ? "true" : "false";
    container.replaceChildren(...beads);
}

function sow(seat, pit) {
    call("SowMancala", mancala.sessionId, seat, pit).catch(() => {});
}

function renderMancala(game, state, view) {
    const myTurn = view.isMe(game.currentTurn) && !game.isDraw && game.winner === null;
    const playerLabels = [t("South"), t("North")];
    for (let seat = 0; seat < 2; seat++) {
        for (let pit = 0; pit < 6; pit++) {
            const button = pitButtons[seat][pit];
            const bowl = seat === 0 ? pit : 7 + pit;
            const number = game.bowls[bowl];
            pitCounts[seat][pit].textContent = number;
            renderBeads(button.querySelector(".mancala-beads"), number, bowl);
            button.setAttribute("aria-label", t("Pit {n}, {seeds} seeds", { n: pit + 1, seeds: number }));
            button.disabled = !myTurn || seat !== game.currentTurn;
            button.classList.toggle("acting", myTurn && seat === game.currentTurn);
        }
    }

    for (const [seat, id, bowl] of [[0, "south-store", 6], [1, "north-store", 13]]) {
        const store = $(id);
        const name = state.seats[seat]?.name ?? playerLabels[seat];
        const number = game.bowls[bowl];
        const storeWrap = store.parentElement;
        storeWrap.querySelector(".mancala-store-name").textContent = name;
        storeWrap.querySelector(".mancala-count").textContent = number;
        renderBeads(store.querySelector(".mancala-beads"), number, bowl);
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

    showScores(state, view, [], [0, 1].map(seat => ({
        seat,
        before: el("span", "score-mark", playerLabels[seat]),
        score: game.bowls[seat === 0 ? 6 : 13],
        acting: !game.isDraw && game.winner === null && game.currentTurn === seat,
    })));
}

for (let seat = 0; seat < 2; seat++) {
    const row = seat === 0 ? $("south-pits") : $("north-pits");
    for (let pit = 0; pit < 6; pit++) {
        const cell = document.createElement("div");
        cell.className = "mancala-pit-cell";
        const button = document.createElement("button");
        button.type = "button";
        button.className = "mancala-pit";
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

const mancala = startSessionPage("Mancala", (game, state, view) => {
    renderMancala(game, state, view);
}, seat => t(seat === 0 ? "South" : "North"));
