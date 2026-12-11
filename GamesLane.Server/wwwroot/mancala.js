"use strict";

const pitButtons = [[], []];

function renderBeads(container, count) {
    const beads = Array.from({ length: count }, () => {
        const bead = document.createElement("i");
        bead.className = "mancala-bead";
        return bead;
    });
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
            button.querySelector("strong").textContent = number;
            renderBeads(button.querySelector(".mancala-beads"), number);
            button.setAttribute("aria-label", t("Pit {n}, {seeds} seeds", { n: pit + 1, seeds: number }));
            button.disabled = !myTurn || seat !== game.currentTurn;
            button.classList.toggle("acting", myTurn && seat === game.currentTurn);
        }
    }

    for (const [seat, id, bowl] of [[0, "south-store", 6], [1, "north-store", 13]]) {
        const store = $(id);
        const name = state.seats[seat]?.name ?? playerLabels[seat];
        const number = game.bowls[bowl];
        const beads = el("div", "mancala-beads");
        beads.setAttribute("aria-hidden", "true");
        renderBeads(beads, number);
        store.replaceChildren(el("span", null, name), beads, el("strong", null, String(number)), el("span", null, t("Store")));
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
        const button = document.createElement("button");
        button.type = "button";
        button.className = "mancala-pit";
        button.innerHTML = `<span>${pit + 1}</span><div class="mancala-beads" aria-hidden="true"></div><strong></strong>`;
        button.addEventListener("click", () => sow(seat, pit));
        pitButtons[seat][pit] = button;
    }
    row.append(...(seat === 0 ? pitButtons[seat] : [...pitButtons[seat]].reverse()));
}

const mancala = startSessionPage("Mancala", (game, state, view) => {
    renderMancala(game, state, view);
}, seat => t(seat === 0 ? "South" : "North"));
