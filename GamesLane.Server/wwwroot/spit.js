"use strict";

// Spit / Speed: two players play at once, without turns, a card one rank above or below the top card of either centre
// pile (the ace on the king or the two). In Spit each player's five stock piles are on the table for all to see; in Speed
// each has a hidden hand of five (in view.private) and a draw pile. To start a deal, and when neither can play, both tap
// Spit! (Flip! in Speed); after a big countdown of 3 seconds, cards turn up on the centre piles. The page shows the other
// player at the top, the centre piles in the middle, and the user (for observers, the first player) at the bottom.
// A card is played by tapping it (it is chosen) and then a pile, or by dragging it onto a pile.

const RANKS = { A: 14, J: 11, Q: 12, K: 13 };
const rankOf = (card) => RANKS[card.slice(0, -1)] ?? Number(card.slice(0, -1));
const fits = (card, top) => Boolean(top) && [1, 12].includes(Math.abs(rankOf(card) - rankOf(top)));
const sameRank = (a, b) => Boolean(a && b) && rankOf(a) === rankOf(b);

// The card chosen: its seat, the card and where it is (a stock pile, or -1 for the Speed hand).
let selected = null;
let currentGame = null;
let played = { from: null, at: -Infinity };
let lastDragEnd = -Infinity;
// The card being dragged, or dropped and sent to the server ({ seat, card, from }): its place shows a blank card until
// the drop is refused or the server has answered.
let lifted = null;

const SPIT_MIN_FIT = 0.5;
const SPIT_MAX_FIT = 3;
// The room left under the table for the Spit! button, when the user plays (a TV's table reaches the screen's bottom).
const SPIT_BUTTON_ROOM = 72;

// Sizes the table (--spit-fit scales its cards, gaps and counts) to the largest at which it fits the width inside its
// padding and the height down to the screen's bottom (and the Spit! button).
function fitSpitTable() {
    const table = $("spit-table");
    table.style.removeProperty("--spit-fit");
    if ($("game-screen").hidden) return;
    const bottom = screenBottom() - (tvDisplay ? 0 : SPIT_BUTTON_ROOM);
    const fits = () => {
        const style = getComputedStyle(table);
        const widest = Math.max(...Array.from(table.children, (child) => child.getBoundingClientRect().width));
        return widest <= table.clientWidth - parseFloat(style.paddingLeft) - parseFloat(style.paddingRight) + 1
            && table.getBoundingClientRect().bottom + scrollY <= bottom;
    };
    const setFit = (fit) => table.style.setProperty("--spit-fit", String(fit));
    let low = SPIT_MIN_FIT;
    let high = SPIT_MAX_FIT;
    setFit(high);
    if (fits()) return;
    setFit(low);
    if (!fits()) return;
    while (high - low > 0.02) {
        const fit = (low + high) / 2;
        setFit(fit);
        if (fits()) low = fit; else high = fit;
    }
    setFit(low);
}

addFitter(fitSpitTable);

const playerName = (state, seat) => state.seats[seat]?.name ?? t("Seat {n}", { n: seat + 1 });
const playerOf = (game, seat) => game.players.find((p) => p.seat === seat);
const callWord = (game) => (game.style === "Speed" ? t("Flip!") : t("Spit!"));

// A text about a seat: its "you" form for the viewer (unless they hold both seats), otherwise with its name.
function about(state, view, seat, you, other, values = {}) {
    return view.isMe(seat) && view.mySeats.length === 1 ? t(you, values) : t(other, { name: playerName(state, seat), ...values });
}

// Plays, moves and turn-ups are sent without showing errors: when both players go for the same pile, the first card
// counts and the other is refused. A dragged card's place stays as it is until the answer. When a play or move of
// `source` ({ seat, card, from }) to `place` is refused, the card slides back from there to its place with the "wrong"
// buzz, and a refused play also shows "Too slow!" by the pile.
function quietly(method, args, source = null, place = null) {
    selected = null;
    const sent = lifted;
    const settle = () => {
        if (lifted === sent) lifted = null;
        spit.refresh();
    };
    const refused = () => {
        const from = place && document.querySelector(`[data-drop="${place}"]`)?.getBoundingClientRect();
        settle();
        if (!source) return;
        playGameSound("wrong");
        const home = document.querySelector(`[data-card="${source.seat}:${source.card}"]`);
        if (home && from?.width) flyFrom(home, from, 0, 300);
        if (place?.startsWith("pile:") && from?.width) tooSlow(from);
    };
    ready.then(() => connection.invoke(method, spit.sessionId, ...args)).then(settle, refused);
}

// "Too slow!" over a centre pile for a moment: the other player's card got there first.
function tooSlow(rect) {
    const note = el("div", "spit-too-slow", t("Too slow!"));
    note.setAttribute("role", "status");
    note.style.left = `${rect.left + rect.width / 2}px`;
    note.style.top = `${rect.top + rect.height / 2}px`;
    document.body.append(note);
    setTimeout(() => note.remove(), 1200);
}

const pilesFor = (game, card) => (game.phase === "Playing" ? [0, 1].filter((i) => fits(card, game.piles[i].top)) : []);

const isSame = (a, b) => Boolean(a && b) && a.seat === b.seat && a.from === b.from && a.card === b.card;

// Whether the card `source` ({ seat, card, from }) can move to stock pile `index` of `seat`: one of its own other stock
// piles, empty or with a face-up card of the same rank on top (as the server checks).
function canMove(game, source, seat, index) {
    const pile = playerOf(game, seat)?.stock[index];
    const top = pile?.faceUp.at(-1) ?? null;
    const empty = pile ? pile.faceUp.length + pile.faceDown === 0 : false;
    return game.phase === "Playing" && source.from >= 0 && seat === source.seat
        && index !== source.from && (empty || sameRank(top, source.card));
}

// Puts the card `source` at `place` (data-drop: "pile:<i>", "stock:<seat>:<i>", or "none" for any other place on the
// table): it is played or moved when the rules allow it; otherwise it stays where it is, with the "wrong" buzz. The
// places it may go are not shown. Returns whether it was sent.
function putCard(game, source, place) {
    const [kind, a, b] = place.split(":");
    if (kind === "pile" && pilesFor(game, source.card).includes(Number(a))) {
        quietly("PlaySpitCard", [source.seat, source.card, Number(a)], source, place);
        return true;
    }
    if (kind === "stock" && canMove(game, source, Number(a), Number(b))) {
        quietly("MoveSpitCard", [source.seat, source.from, Number(b)], source, place);
        return true;
    }
    playGameSound("wrong");
    return false;
}

// Tapping a card chooses it, and tapping it again no longer chooses it. With a card chosen, tapping a place on the table
// puts the card there (see putCard), except another card of the Speed hand, which is chosen instead.
function tapCard(game, seat, card, from) {
    if (performance.now() - lastDragEnd < 300) return;
    const tapped = { seat, card, from };
    if (isSame(selected, tapped)) {
        selected = null;
    } else if (selected && from >= 0) {
        putCard(game, selected, `stock:${seat}:${from}`);
        return;
    } else {
        selected = tapped;
    }
    spit.refresh();
}

function tapPlace(game, place) {
    if (selected && performance.now() - lastDragEnd >= 300) putCard(game, selected, place);
}

// Dragging a card: a copy follows the pointer, and the card is put at the place on the table it is dropped on (marked
// data-drop; see putCard). Dropped back on its own place, or off the table, nothing happens. The page may be redrawn
// meanwhile, so the pointer is followed on the window.
function draggable(button, seat, card, from) {
    button.addEventListener("pointerdown", (event) => {
        if (event.button !== 0) return;
        let ghost = null;
        const move = (e) => {
            if (e.pointerId !== event.pointerId) return;
            if (!ghost && Math.hypot(e.clientX - event.clientX, e.clientY - event.clientY) > 8) {
                ghost = cardElement(card);
                ghost.classList.add("spit-ghost");
                document.body.append(ghost);
                lifted = { seat, card, from };
                spit.refresh();
            }
            if (ghost) Object.assign(ghost.style, { left: `${e.clientX}px`, top: `${e.clientY}px` });
        };
        const up = (e) => {
            if (e.pointerId !== event.pointerId) return;
            removeEventListener("pointermove", move);
            removeEventListener("pointerup", up);
            removeEventListener("pointercancel", up);
            if (!ghost) return;
            lastDragEnd = performance.now();
            ghost.style.pointerEvents = "none";
            const target = document.elementFromPoint(e.clientX, e.clientY);
            const place = target?.closest("[data-drop]")?.dataset.drop ?? "none";
            const dropped = e.type === "pointerup" && target?.closest("#spit-table")
                && place !== `stock:${seat}:${from}` && !(from < 0 && target.closest(`[data-hand="${seat}"]`));
            if (dropped && putCard(currentGame, { seat, card, from }, place)) {
                ghost.remove();
            } else {
                returnHome(ghost);
            }
        };
        addEventListener("pointermove", move);
        addEventListener("pointerup", up);
        addEventListener("pointercancel", up);
    });
}

// A dragged card dropped where it cannot go, or off the table, slides back to its place (data-lifted), which then shows
// it again.
function returnHome(ghost) {
    const settle = () => {
        ghost.remove();
        lifted = null;
        spit.refresh();
    };
    const home = document.querySelector("[data-lifted]")?.getBoundingClientRect();
    if (!home?.width || reducedMotion()) {
        settle();
        return;
    }
    const slide = ghost.animate([
        { left: ghost.style.left, top: ghost.style.top },
        { left: `${home.left + home.width / 2}px`, top: `${home.top + home.height / 2}px`, transform: "translate(-50%, -50%)" },
    ], { duration: 250, easing: "ease-out", fill: "forwards" });
    slide.onfinish = slide.oncancel = settle;
}

// The user's card at `from` (a stock pile, or -1 for the Speed hand), as a button to tap or drag. While it is dragged, its
// place shows what is under it instead (see stockElement), or in the Speed hand the table.
function cardButton(game, seat, card, from) {
    const face = isSame(lifted, { seat, card, from }) ? liftedPlace(el("span", "card spit-gap")) : cardElement(card);
    const button = el("button", "spit-card", face);
    button.type = "button";
    button.classList.toggle("chosen", isSame(selected, { seat, card, from }));
    button.addEventListener("click", (event) => {
        event.stopPropagation();
        tapCard(game, seat, card, from);
    });
    draggable(button, seat, card, from);
    button.dataset.card = `${seat}:${card}`;
    return button;
}

// A face-down pile (spit cards, a draw pile or a side pile) with its count.
function reserve(count, label) {
    const box = el("div", "spit-reserve", count > 0 ? cardElement() : el("span", "card spit-no-card"), el("span", "spit-count", String(count)));
    box.title = `${label}: ${count}`;
    return box;
}

const liftedPlace = (element) => {
    element.dataset.lifted = "1";
    return element;
};

// A Spit stock pile: its top card (face up, or the back of a card its player has not turned up yet: the user taps it to
// turn it up), with the cards under it peeking out above it, each a little higher, so their number can be seen (backs
// for face-down cards). While its top card is dragged, the card under it is the top one, or the table shows when there
// is none.
function stockElement(game, seat, pile, index, mine) {
    const total = pile.faceDown + pile.faceUp.length;
    const top = pile.faceUp.at(-1) ?? null;
    const dragged = mine && top !== null && isSame(lifted, { seat, card: top, from: index });
    let face;
    if (dragged) {
        const next = pile.faceUp.at(-2);
        face = liftedPlace(next ? cardElement(next) : total > 1 ? cardElement() : el("span", "card spit-gap"));
    } else if (top && mine) {
        face = cardButton(game, seat, top, index);
    } else if (top) {
        face = cardElement(top);
    } else if (total > 0 && mine) {
        face = el("button", "spit-card", cardElement());
        face.type = "button";
        face.title = t("Turn the card face up");
        face.setAttribute("aria-label", t("Turn the card face up"));
        face.addEventListener("click", (event) => {
            event.stopPropagation();
            if (selected) {
                tapPlace(game, `stock:${seat}:${index}`);
            } else {
                quietly("TurnUpSpitCard", [seat, index]);
            }
        });
    } else {
        face = total > 0 ? cardElement() : el("span", "card spit-no-card");
    }
    if (top && !dragged) face.dataset.card = `${seat}:${top}`;
    const below = [...Array(pile.faceDown).fill(null), ...pile.faceUp].slice(0, Math.max(0, total - (dragged ? 2 : 1)));
    const edges = below.map((card, i) => {
        const edge = card ? cardElement(card) : cardElement();
        edge.classList.add("spit-under");
        edge.style.setProperty("--i", String(below.length - i));
        edge.setAttribute("aria-hidden", "true");
        return edge;
    });
    const slot = el("div", "spit-stock", ...edges, face);
    slot.style.setProperty("--under", String(below.length));
    slot.title = t(total === 1 ? "1 card" : "{n} cards", { n: total });
    slot.dataset.drop = `stock:${seat}:${index}`;
    return slot;
}

// A player's side of the table: their name, cards and call, and in Spit their stock piles and spit cards, in Speed their
// hand (the user's own cards; others see the backs) and draw pile. On a portrait screen the user's side has the name under the cards; on a landscape screen it is beside them.
function sideElement(game, state, view, seat, near) {
    const player = playerOf(game, seat);
    const mine = view.isMe(seat);
    const sub = el("div", "spit-sub", el("span", "spit-tally", t(player.cards === 1 ? "1 card" : "{n} cards", { n: player.cards })));
    if (player.called && (game.phase === "Ready" || game.phase === "Playing")) sub.append(el("span", "rp-tag finished", callWord(game)));
    const head = el("div", "spit-head", seatLabel(state, seat, view), sub);
    let row;
    if (game.style === "Speed") {
        const hand = mine ? view.private?.hands.find((h) => h.seat === seat) : null;
        const cards = hand ? hand.cards.map((card) => cardButton(game, seat, card, -1)) : Array.from({ length: player.hand }, () => cardElement());
        const handRow = el("div", "spit-hand", ...cards);
        handRow.dataset.hand = String(seat);
        row = el("div", "spit-row", handRow, reserve(player.draw, t("Draw pile")));
    } else {
        row = el("div", "spit-row", el("div", "spit-stocks", ...player.stock.map((pile, i) => stockElement(game, seat, pile, i, mine))),
            reserve(player.spitCards, t("Spit cards")));
    }
    const side = el("div", `spit-player${mine ? " mine" : ""}`, ...(near ? [row, head] : [head, row]));
    side.dataset.seat = String(seat);
    return side;
}

// The centre piles (with Speed's side piles at both ends). While a card is chosen, the piles can be tapped (nothing shows
// which one it fits); at the end of a Spit deal, for the player who chooses, the piles to take are outlined.
function centreElement(game, choosing) {
    const piles = game.piles.map((pile, i) => {
        const face = pile.top ? cardElement(pile.top) : el("span", "card spit-no-card");
        const button = el("button", "spit-pile", face, el("span", "spit-count", t(pile.count === 1 ? "1 card" : "{n} cards", { n: pile.count })));
        button.type = "button";
        button.dataset.drop = `pile:${i}`;
        button.hidden = game.onePile !== null && game.onePile !== i && pile.count === 0;
        button.classList.toggle("target", choosing);
        button.disabled = game.phase === "Choosing" ? !choosing : !selected;
        button.addEventListener("click", (event) => {
            event.stopPropagation();
            if (choosing) {
                call("TakeSpitPile", spit.sessionId, game.chooser, i).catch(() => {});
            } else {
                tapPlace(game, `pile:${i}`);
            }
        });
        return button;
    });
    if (game.style !== "Speed") return el("div", "spit-piles", ...piles);
    return el("div", "spit-piles", reserve(game.sidePiles[0], t("Side pile")), ...piles, reserve(game.sidePiles[1], t("Side pile")));
}

// The status line: 👉 when the viewer must act (the status bar then turns gold), ⏳ while they wait and 🏆 for the winner.
function statusText(game, state, view, celebrating = false) {
    const waiting = game.players.filter((p) => !p.called).map((p) => p.seat);
    const mine = (seat) => view.isMe(seat);
    if (game.phase === "Over") {
        return `🏆 ${about(state, view, game.winner, "You win!", "{name} wins!")}`;
    }
    if (game.phase === "Choosing") {
        if (celebrating) return `🏆 ${about(state, view, game.chooser, "You played all your stock cards first", "{name} played all their stock cards first")}`;
        return mine(game.chooser) ? `👉 ${t("Take a centre pile")}` : `⏳ ${t("{name} chooses a centre pile", { name: playerName(state, game.chooser) })}`;
    }
    if (game.phase === "Countdown") {
        return `⏳ ${t("Get ready…")}`;
    }
    const toCall = waiting.some(mine);
    if (game.phase === "Ready") {
        if (toCall) return `👉 ${t(game.style === "Speed" ? "Tap Flip! when you are ready" : "Tap Spit! when you are ready")}`;
        return `⏳ ${t("Waiting for {name}", { name: waiting.map((seat) => playerName(state, seat)).join(", ") })}`;
    }
    if (game.stuck) {
        if (toCall) return `👉 ${t(game.style === "Speed" ? "Nobody can play. Tap Flip!" : "Nobody can play. Tap Spit!")}`;
        return view.isPlayer ? `⏳ ${t("Waiting for {name}", { name: waiting.map((seat) => playerName(state, seat)).join(", ") })}` : t("Nobody can play");
    }
    return view.isPlayer ? `👉 ${t("Play a card one rank above or below a centre card, as fast as you can")}` : `⚡ ${t("Both players play at once")}`;
}

// How the last Spit deal ended, while the next one is about to start.
function messageText(game, state, view) {
    const deal = game.lastDeal;
    if (!deal || (game.phase !== "Ready" && game.phase !== "Over")) return "";
    const parts = [deal.blocked ? t("Nobody could play, and no spit cards were left")
        : about(state, view, deal.firstOut, "You played all your stock cards first", "{name} played all their stock cards first")];
    if (game.phase === "Ready") {
        parts.push(...deal.players.map((p) => p.cards === 1 ? about(state, view, p.seat, "You now have 1 card", "{name} now has 1 card")
            : about(state, view, p.seat, "You now have {n} cards", "{name} now has {n} cards", { n: p.cards })));
        if (game.onePile !== null) parts.push(t("This deal has one centre pile"));
    }
    return sentences(parts);
}

// The countdown, once both players have called: a big 3, 2, 1 in the middle of the screen, a rising beep each
// second, then Spit! (or Flip!) with a burst as the cards turn up. It ends early if the cards turn up first.
const COUNTDOWN_SECONDS = 3;
let countdown = null;

const beep = (step) => (audio, at) => {
    const f = 440 * 2 ** ((step * 2) / 12);
    tone(audio, at, f, 0.25, { volume: 0.16, type: "square" });
    tone(audio, at, f / 2, 0.3, { volume: 0.1, type: "triangle" });
};

const burst = (audio, at) => {
    [523, 659, 784, 1047].forEach((f) => tone(audio, at, f, 0.8, { volume: 0.07, type: "sawtooth" }));
    noise(audio, at, 0.4, { volume: 0.3, frequency: 3000, q: 0.7 });
};

function showCount(text, go = false) {
    countdown.layer.replaceChildren(el("strong", `spit-countdown-number${go ? " go" : ""}`, text));
}

function startCountdown(key, word) {
    if (countdown?.key === key) return;
    stopCountdown();
    const layer = el("div", "spit-countdown");
    layer.setAttribute("role", "status");
    document.body.append(layer);
    countdown = { key, word, layer, left: COUNTDOWN_SECONDS, timer: 0, done: false };
    showCount(String(COUNTDOWN_SECONDS));
    playSound(beep(0));
    countdown.timer = setInterval(() => {
        countdown.left--;
        if (countdown.left > 0) {
            showCount(String(countdown.left));
            playSound(beep(COUNTDOWN_SECONDS - countdown.left));
        } else {
            finishCountdown();
        }
    }, 1000);
}

function finishCountdown() {
    if (!countdown || countdown.done) return;
    clearInterval(countdown.timer);
    countdown.done = true;
    showCount(countdown.word, true);
    playSound(burst);
    const { layer } = countdown;
    setTimeout(() => {
        layer.remove();
        if (countdown?.layer === layer) countdown = null;
    }, 800);
}

function stopCountdown() {
    if (!countdown) return;
    clearInterval(countdown.timer);
    countdown.layer.remove();
    countdown = null;
}

function noticeCountdown(game, state) {
    const key = `${state.gameNumber}:${game.countdowns}`;
    if (game.phase === "Countdown") {
        startCountdown(key, callWord(game));
    } else if (countdown?.key === key) {
        finishCountdown();
    } else if (countdown && !countdown.done) {
        stopCountdown();
    }
}

let dealCelebration = null;

function noticeDealWin(game, state, view) {
    if (dealCelebration && (game.phase !== "Choosing" || state.gameNumber !== dealCelebration.gameNumber
        || game.deal !== dealCelebration.deal || game.chooser !== dealCelebration.seat || !view.isMe(game.chooser))) {
        clearTimeout(dealCelebration.timer);
        dealCelebration = null;
    }
    const chooser = game.phase === "Choosing" ? playerOf(game, game.chooser) : null;
    const firstOut = chooser && chooser.stock.every((pile) => pile.faceDown === 0 && pile.faceUp.length === 0)
        ? chooser.seat : null;
    const deal = firstOut !== null ? { deal: game.deal, firstOut } : game.lastDeal;
    const changed = view.changed("deal-win", [state.gameNumber, deal?.deal ?? null]);
    if (changed && deal && deal.firstOut !== null
        && view.isMe(deal.firstOut) && !(game.phase === "Over" && view.isMe(game.winner))) {
        celebrate(state, `deal-${deal.deal}`);
        if (firstOut !== null && !matchMedia("(prefers-reduced-motion: reduce)").matches) {
            const pending = { gameNumber: state.gameNumber, deal: game.deal, seat: firstOut, timer: null };
            pending.timer = setTimeout(() => {
                if (dealCelebration !== pending) return;
                dealCelebration = null;
                view.refresh();
            }, 5200);
            dealCelebration = pending;
        }
    }
    return dealCelebration !== null;
}

// What changed for everyone, once (not when the page opens): a card played or moved makes the card's sound, and a new
// card played (not a stock card moved, nor cards turned up) lands on its pile from where it was on the screen before
// this update: its place in the stock piles or the user's hand (data-card), or else the player's hidden hand
// (data-hand). Without such a place, it is not animated.
function noticePlays(game, state, view) {
    if (view.changed("actions", [state.gameNumber, game.actions]) && game.actions > 0) {
        playGameSound("card");
    }
    const play = game.lastPlay;
    if (view.changed("play", [state.gameNumber, game.deal, play]) && play && game.piles[play.pile].top === play.card) {
        const source = document.querySelector(`[data-card="${play.seat}:${play.card}"]`)
            ?? document.querySelector(`[data-hand="${play.seat}"] .card:last-child`);
        const from = source?.getBoundingClientRect();
        played = from?.width ? { from, at: performance.now() } : { from: null, at: -Infinity };
    }
}

// The user's seats in the game that have not called yet: to start the deal, or once neither player can play.
const canCall = (game) => game.phase === "Ready" || (game.phase === "Playing" && game.stuck);
const toCall = (game, view) => (canCall(game) ? game.players.filter((p) => !p.called && view.isMe(p.seat)) : []);

const spit = startSessionPage("Spit", (game, state, view) => {
    currentGame = game;
    view.turnSound = false;
    const near = game.players.find((p) => view.isMe(p.seat))?.seat ?? game.players[0].seat;
    const far = game.players.find((p) => p.seat !== near).seat;
    const cards = game.style === "Speed"
        ? (view.private?.hands ?? []).flatMap((h) => h.cards.map((card) => `${h.seat}:${card}:-1`))
        : game.players.flatMap((p) => p.stock.map((pile, i) => `${p.seat}:${pile.faceUp.at(-1)}:${i}`));
    if (selected && !cards.includes(`${selected.seat}:${selected.card}:${selected.from}`)) selected = null;

    noticeShuffles(view, state, game.shuffles);
    noticePlays(game, state, view);
    noticeCountdown(game, state);
    const celebrating = noticeDealWin(game, state, view);
    if (game.phase === "Over" && view.isMe(game.winner)) celebrate(state, "win");

    $("status").textContent = statusText(game, state, view, celebrating);
    $("spit-far").replaceChildren(sideElement(game, state, view, far, false));
    const choosing = game.phase === "Choosing" && view.isMe(game.chooser) && !celebrating;
    $("spit-centre").replaceChildren(centreElement(game, choosing));
    $("spit-near").replaceChildren(sideElement(game, state, view, near, true));
    const message = choosing ? t("Choose one of the centre piles") : messageText(game, state, view);
    $("spit-message").textContent = message;
    $("spit-message").hidden = !message;
    $("spit-message").classList.toggle("choosing", choosing);
    const age = animationAge(played.at, 450);
    const landed = game.lastPlay && document.querySelector(`[data-drop="pile:${game.lastPlay.pile}"] .card`);
    if (age !== null && landed && played.from) flyFrom(landed, played.from, age);

    const calling = toCall(game, view);
    const button = $("spit-call");
    button.hidden = !view.isPlayer || !(game.phase === "Ready" || game.phase === "Playing");
    button.textContent = callWord(game);
    button.disabled = calling.length === 0;
    button.classList.toggle("urgent", calling.length > 0);
});

$("spit-call").addEventListener("click", () => {
    if (!currentGame) return;
    toCall(currentGame, spit).forEach((p) => call("CallSpit", spit.sessionId, p.seat).catch(() => {}));
});

// With a card chosen, a tap anywhere else on the table (a stock pile, an empty place, or no place at all) puts the card
// there, or buzzes.
$("spit-table").addEventListener("click", (event) => {
    if (!currentGame || !selected) return;
    tapPlace(currentGame, event.target.closest("[data-drop]")?.dataset.drop ?? "none");
});
