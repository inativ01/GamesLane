"use strict";

const canastaCardFace = (card) => card.split("#")[0];
const canastaCardCopy = (card) => card.split("#")[1];

function canastaCardElement(card) {
    return cardElement(canastaCardFace(card), userSettings().cards, "BlackRed");
}
const rankName = (rank) => t(({ 11: "Jack", 12: "Queen", 13: "King", 14: "Ace" })[rank] ?? String(rank));
const canastaCardSuitOrder = { "♣": 0, "♦": 1, "♥": 2, "♠": 3 };
const canastaCardRank = (card) => {
    const face = canastaCardFace(card);
    if (face === "JOKER") return 0;
    const rank = face.slice(0, -1);
    return ({ J: 11, Q: 12, K: 13, A: 14 })[rank] ?? Number(rank);
};
const canastaCardIsWild = (card) => {
    const rank = canastaCardRank(card);
    return rank === 0 || rank === 2;
};
const canastaCardIsRedThree = (card) => {
    const face = canastaCardFace(card);
    return face === "3♦" || face === "3♥";
};
const canastaCardSort = (cards) => [...cards].sort((a, b) => {
    const rankDifference = canastaCardRank(a) - canastaCardRank(b);
    if (rankDifference) return rankDifference;
    const suitDifference = (canastaCardSuitOrder[canastaCardFace(a).slice(-1)] ?? -1)
        - (canastaCardSuitOrder[canastaCardFace(b).slice(-1)] ?? -1);
    return suitDifference || Number(canastaCardCopy(a)) - Number(canastaCardCopy(b));
});
let selectedSeat = null;
let selectedCards = new Set();
let currentGame = null;
let currentView = null;
let canastaActionKey = null;
let handCardSnapshots = new Map();
let drawnCards = new Set();

function handToAct(game, view) {
    return view.private?.hands?.find((hand) => hand.seat === game.turn) ?? null;
}

function clearSelection() {
    selectedCards = new Set();
}

function sendCanasta(method, seat, ...args) {
    clearSelection();
    call(method, canasta.sessionId, seat, ...args).catch(() => {});
}

function drawCard(hand) {
    if (hand?.canDraw) sendCanasta("DrawCanastaCard", hand.seat);
}

function takeDiscard(hand) {
    if (hand?.canTakeDiscard) sendCanasta("TakeCanastaDiscard", hand.seat);
}

function newlyDrawnCards(action, previousCards, cards) {
    if (action?.kind !== "Drew" && action?.kind !== "PlayedRedThree") return [];
    return cards.filter((card) => !previousCards.has(card));
}

function updateDrawnCards(game, state, view) {
    const actionKey = `${state.gameNumber}:${game.roundNumber}:${game.actions}`;
    if (actionKey !== canastaActionKey) {
        canastaActionKey = actionKey;
        drawnCards = new Set();
    }

    const action = game.lastAction;
    const hand = view.private?.hands?.find((candidate) => candidate.seat === action?.seat);
    const previousCards = handCardSnapshots.get(action?.seat);
    if (hand && previousCards) {
        for (const card of newlyDrawnCards(action, previousCards, hand.cards)) {
            drawnCards.add(card);
        }
    }

    for (const privateHand of view.private?.hands ?? []) {
        handCardSnapshots.set(privateHand.seat, new Set(privateHand.cards));
    }
}

function renderCard(card, selected, drawn, onClick) {
    const button = document.createElement("button");
    button.type = "button";
    button.className = `canasta-card${drawn ? " just-drawn" : ""}`;
    button.setAttribute("aria-label", t("Card {card}", { card: canastaCardFace(card) }));
    button.setAttribute("aria-pressed", selected ? "true" : "false");
    button.append(canastaCardElement(card));
    button.addEventListener("click", onClick);
    return button;
}

function toggleCanastaCardSelection(hand, card) {
    if (selectedSeat !== hand.seat) {
        selectedSeat = hand.seat;
        clearSelection();
    }
    if (selectedCards.has(card)) {
        selectedCards.delete(card);
    } else if (canastaCardIsWild(card)) {
        selectedCards.add(card);
    } else {
        for (const candidate of hand.cards) {
            if (!canastaCardIsWild(candidate) && canastaCardRank(candidate) === canastaCardRank(card)) {
                selectedCards.add(candidate);
            }
        }
    }
}

function renderTeams(game, state) {
    const root = $("canasta-teams");
    root.replaceChildren();
    for (const team of game.teams) {
        const section = el("section", "panel canasta-team");
        section.append(el("h3", "", t("Team {n}", { n: team.team + 1 })));
        section.append(el("p", "canasta-team-score",
            t("{points} points", { points: team.score }),
            ` · ${team.seats.map((seat) => trickPlayerName(state, seat)).join(", ")}`));
        if (team.redThrees) {
            section.append(el("p", "canasta-red-threes", t("Red threes: {n}", { n: team.redThrees })));
        }
        const melds = el("div", "canasta-melds");
        for (const meld of team.melds) {
            const row = el("div", "canasta-meld");
            row.append(el("strong", "", meld.rank === 3 ? t("Black threes") : rankName(meld.rank)));
            if (meld.isCanasta) row.append(el("span", "canasta-badge", meld.isNatural ? t("Natural canasta") : t("Mixed canasta")));
            for (const card of meld.cards) row.append(canastaCardElement(card));
            melds.append(row);
        }
        if (!team.melds.length) melds.append(el("p", "canasta-empty", t("No melds yet.")));
        section.append(melds);
        root.append(section);
    }
}

function renderHands(game, view) {
    const root = $("canasta-hands");
    const scrollPositions = new Map([...root.querySelectorAll(".canasta-hand")].map((hand) =>
        [hand.dataset.seat, hand.querySelector(".canasta-cards").scrollLeft]));
    root.replaceChildren();
    const hands = view.private?.hands ?? [];
    if (!hands.length) {
        root.append(el("p", "canasta-empty", t("Your cards are private.")));
        return;
    }

    for (const hand of hands) {
        const section = el("section", `canasta-hand${game.turn === hand.seat ? " my-turn" : ""}`);
        section.dataset.seat = String(hand.seat);
        section.append(el("h4", "", t("Seat {n}", { n: hand.seat + 1 })));
        const cards = el("div", "canasta-cards rp-cards");
        for (const card of canastaCardSort(hand.cards)) {
            const selected = selectedSeat === hand.seat && selectedCards.has(card);
            const button = renderCard(card, selected, drawnCards.has(card), () => {
                toggleCanastaCardSelection(hand, card);
                canasta.refresh();
            });
            cards.append(el("span", "rp-slot", button));
        }
        section.append(cards);
        root.append(section);
        cards.scrollLeft = scrollPositions.get(String(hand.seat)) ?? 0;
    }
}

function renderResult(game) {
    const root = $("canasta-result");
    root.replaceChildren();
    root.hidden = !game.lastResult;
    if (!game.lastResult) return;

    root.append(el("h3", "", t("Round {n} result", { n: game.lastResult.round })));
    for (let team = 0; team < game.lastResult.scores.length; team++) {
        root.append(el("p", "", t("Team {n}: {score} points ({change})", {
            n: team + 1,
            score: game.lastResult.scores[team],
            change: game.lastResult.points[team],
        })));
    }
    if (game.lastResult.concealed) root.append(el("p", "", t("Concealed out: 200 bonus points.")));
}

function renderStatus(game, state, view) {
    const answeringPartner = view.private?.hands?.some((hand) => hand.canAnswerGoOut);
    const waitingForPartner = view.private?.hands?.some((hand) => hand.waitingForPartner);
    if (game.phase === "GameOver") {
        $("status").textContent = `🏆 ${game.winners.map((seat) =>
            aboutSeat(state, view, seat, "Your team wins!", "{name}'s team wins!")).join(" ")}`;
    } else if (game.phase === "RoundOver") {
        $("status").textContent = `🏁 ${t("Round {n} is over.", { n: game.roundNumber })}`;
    } else if (answeringPartner) {
        $("status").textContent = `👉 ${t("Your partner asks for permission to go out.")}`;
    } else if (waitingForPartner) {
        $("status").textContent = `⏳ ${t("Waiting for your partner's answer.")}`;
    } else if (handToAct(game, view)?.canPlayRedThree) {
        $("status").textContent = `👉 ${t("Play your red threes before continuing.")}`;
    } else if (view.isMe(game.turn)) {
        const hand = handToAct(game, view);
        $("status").textContent = hand?.canDraw || hand?.canTakeDiscard
            ? `👉 ${t("Draw from the stock or take the discard pile.")}`
            : `👉 ${t("Meld cards or discard one to end your turn.")}`;
    } else {
        $("status").textContent = `⏳ ${t("Waiting for {name}", { name: trickPlayerName(state, game.turn) })}`;
    }
}

const canasta = startSessionPage("Canasta", (game, state, view) => {
    if (!game) return;
    currentGame = game;
    currentView = view;
    renderStatus(game, state, view);
    $("canasta-info").textContent = t("Round {round} · Stock: {stock} · Discard pile: {discard}", {
        round: game.roundNumber,
        stock: game.deck,
        discard: game.discardCount,
    });

    const discard = $("canasta-discard-top");
    discard.replaceChildren();
    if (game.discard) discard.append(canastaCardElement(game.discard));
    $("canasta-discard-count").textContent = t("{n} cards", { n: game.discardCount });
    $("canasta-frozen").hidden = !game.discardFrozen;

    renderTeams(game, state);
    updateDrawnCards(game, state, view);
    renderHands(game, view);
    renderResult(game);

    const hand = handToAct(game, view);
    $("canasta-draw").disabled = !hand?.canDraw;
    $("canasta-take").disabled = !hand?.canTakeDiscard;
    $("canasta-meld").disabled = !hand?.canMeld || !selectedCards.size || selectedSeat !== hand.seat;
    $("canasta-discard-card").disabled = !hand?.canDiscard || selectedCards.size !== 1 || selectedSeat !== hand.seat;
    $("canasta-play-red-three").hidden = !hand?.canPlayRedThree;
    $("canasta-play-red-three").disabled = !hand?.canPlayRedThree || selectedSeat !== hand.seat
        || ![...selectedCards].some(canastaCardIsRedThree);
    const responseHand = view.private?.hands?.find((playerHand) => playerHand.canAnswerGoOut);
    $("canasta-ask-go-out").hidden = !hand?.canAskToGoOut;
    $("canasta-approve-go-out").hidden = !responseHand;
    $("canasta-decline-go-out").hidden = !responseHand;

    if (view.changed("action", [state.gameNumber, game.roundNumber, game.actions])) {
        playGameSound("card");
    }
    if (game.phase === "GameOver" && view.mySeats.some((seat) => game.winners.includes(seat))) {
        celebrate(state, "canasta-won");
    }
});

$("canasta-draw").addEventListener("click", () => drawCard(handToAct(currentGame, currentView)));
$("canasta-take").addEventListener("click", () => takeDiscard(handToAct(currentGame, currentView)));
$("canasta-meld").addEventListener("click", () => {
    const hand = handToAct(currentGame, currentView);
    if (hand && selectedSeat === hand.seat && selectedCards.size) {
        sendCanasta("MeldCanastaCards", hand.seat, Number($("canasta-rank").value), [...selectedCards]);
    }
});
$("canasta-discard-card").addEventListener("click", () => {
    const hand = handToAct(currentGame, currentView);
    const card = [...selectedCards][0];
    if (hand && selectedSeat === hand.seat && card) sendCanasta("DiscardCanastaCard", hand.seat, card);
});
$("canasta-play-red-three").addEventListener("click", () => {
    const hand = handToAct(currentGame, currentView);
    const card = [...selectedCards].find(canastaCardIsRedThree);
    if (hand?.canPlayRedThree && selectedSeat === hand.seat && card) {
        sendCanasta("PlayCanastaRedThree", hand.seat, card);
    }
});
$("canasta-ask-go-out").addEventListener("click", () => {
    const hand = handToAct(currentGame, currentView);
    if (hand?.canAskToGoOut) sendCanasta("AskCanastaPartnerToGoOut", hand.seat);
});
$("canasta-approve-go-out").addEventListener("click", () => {
    const hand = currentView?.private?.hands?.find((playerHand) => playerHand.canAnswerGoOut);
    if (hand) sendCanasta("AnswerCanastaGoOut", hand.seat, true);
});
$("canasta-decline-go-out").addEventListener("click", () => {
    const hand = currentView?.private?.hands?.find((playerHand) => playerHand.canAnswerGoOut);
    if (hand) sendCanasta("AnswerCanastaGoOut", hand.seat, false);
});
