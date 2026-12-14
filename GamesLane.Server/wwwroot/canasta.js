"use strict";

const canastaCardFace = (card) => card.split("#")[0];
const canastaCardCopy = (card) => card.split("#")[1];

function canastaCardElement(card) {
    return cardElement(canastaCardFace(card), userSettings().cards, "BlackRed");
}
const rankName = (rank) => t(({ 2: "Wild cards", 11: "Jack", 12: "Queen", 13: "King", 14: "Ace" })[rank] ?? String(rank));
const canastaIsModern = () => currentGame?.variant === "ModernAmerican";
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
    return canastaIsModern() ? canastaCardRank(card) === 3 : face === "3♦" || face === "3♥";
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
let selectionVersion = 0;
let canastaActionPending = false;

const TABLE_SHOWN_KEY = "canasta.tableShown";
const TABLE_IDS = { head: "canasta-round", toggle: "canasta-toggle-table", body: "canasta-table-body", players: "canasta-players" };

function handToAct(game, view) {
    return view.private?.hands?.find((hand) => hand.seat === game.turn) ?? null;
}

function clearSelection() {
    selectedCards = new Set();
    selectionVersion++;
}

function sendCanasta(method, seat, ...args) {
    if (canastaActionPending) return;
    const version = selectionVersion;
    canastaActionPending = true;
    canasta.refresh();
    call(method, canasta.sessionId, seat, ...args).then(() => {
        if (selectionVersion === version) clearSelection();
    }).catch(() => {}).finally(() => {
        canastaActionPending = false;
        canasta.refresh();
    });
}

function drawCard(hand) {
    if (hand?.canDraw) sendCanasta("DrawCanastaCard", hand.seat);
}

// At the start of the turn the discard pile can always be tapped: when it cannot be taken, the server says why.
function takeDiscard(hand) {
    if (hand?.canDraw || hand?.canTakeDiscard) sendCanasta("TakeCanastaDiscard", hand.seat);
}

function newlyDrawnCards(action, previousCards, cards) {
    if (!["Drew", "DrewTurnCard", "PlayedRedThree", "TookDiscard"].includes(action?.kind)) return [];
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

function renderCard(card, selected, drawn, enabled, myTurn, onClick) {
    const button = document.createElement("button");
    button.type = "button";
    button.disabled = !enabled;
    button.className = `rp-card canasta-card${drawn ? " just-drawn" : ""}`;
    button.setAttribute("aria-label", t("Card {card}", { card: canastaCardFace(card) }));
    button.setAttribute("aria-pressed", selected ? "true" : "false");
    const face = canastaCardElement(card);
    // On the player's turn, the cards that cannot be picked yet are greyed, as in Final Card.
    face.classList.toggle("unplayable", !enabled && myTurn);
    face.classList.toggle("chosen", selected);
    button.append(face);
    button.addEventListener("click", onClick);
    return button;
}

function toggleCanastaCardSelection(hand, card) {
    if (handToAct(currentGame, currentView)?.canPlayRedThree || card === hand.takingDiscardCard) return;
    if (selectedSeat !== hand.seat) {
        selectedSeat = hand.seat;
        clearSelection();
    }
    if (selectedCards.has(card)) {
        selectedCards.delete(card);
    } else if (canastaCardIsWild(card)) {
        selectedCards.add(card);
    } else {
        const rank = canastaCardRank(card);
        for (const candidate of hand.cards) {
            if (!canastaCardIsWild(candidate) && canastaCardRank(candidate) === rank) {
                selectedCards.add(candidate);
            }
        }
    }
    selectionVersion++;
}

function syncCanastaSelection(game, view) {
    const active = handToAct(game, view);
    if (active?.canPlayRedThree) {
        const redThrees = active.cards.filter(canastaCardIsRedThree);
        if (selectedSeat !== active.seat || selectedCards.size !== redThrees.length
            || redThrees.some((card) => !selectedCards.has(card))) {
            selectedSeat = active.seat;
            selectedCards = new Set(redThrees);
            selectionVersion++;
        }
        return;
    }

    // While taking the discard pile, its top card stays selected: it must be melded.
    if (active?.takingDiscardCard && (selectedSeat !== active.seat || !selectedCards.has(active.takingDiscardCard))) {
        if (selectedSeat !== active.seat) selectedCards = new Set();
        selectedSeat = active.seat;
        selectedCards.add(active.takingDiscardCard);
        selectionVersion++;
    }

    const hand = view.private?.hands?.find((candidate) => candidate.seat === selectedSeat);
    const cards = new Set(hand?.cards ?? []);
    for (const card of selectedCards) {
        if (!cards.has(card)) {
            selectedCards.delete(card);
            selectionVersion++;
        }
    }
}

function canastaMeldComposition(rank, cards, meld) {
    const natural = cards.filter((card) => !canastaCardIsWild(card));
    const wilds = cards.length - natural.length;
    if (rank === 3) {
        return cards.length >= 3 && cards.length <= 4 && wilds === 0
            && cards.every((card) => canastaCardRank(card) === 3 && !canastaCardIsRedThree(card));
    }
    return rank >= 4 && rank <= 14 && cards.length > 0
        && natural.every((card) => canastaCardRank(card) === rank)
        && natural.length + (meld?.cards.length ?? 0) >= 2
        && (meld || cards.length >= 3)
        && wilds + (meld?.cards.filter(canastaCardIsWild).length ?? 0) <= 3;
}

function canastaMeldGroupsValid(cards, melds, wildRank) {
    const groups = new Map();
    for (const card of cards) {
        const rank = canastaCardIsWild(card) ? wildRank : canastaCardRank(card);
        if (!rank) return false;
        if (!groups.has(rank)) groups.set(rank, []);
        groups.get(rank).push(card);
    }
    return groups.size > 0 && [...groups].every(([rank, group]) =>
        canastaMeldComposition(rank, group, melds.find((meld) => meld.rank === rank)));
}

function canastaWildRanks(cards, melds) {
    if (canastaIsModern()) {
        const naturals = cards.filter((card) => !canastaCardIsWild(card)).map(canastaCardRank);
        const ranks = new Set([...naturals, ...melds.filter((meld) => meld.rank !== 2).map((meld) => meld.rank)]);
        if (!naturals.length) ranks.add(2);
        return [...ranks].sort((a, b) => a - b);
    }
    const ranks = new Set([
        ...cards.filter((card) => !canastaCardIsWild(card)).map(canastaCardRank),
        ...melds.map((meld) => meld.rank),
    ]);
    return [...ranks].filter((rank) => rank >= 4 && canastaMeldGroupsValid(cards, melds, rank))
        .sort((a, b) => a - b);
}

function renderCanastaActions(game, view) {
    const hand = handToAct(game, view);
    const cards = hand && selectedSeat === hand.seat ? [...selectedCards] : [];
    const team = game.teams.find((candidate) => candidate.seats.includes(hand?.seat));
    const melds = team?.melds ?? [];
    const hasWild = cards.some(canastaCardIsWild);
    const wildOnly = hasWild && cards.every(canastaCardIsWild);
    const ranks = hasWild ? canastaWildRanks(cards, melds) : [];
    const showRank = !!hand?.canMeld && ranks.length > 1;
    const rankSelect = $("canasta-rank");
    const previousRank = rankSelect.value;
    $("canasta-rank-label").hidden = !showRank;
    rankSelect.hidden = !showRank;
    if (showRank) {
        rankSelect.replaceChildren();
        const placeholder = el("option", "", t("Choose…"));
        placeholder.value = "";
        rankSelect.append(placeholder);
        for (const rank of ranks) {
            const option = el("option", "", rankName(rank));
            option.value = String(rank);
            rankSelect.append(option);
        }
        if (ranks.some((rank) => String(rank) === previousRank)) rankSelect.value = previousRank;
    } else {
        rankSelect.replaceChildren();
    }

    const modern = canastaIsModern();
    const possible = modern ? cards.length > 0 && (!hasWild || ranks.length > 0)
        : hasWild ? ranks.length > 0 : canastaMeldGroupsValid(cards, melds, null);
    $("canasta-no-meld").hidden = modern || !(hand?.canMeld && wildOnly && !melds.length);
    $("canasta-meld").hidden = !hand?.canMeld || !possible;
    $("canasta-meld").disabled = canastaActionPending || (showRank && !rankSelect.value);
    $("canasta-discard-card").hidden = !hand?.canDiscard || cards.length !== 1;
    $("canasta-discard-card").disabled = canastaActionPending;
    $("canasta-undo-take").hidden = !hand?.canUndoTakingDiscard;
    $("canasta-undo-take").disabled = canastaActionPending;
    $("canasta-play-red-three").hidden = !(hand?.canPlayRedThree || hand?.canLayThree);
    $("canasta-play-red-three").disabled = canastaActionPending;
    $("canasta-special-hand").hidden = !hand?.canDeclareSpecialHand;
    $("canasta-special-hand").disabled = canastaActionPending;
}

// The top table: the stock (face down) and the discard pile's top card, each with its count underneath, and Frozen
// under a frozen discard pile. At the start of the user's turn both are buttons to draw from. While a player is taking
// the discard pile, it is faded.
function renderPiles(game, view) {
    const hand = handToAct(game, view);
    const pile = (face, label, title, enabled, onTap) => {
        const button = el("button", "canasta-pile", face, el("span", "canasta-pile-label", label));
        button.type = "button";
        button.title = title;
        button.setAttribute("aria-label", `${title}: ${label}`);
        button.disabled = canastaActionPending || !enabled;
        button.addEventListener("click", onTap);
        return button;
    };
    const top = game.discard ? canastaCardElement(game.discard) : el("span", "card yaniv-no-card");
    top.classList.toggle("faded", game.takingDiscardSeat != null);
    const discard = pile(top, t("{n} cards", { n: game.discardCount }), t("Take discard pile"),
        !!(hand?.canDraw || hand?.canTakeDiscard), () => takeDiscard(hand));
    if (game.discardFrozen) discard.append(el("span", "canasta-frozen", t("Frozen")));
    $("canasta-piles").replaceChildren(
        pile(cardElement(), t("{n} cards", { n: game.deck }), t("Draw from stock"), !!hand?.canDraw, () => drawCard(hand)),
        discard);
}

// The bottom table: its head (the round and the target), a line per player with their team, cards and team score (the
// player to play outlined), then each team's red threes and melds.
function renderPlayers(game, state, view) {
    const head = [t("Round {n}", { n: game.roundNumber }), t("To {n} points", { n: game.target })].join(" · ");
    renderTrickTable(view, TABLE_SHOWN_KEY, TABLE_IDS, head, game.playersState.map((p) => {
        const team = game.teams.find((candidate) => candidate.team === p.team);
        const item = el("li", null, el("span", "rp-start", seatLabel(state, p.seat, view),
            ...(game.players > 2 ? [el("span", "rp-tag", t("Team {n}", { n: p.team + 1 }))] : [])),
            el("span", "rp-end", el("span", "rp-count", `🂠 ${p.cardCount}`),
                el("strong", "trick-player-score", t("{points} points", { points: team?.score ?? 0 }))));
        item.classList.toggle("turn", game.phase === "Playing" && game.turn === p.seat);
        return item;
    }));
}

function renderTeams(game, state) {
    const root = $("canasta-teams");
    root.replaceChildren();
    for (const team of game.teams) {
        const section = el("section", "canasta-team");
        section.append(el("h3", "", game.players > 2
            ? `${t("Team {n}", { n: team.team + 1 })} · ${team.seats.map((seat) => trickPlayerName(state, seat)).join(", ")}`
            : trickPlayerName(state, team.seats[0])));
        if (team.redThrees) {
            section.append(el("p", "canasta-red-threes",
                t(canastaIsModern() ? "Threes: {n}" : "Red threes: {n}", { n: team.redThrees })));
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

// How much of a card, from its button's left edge, shows its top-left corner (rank and suit). GamesLane cards measure
// their corner; the classic card art has its index in about the left fifth of the card.
function canastaCornerWidth(button) {
    const left = button.getBoundingClientRect().left;
    const corner = button.querySelector(".card-corner:not(.bottom)");
    if (corner) return corner.getBoundingClientRect().right - left;
    const face = button.querySelector(".card")?.getBoundingClientRect();
    return face ? face.left - left + face.width * 0.21 : button.offsetWidth;
}

// Lays a hand's cards out in rows that fit the panel: the cards overlap as much as needed while each one's corner
// (rank and suit) stays visible, and the hand takes more rows only when that is not enough. A row's last card is in
// full.
function layoutCanastaCards(cards) {
    const slots = cards._slots ?? [];
    if (!slots.length) return;
    cards.replaceChildren(el("div", "canasta-row", ...slots));
    const buttons = slots.map((slot) => slot.firstElementChild);
    const card = Math.max(...buttons.map((button) => button.offsetWidth));
    const style = getComputedStyle(cards);
    const width = cards.clientWidth - parseFloat(style.paddingLeft) - parseFloat(style.paddingRight);
    if (!card || width <= 0) return;

    const min = Math.min(card, Math.max(...buttons.map(canastaCornerWidth)) + 4);
    const max = card * 0.62;
    const perRow = Math.max(1, Math.floor((width - card) / min) + 1);
    const rows = Math.ceil(slots.length / perRow);
    const size = Math.ceil(slots.length / rows);
    cards.replaceChildren();
    for (let start = 0; start < slots.length; start += size) {
        const group = slots.slice(start, start + size);
        const step = group.length > 1 ? Math.min(max, (width - card) / (group.length - 1)) : card;
        group.forEach((slot, index) => {
            slot.style.flex = index === group.length - 1 ? "none" : `0 0 ${step}px`;
        });
        cards.append(el("div", "canasta-row", ...group));
    }
}

function layoutAllCanastaCards() {
    for (const cards of $("canasta-hands").querySelectorAll(".canasta-cards")) layoutCanastaCards(cards);
}

new ResizeObserver(layoutAllCanastaCards).observe($("canasta-hands"));

// The user's hands, as in the other card games: one panel per seat they hold, light gold and glowing on that seat's
// turn, with the turn's buttons in the panel of the seat to play (or to answer a partner). Observers and TVs see none.
function renderHands(game, view) {
    const root = $("canasta-hands");
    const area = $("canasta-hand-area");
    const controls = $("canasta-hand-controls");
    area.append(controls);
    root.replaceChildren();
    const hands = tvDisplay ? [] : view.private?.hands ?? [];
    area.hidden = !hands.length;
    const controlsSeat = (hands.find((hand) => hand.seat === game.turn) ?? hands.find((hand) => hand.canAnswerGoOut) ?? hands[0])?.seat;

    for (const hand of hands) {
        const myTurn = game.phase === "Playing" && game.turn === hand.seat;
        const section = el("div", `my-hand rp-hand canasta-hand${myTurn ? " my-turn" : ""}`);
        section.dataset.seat = String(hand.seat);
        if (hands.length > 1) section.append(el("h4", "", t("Seat {n}", { n: hand.seat + 1 })));
        const cards = el("div", "canasta-cards card-row rp-cards");
        const slots = [];
        // The cards can be picked only once the player has drawn (or is taking the discard pile), or at the start of a turn
        // with red threes to replace.
        const enabled = !!(hand.canMeld || hand.canDiscard || hand.canPlayRedThree);
        for (const card of canastaCardSort(hand.cards)) {
            const selected = selectedSeat === hand.seat && selectedCards.has(card);
            const button = renderCard(card, selected, drawnCards.has(card), enabled, myTurn, () => {
                toggleCanastaCardSelection(hand, card);
                canasta.refresh();
            });
            slots.push(el("span", "rp-slot", button));
        }
        // While taking the discard pile, the rest of it waits face down at the end of the hand.
        for (let i = 0; i < (hand.faceDownCards ?? 0); i++) {
            slots.push(el("span", "rp-slot", el("span", "canasta-card canasta-face-down", cardElement())));
        }
        cards._slots = slots;
        section.append(cards);
        if (hand.seat === controlsSeat) section.append(controls);
        root.append(section);
        layoutCanastaCards(cards);
    }
}

const CANASTA_SPECIAL_HANDS = {
    Straight: "Straight", Pairs: "Seven pairs", PairsWithWilds: "Seven pairs with wild cards", Garbage: "Garbage",
};

// After a round, in the top table: a line per team with its players, how it went out (concealed or with a special
// hand), the winners, and the points gained or lost with the score.
function renderResult(game, state, view) {
    const result = game.lastResult;
    const shown = game.phase !== "Playing" && result && result.round === game.roundNumber;
    $("canasta-result").hidden = !shown;
    $("canasta-result").replaceChildren(...(shown ? trickResult(game.teams.map((team) => {
        const out = result.outSeat != null && team.seats.includes(result.outSeat);
        return {
            who: team.seats.map((seat) => seatLabel(state, seat, view)),
            tags: [
                ...(out && result.concealed ? [[t("Concealed out: 200 bonus points."), "finished"]] : []),
                ...(out && result.specialHand ? [[t("Special hand: {hand}", { hand: t(CANASTA_SPECIAL_HANDS[result.specialHand]) }), "finished"]] : []),
                ...(team.seats.some((seat) => game.winners.includes(seat)) ? [[`🏆 ${t("Winner")}`, "finished"]] : []),
            ],
            points: `${result.points[team.team] > 0 ? "+" : ""}${result.points[team.team]} · ${t("{n} points", { n: result.scores[team.team] })}`,
        };
    })) : []));
}

function renderStatus(game, state, view) {
    const answeringPartner = view.private?.hands?.some((hand) => hand.canAnswerGoOut);
    const waitingForPartner = view.private?.hands?.some((hand) => hand.waitingForPartner);
    if (game.phase === "GameOver") {
        const seat = game.winners.find((winner) => view.isMe(winner)) ?? game.winners[0];
        $("status").textContent = `🏆 ${game.players === 2
            ? aboutSeat(state, view, seat, "You win!", "{name} wins!")
            : aboutSeat(state, view, seat, "Your team wins!", "{name}'s team wins!")}`;
    } else if (game.phase === "RoundOver") {
        $("status").textContent = `🏁 ${t("Round {n} is over.", { n: game.roundNumber })}`;
    } else if (answeringPartner) {
        $("status").textContent = `👉 ${t("Your partner asks for permission to go out.")}`;
    } else if (waitingForPartner) {
        $("status").textContent = `⏳ ${t("Waiting for your partner's answer.")}`;
    } else if (handToAct(game, view)?.canPlayRedThree) {
        $("status").textContent = `👉 ${t("Play your red threes before continuing.")}`;
    } else if (handToAct(game, view)?.canUndoTakingDiscard) {
        $("status").textContent = `👉 ${t("Meld the top card of the discard pile, or undo.")}`;
    } else if (game.takingDiscardSeat != null && !view.isMe(game.takingDiscardSeat)) {
        $("status").textContent = `⏳ ${t("{name} is taking the discard pile.", { name: trickPlayerName(state, game.takingDiscardSeat) })}`;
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
    renderPiles(game, view);
    renderPlayers(game, state, view);
    renderTeams(game, state);
    updateDrawnCards(game, state, view);
    syncCanastaSelection(game, view);
    renderHands(game, view);
    renderResult(game, state, view);

    const hand = handToAct(game, view);
    renderCanastaActions(game, view);
    const responseHand = view.private?.hands?.find((playerHand) => playerHand.canAnswerGoOut);
    $("canasta-ask-go-out").hidden = !hand?.canAskToGoOut;
    $("canasta-approve-go-out").hidden = !responseHand;
    $("canasta-decline-go-out").hidden = !responseHand;
    $("canasta-ask-go-out").disabled = canastaActionPending;
    $("canasta-approve-go-out").disabled = canastaActionPending;
    $("canasta-decline-go-out").disabled = canastaActionPending;

    $("next-round").hidden = !(view.isPlayer && game.phase === "RoundOver");
    if (view.changed("action", [state.gameNumber, game.roundNumber, game.actions])) {
        playGameSound("card");
        if (game.lastAction?.kind === "DrewTurnCard") {
            showBanner(t("Turn card!"), t("8 cards are left in the stock."), "small", "card");
        }
    }
    if (game.phase === "GameOver" && view.mySeats.some((seat) => game.winners.includes(seat))) {
        celebrate(state, "canasta-won");
    }
});

wireTrickTable(TABLE_SHOWN_KEY, TABLE_IDS.toggle, () => canasta.refresh());
$("next-round").addEventListener("click", () => call("NextRound", canasta.sessionId, currentGame?.roundNumber ?? 0).catch(() => {}));
$("canasta-rank").addEventListener("change", () => canasta.refresh());
$("canasta-meld").addEventListener("click", () => {
    const hand = handToAct(currentGame, currentView);
    if (hand && selectedSeat === hand.seat && selectedCards.size) {
        const cards = [...selectedCards];
        const team = currentGame.teams.find((candidate) => candidate.seats.includes(hand.seat));
        const ranks = cards.some(canastaCardIsWild) ? canastaWildRanks(cards, team?.melds ?? []) : [];
        const wildRank = ranks.length > 1 ? Number($("canasta-rank").value) : ranks[0] ?? null;
        sendCanasta("MeldCanastaMultiple", hand.seat, cards, wildRank);
    }
});
$("canasta-discard-card").addEventListener("click", () => {
    const hand = handToAct(currentGame, currentView);
    const card = [...selectedCards][0];
    if (hand && selectedSeat === hand.seat && card) sendCanasta("DiscardCanastaCard", hand.seat, card);
});
$("canasta-undo-take").addEventListener("click", () => {
    const hand = handToAct(currentGame, currentView);
    if (hand?.canUndoTakingDiscard) sendCanasta("UndoCanastaTakingDiscard", hand.seat);
});
$("canasta-play-red-three").addEventListener("click", () => {
    const hand = handToAct(currentGame, currentView);
    if (hand?.canPlayRedThree && selectedSeat === hand.seat) {
        sendCanasta("PlayCanastaRedThrees", hand.seat);
    }
});
$("canasta-special-hand").addEventListener("click", () => {
    const hand = handToAct(currentGame, currentView);
    if (hand?.canDeclareSpecialHand) sendCanasta("DeclareCanastaSpecialHand", hand.seat);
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
