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
let canastaWildSelects = new Map();

const TABLE_SHOWN_KEY = "canasta.tableShown";
const TABLE_IDS = { head: "canasta-round", toggle: "canasta-toggle-table", body: "canasta-table-body", players: "canasta-teams" };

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

// The selected cards by the rank of the meld each joins: a wild card joins the rank `wildRanks` gives it, in the order
// of the wild cards in `cards`.
function canastaMeldGroups(cards, wildRanks) {
    const groups = new Map();
    let wild = 0;
    for (const card of cards) {
        const rank = canastaCardIsWild(card) ? wildRanks?.[wild++] : canastaCardRank(card);
        if (!rank) return null;
        if (!groups.has(rank)) groups.set(rank, []);
        groups.get(rank).push(card);
    }
    return groups;
}

function canastaMeldGroupsValid(cards, melds, wildRanks) {
    const groups = canastaMeldGroups(cards, wildRanks);
    return !!groups?.size && [...groups].every(([rank, group]) =>
        canastaMeldComposition(rank, group, melds.find((meld) => meld.rank === rank)));
}

// Modern American, as the server checks it: whether each group joins its meld (a new one only with two natural cards;
// wild cards only in a first meld, at most two, or in a meld of five natural cards, or in a wild-card meld).
function canastaModernGroupsValid(cards, melds, wildRanks, initial) {
    const groups = canastaMeldGroups(cards, wildRanks);
    return !!groups?.size && [...groups].every(([rank, group]) => {
        const meld = melds.find((candidate) => candidate.rank === rank);
        const wilds = group.filter(canastaCardIsWild).length;
        const naturals = group.length - wilds;
        if ((meld?.cards.length ?? 0) + group.length > 7) return false;
        if (rank === 2) return naturals === 0 && (meld?.cards.length ?? 0) + group.length >= 3;
        if (wilds && (rank === 7 || melds.some((candidate) => candidate.rank === 2 && candidate.cards.length < 7))) return false;
        if (wilds && !meld && (!initial || naturals < 2 || wilds > 2)) return false;
        if (wilds && meld && (meld.cards.filter((card) => !canastaCardIsWild(card)).length < 5
            || meld.cards.filter(canastaCardIsWild).length + wilds > 2)) return false;
        return !!meld || (group.length >= 3 && naturals >= 2);
    });
}

// The ranks a selected wild card may join: those of the selected natural cards and of the team's melds, and in Modern
// American a wild-card meld when no natural card is selected.
function canastaWildTargets(cards, melds) {
    const naturals = cards.filter((card) => !canastaCardIsWild(card)).map(canastaCardRank);
    if (canastaIsModern()) {
        const ranks = new Set([...naturals, ...melds.filter((meld) => meld.rank !== 2).map((meld) => meld.rank)]);
        if (!naturals.length) ranks.add(2);
        return [...ranks].sort((a, b) => a - b);
    }
    return [...new Set([...naturals, ...melds.map((meld) => meld.rank)])].filter((rank) => rank >= 4).sort((a, b) => a - b);
}

// The ranks all the selected wild cards can join together.
function canastaWildRanks(cards, melds) {
    const targets = canastaWildTargets(cards, melds);
    if (canastaIsModern()) return targets;
    const wilds = cards.filter(canastaCardIsWild);
    return targets.filter((rank) => canastaMeldGroupsValid(cards, melds, wilds.map(() => rank)));
}

// The ranks each selected wild card may join when the wild cards can also be shared between melds, or none when they
// all go to one meld. Wild cards are interchangeable here, so each sharing is tried once, as ranks in order.
function canastaWildSplitRanks(cards, team) {
    const melds = team?.melds ?? [];
    const modern = canastaIsModern();
    const targets = canastaWildTargets(cards, melds);
    const count = cards.filter(canastaCardIsWild).length;
    const valid = (ranks) => modern
        ? canastaModernGroupsValid(cards, melds, ranks, !team?.hasMelded)
        : canastaMeldGroupsValid(cards, melds, ranks);
    const limit = (rank) => (modern ? (rank === 2 ? 7 : 2) : 3);
    const used = new Set();
    let split = false;
    const share = (from, ranks) => {
        if (ranks.length === count) {
            if (valid(ranks)) {
                ranks.forEach((rank) => used.add(rank));
                split ||= new Set(ranks).size > 1;
            }
            return;
        }
        for (let i = from; i < targets.length; i++) {
            if (ranks.filter((rank) => rank === targets[i]).length < limit(targets[i])) share(i, [...ranks, targets[i]]);
        }
    };
    if (count > 1) share(0, []);
    return split ? [...used].sort((a, b) => a - b) : [];
}

// The rank each selected wild card joins, in their order in `cards`: as chosen for each card when they can be shared
// between melds, otherwise the one rank they can join (or the rank chosen for them all). Null when not chosen yet.
function canastaChosenWildRanks(cards, team) {
    const wilds = cards.filter(canastaCardIsWild);
    if (!wilds.length) return [];
    if (canastaWildSplitRanks(cards, team).length) {
        const ranks = wilds.map((card) => Number(canastaWildSelects.get(card)?.value) || null);
        return ranks.every(Boolean) ? ranks : null;
    }
    const ranks = canastaWildRanks(cards, team?.melds ?? []);
    const rank = ranks.length > 1 ? Number($("canasta-rank").value) || null : ranks[0] ?? null;
    return rank ? wilds.map(() => rank) : null;
}

// A choice of meld for each selected wild card, when they can be shared between melds.
function renderCanastaWildChoices(cards, ranks) {
    const previous = new Map([...canastaWildSelects].map(([card, select]) => [card, select.value]));
    canastaWildSelects = new Map();
    const choices = canastaCardSort(cards.filter(canastaCardIsWild)).map((card) => {
        const select = el("select", "");
        const placeholder = el("option", "", t("Choose…"));
        placeholder.value = "";
        select.append(placeholder);
        for (const rank of ranks) {
            const option = el("option", "", rankName(rank));
            option.value = String(rank);
            select.append(option);
        }
        if (ranks.some((rank) => String(rank) === previous.get(card))) select.value = previous.get(card);
        canastaWildSelects.set(card, select);
        const face = canastaCardFace(card);
        return el("label", "canasta-wild", t("{card} counted as", { card: face === "JOKER" ? t("Joker") : face }), select);
    });
    $("canasta-wilds").replaceChildren(...choices);
    $("canasta-wilds").hidden = !choices.length;
}

function renderCanastaActions(game, view) {
    const hand = handToAct(game, view);
    const cards = hand && selectedSeat === hand.seat ? [...selectedCards] : [];
    const team = game.teams.find((candidate) => candidate.seats.includes(hand?.seat));
    const melds = team?.melds ?? [];
    const hasWild = cards.some(canastaCardIsWild);
    const wildOnly = hasWild && cards.every(canastaCardIsWild);
    const splitRanks = hand?.canMeld ? canastaWildSplitRanks(cards, team) : [];
    renderCanastaWildChoices(splitRanks.length ? cards : [], splitRanks);
    const ranks = hasWild ? canastaWildRanks(cards, melds) : [];
    const showRank = !!hand?.canMeld && !splitRanks.length && ranks.length > 1;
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
        : hasWild ? ranks.length > 0 || splitRanks.length > 0 : canastaMeldGroupsValid(cards, melds, null);
    $("canasta-no-meld").hidden = modern || !(hand?.canMeld && wildOnly && !melds.length);
    $("canasta-meld").hidden = !hand?.canMeld || !possible;
    $("canasta-meld").disabled = canastaActionPending || (showRank && !rankSelect.value)
        || (splitRanks.length > 0 && !canastaChosenWildRanks(cards, team));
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
// under a frozen discard pile. At the start of the user's turn both are buttons to draw from; later in the turn, with one
// card selected, the discard pile discards it (as Discard selected card). While a player is taking the discard pile, it
// is faded and shows only the rest of the pile, face down, until the top card is melded.
function renderPiles(game, view) {
    const hand = handToAct(game, view);
    const toDiscard = hand?.canDiscard && selectedSeat === hand.seat && selectedCards.size === 1 ? [...selectedCards][0] : null;
    const pile = (face, label, title, enabled, onTap) => {
        const button = el("button", "canasta-pile", face, el("span", "canasta-pile-label", label));
        button.type = "button";
        button.title = title;
        button.setAttribute("aria-label", `${title}: ${label}`);
        button.disabled = canastaActionPending || !enabled;
        button.addEventListener("click", onTap);
        return button;
    };
    const taking = game.takingDiscardSeat != null;
    const top = game.discard ? canastaCardElement(game.discard)
        : taking && game.discardCount > 0 ? cardElement() : el("span", "card yaniv-no-card");
    top.classList.toggle("faded", taking);
    const discard = toDiscard
        ? pile(top, t(game.discardCount === 1 ? "1 card" : "{n} cards", { n: game.discardCount }), t("Discard selected card"), true,
            () => sendCanasta("DiscardCanastaCard", hand.seat, toDiscard))
        : pile(top, t(game.discardCount === 1 ? "1 card" : "{n} cards", { n: game.discardCount }), t("Take discard pile"),
            !!(hand?.canDraw || hand?.canTakeDiscard), () => takeDiscard(hand));
    if (game.discardFrozen) discard.append(el("span", "canasta-frozen", t("Frozen")));
    $("canasta-piles").replaceChildren(
        pile(cardElement(), t(game.deck === 1 ? "1 card" : "{n} cards", { n: game.deck }), t("Draw from stock"), !!hand?.canDraw, () => drawCard(hand)),
        discard);
}

// The bottom table: its head (the round and the target), then a box per team: its players, each with their cards (the
// player to play outlined), the team's score, then its red threes and melds. On a TV the round and the target are above
// the piles, and each team's box, a column of its own, has the team's result after a round under its players.
function renderPlayers(game, state, view) {
    const round = t("Round {n}", { n: game.roundNumber });
    const target = t("To {n} points", { n: game.target });
    $("canasta-tv-head").replaceChildren(el("span", "", round), el("span", "", target));
    const result = tvDisplay ? canastaShownResult(game) : null;
    renderTrickTable(view, TABLE_SHOWN_KEY, TABLE_IDS, [round, target].join(" · "), game.teams.map((team) => {
        const section = el("section", "canasta-team");
        const players = team.seats.map((seat) => {
            const cards = game.playersState.find((p) => p.seat === seat)?.cardCount ?? 0;
            const player = el("span", "canasta-team-player", seatLabel(state, seat, view), el("span", "rp-count", `🂠 ${cards}`));
            player.classList.toggle("turn", game.phase === "Playing" && game.turn === seat);
            return player;
        });
        section.append(el("h3", "canasta-team-head",
            ...(game.players > 2 ? [el("span", "rp-tag", t("Team {n}", { n: team.team + 1 }))] : []),
            ...players,
            el("strong", "trick-player-score", t("{points} points", { points: team.score }))));
        if (result) section.append(el("div", "trick-result", ...trickResult([{ ...canastaResultRow(game, state, view, team), who: [] }])));
        const melds = el("div", "canasta-melds");
        if (team.redThrees.length) {
            melds.append(el("div", "canasta-meld", el("strong", "", t(canastaIsModern() ? "3's" : "Red 3's")),
                el("span", "canasta-meld-cards", ...team.redThrees.map((card) => canastaCardElement(card)))));
        }
        for (const meld of canastaMeldOrder(team.melds)) melds.append(canastaMeldElement(meld));
        if (!team.melds.length && !team.redThrees.length) melds.append(el("p", "canasta-empty", t("No melds yet")));
        section.append(melds);
        return section;
    }));
}

// A team's melds in the order shown: complete canastas first, then the others, each from most cards to fewest.
function canastaMeldOrder(melds) {
    return [...melds].sort((a, b) => Number(b.isCanasta) - Number(a.isCanasta) || b.cards.length - a.cards.length);
}

// The card on top of a complete canasta squared up as at the table: a red natural card on a natural canasta, a black
// one on a mixed canasta.
function canastaTopCard(meld) {
    const naturals = meld.cards.filter((card) => !canastaCardIsWild(card));
    const red = (card) => /[♥♦]$/.test(canastaCardFace(card));
    return naturals.find((card) => red(card) === meld.isNatural) ?? naturals[0] ?? meld.cards[0];
}

// A meld on the bottom table, with its number of cards: a complete canasta, highlighted, as one card on a pile (its
// kind shown by the top card's color); any other meld as overlapping cards showing their corners. Only black 3's and a
// wild-card meld are named, since the cards show the other ranks.
function canastaMeldElement(meld) {
    const row = el("div", meld.isCanasta ? "canasta-meld canasta-complete" : "canasta-meld");
    if (meld.rank === 3 || meld.rank === 2) row.append(el("strong", "", meld.rank === 3 ? t("Black 3's") : rankName(2)));
    row.append(meld.isCanasta
        ? el("span", "canasta-meld-cards canasta-stack", canastaCardElement(canastaTopCard(meld)))
        : el("span", "canasta-meld-cards", ...meld.cards.map((card) => canastaCardElement(card))),
    el("span", "canasta-meld-count", `×${meld.cards.length}`));
    return row;
}

// On a TV, the melds' cards are as large as lets each team's melds fit its column, but no larger than the piles' cards.
function fitCanastaMelds() {
    const teams = $("canasta-teams");
    teams.style.removeProperty("--canasta-meld-card");
    const pile = document.querySelector("#canasta-piles .card");
    if (!tvDisplay || !pile || $("canasta-table-body").hidden) return;
    const columns = [...teams.querySelectorAll(".canasta-team")];
    const fits = () => columns.every((column) => column.scrollHeight <= column.clientHeight + 1
        && column.scrollWidth <= column.clientWidth + 1);
    let low = 8;
    let high = parseFloat(getComputedStyle(pile).fontSize);
    teams.style.setProperty("--canasta-meld-card", `${high}px`);
    if (fits()) return;
    while (high - low > 0.5) {
        const size = (low + high) / 2;
        teams.style.setProperty("--canasta-meld-card", `${size}px`);
        if (fits()) low = size; else high = size;
    }
    teams.style.setProperty("--canasta-meld-card", `${low}px`);
}

addFitter(fitCanastaMelds);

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

// The round's result, shown between rounds, or null.
function canastaShownResult(game) {
    const result = game.lastResult;
    return game.phase !== "Playing" && result && result.round === game.roundNumber ? result : null;
}

// A team's line in the round's result: its players, how it went out (concealed or with a special hand), whether it
// won, and the points gained or lost with the score.
function canastaResultRow(game, state, view, team) {
    const result = canastaShownResult(game);
    const out = result.outSeat != null && team.seats.includes(result.outSeat);
    return {
        who: team.seats.map((seat) => seatLabel(state, seat, view)),
        tags: [
            ...(out && result.concealed ? [[t("Concealed out: 200 bonus points"), "finished"]] : []),
            ...(out && result.specialHand ? [[t("Special hand: {hand}", { hand: t(CANASTA_SPECIAL_HANDS[result.specialHand]) }), "finished"]] : []),
            ...(team.seats.some((seat) => game.winners.includes(seat)) ? [[`🏆 ${t("Winner")}`, "finished"]] : []),
        ],
        points: `${result.points[team.team] > 0 ? "+" : ""}${result.points[team.team]} · ${t("{n} points", { n: result.scores[team.team] })}`,
    };
}

// After a round, in the top table: a line per team (on a TV, in the team's column instead).
function renderResult(game, state, view) {
    const shown = !tvDisplay && !!canastaShownResult(game);
    $("canasta-result").hidden = !shown;
    $("canasta-result").replaceChildren(...(shown ? trickResult(game.teams.map((team) => canastaResultRow(game, state, view, team))) : []));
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
        $("status").textContent = `🏁 ${t("Round {n} is over", { n: game.roundNumber })}`;
    } else if (answeringPartner) {
        $("status").textContent = `👉 ${t("Your partner asks for permission to go out")}`;
    } else if (waitingForPartner) {
        $("status").textContent = `⏳ ${t("Waiting for your partner's answer")}`;
    } else if (handToAct(game, view)?.canPlayRedThree) {
        $("status").textContent = `👉 ${t("Play your red threes before continuing")}`;
    } else if (handToAct(game, view)?.canUndoTakingDiscard) {
        $("status").textContent = `👉 ${t("Meld the top card of the discard pile, or undo")}`;
    } else if (game.takingDiscardSeat != null && !view.isMe(game.takingDiscardSeat)) {
        $("status").textContent = `⏳ ${t("{name} is taking the discard pile", { name: trickPlayerName(state, game.takingDiscardSeat) })}`;
    } else if (view.isMe(game.turn)) {
        const hand = handToAct(game, view);
        $("status").textContent = hand?.canDraw || hand?.canTakeDiscard
            ? `👉 ${t("Draw from the stock or take the discard pile")}`
            : `👉 ${t("Meld cards or discard one to end your turn")}`;
    } else {
        $("status").textContent = `⏳ ${t("Waiting for {name}", { name: trickPlayerName(state, game.turn) })}`;
    }
}

const canasta = startSessionPage("Canasta", (game, state, view) => {
    if (!game) return;
    currentGame = game;
    currentView = view;
    renderStatus(game, state, view);
    renderPlayers(game, state, view);
    updateDrawnCards(game, state, view);
    syncCanastaSelection(game, view);
    renderPiles(game, view);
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
            showBanner(t("Turn card!"), t("8 cards are left in the stock"), "small", "card");
        }
    }
    if (game.phase === "GameOver" && view.mySeats.some((seat) => game.winners.includes(seat))) {
        celebrate(state, "canasta-won");
    }
});

wireTrickTable(TABLE_SHOWN_KEY, TABLE_IDS.toggle, () => canasta.refresh());
$("next-round").addEventListener("click", () => call("NextRound", canasta.sessionId, currentGame?.roundNumber ?? 0).catch(() => {}));
$("canasta-rank").addEventListener("change", () => canasta.refresh());
$("canasta-wilds").addEventListener("change", () => canasta.refresh());
$("canasta-meld").addEventListener("click", () => {
    const hand = handToAct(currentGame, currentView);
    if (hand && selectedSeat === hand.seat && selectedCards.size) {
        const cards = [...selectedCards];
        const team = currentGame.teams.find((candidate) => candidate.seats.includes(hand.seat));
        sendCanasta("MeldCanastaMultiple", hand.seat, cards, canastaChosenWildRanks(cards, team));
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
