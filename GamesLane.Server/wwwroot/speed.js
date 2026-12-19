"use strict";

// Speed: two players play at once, without turns (see race.js), each from a hidden hand of five (in view.private) that
// fills up from their draw pile: by the player tapping the draw pile, or after every card played. To start, and when
// neither can play or draw, both tap Flip!, and each side pile turns up a card on its centre pile. The page shows the centre piles with their side piles on top, then the user's own hand, then the
// players' table with the cards each has in hand and in their draw pile. A card is played by tapping it (it is chosen)
// and then a pile, or by dragging it onto a pile. Nothing shows which cards can be played or where.

const TABLE_SHOWN_KEY = "speed.tableShown";
const narrowScreen = matchMedia("(max-width: 600px)");

// The players' table: until a player shows or hides it (remembered on this device), hidden on phones and shown on
// computers. Observers always see it.
const tableShown = () => {
    const saved = localStorage.getItem(TABLE_SHOWN_KEY);
    return saved === null ? !narrowScreen.matches : saved === "1";
};

// The card chosen ({ seat, card }), and the card being dragged or sent to the server: its place in the hand shows a
// blank until the drop is refused or the server has answered.
let selected = null;
let lifted = null;
let currentGame = null;
let played = { from: null, at: -Infinity };
let lastDragEnd = -Infinity;

const playerName = (state, seat) => state.seats[seat]?.name ?? t("Seat {n}", { n: seat + 1 });
const playerOf = (game, seat) => game.players.find((p) => p.seat === seat);
const isSame = (a, b) => Boolean(a && b) && a.seat === b.seat && a.card === b.card;
// Where a card flies from or to for a seat: the user's hands, or the seat's line in the table (on a TV, under the piles).
const PLAYERS_LIST = tvDisplay ? "speed-piles" : "speed-players";
const HAND_SIZE = 5;

// A text about a seat: its "you" form for the viewer (unless they hold both seats), otherwise with its name.
function about(state, view, seat, you, other, values = {}) {
    return view.isMe(seat) && view.mySeats.length === 1 ? t(you, values) : t(other, { name: playerName(state, seat), ...values });
}

const drawPileText = (n) => t(n === 1 ? "Draw pile: 1 card" : "Draw pile: {n} cards", { n });

// Plays are sent without showing errors: when both players go for the same pile, the first card counts and the other
// is refused. Then the card slides back from the pile to the hand with the "wrong" buzz, and "Too slow!" shows by the pile.
function playQuietly(source, pile) {
    selected = null;
    if (!isSame(lifted, source)) {
        lifted = source;
        speed.refresh();
    }
    const sent = lifted;
    const settle = () => {
        if (lifted === sent) lifted = null;
        speed.refresh();
    };
    const refused = () => {
        const from = document.querySelector(`[data-drop="pile:${pile}"]`)?.getBoundingClientRect();
        settle();
        playGameSound("wrong");
        const home = document.querySelector(`[data-card="${source.seat}:${source.card}"]`);
        if (home && from?.width) {
            flyFrom(home, from, 0, 300);
            tooSlow(from);
        }
    };
    ready.then(() => connection.invoke("PlaySpeedCard", speed.sessionId, source.seat, source.card, pile)).then(settle, refused);
}

// Puts the card `source` on centre pile `pile` (or null for any other place): it is played when it fits, otherwise it
// stays in the hand with the "wrong" buzz. Returns whether it was sent.
function putCard(game, source, pile) {
    if (game.phase === "Playing" && pile !== null && fits(source.card, game.piles[pile]?.top)) {
        playQuietly(source, pile);
        return true;
    }
    playGameSound("wrong");
    return false;
}

// Tapping a card chooses it, tapping it again no longer chooses it, and tapping another card of the hand chooses that
// one. With a card chosen, tapping a centre pile puts the card there (see putCard).
function tapCard(seat, card) {
    if (performance.now() - lastDragEnd < 300) return;
    const tapped = { seat, card };
    selected = isSame(selected, tapped) ? null : tapped;
    speed.refresh();
}

function tapPile(game, pile) {
    if (selected && performance.now() - lastDragEnd >= 300) putCard(game, selected, pile);
}

// Dragging a card: a copy follows the pointer, and the card is put on the centre pile it is dropped on (see putCard).
// Dropped anywhere but the piles, it slides back. The page may be redrawn meanwhile, so the pointer is
// followed on the window.
function draggable(button, seat, card) {
    button.addEventListener("pointerdown", (event) => {
        if (event.button !== 0) return;
        let ghost = null;
        const move = (e) => {
            if (e.pointerId !== event.pointerId) return;
            if (!ghost && Math.hypot(e.clientX - event.clientX, e.clientY - event.clientY) > 8) {
                ghost = cardElement(card);
                ghost.classList.add("spit-ghost");
                document.body.append(ghost);
                lifted = { seat, card };
                speed.refresh();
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
            const drop = target?.closest("[data-drop]")?.dataset.drop;
            const pile = drop ? Number(drop.split(":")[1]) : null;
            const dropped = e.type === "pointerup" && Boolean(target?.closest("#speed-piles"));
            if (dropped && putCard(currentGame, { seat, card }, pile)) {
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

// A dragged card dropped where it cannot go slides back to its place in the hand (data-lifted), which then shows it again.
function returnHome(ghost) {
    const settle = () => {
        ghost.remove();
        lifted = null;
        speed.refresh();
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

// Draws a card from the user's draw pile (when players draw by hand): a hand that is full, or a draw pile with nothing
// left, only shows a short note over the pile, and the server is not asked.
function drawCard(game, hand, button) {
    const player = playerOf(game, hand.seat);
    if (game.phase !== "Playing") return;
    if (hand.cards.length >= HAND_SIZE || player.draw === 0) {
        quickNote(t(player.draw === 0 && hand.cards.length < HAND_SIZE ? "Your draw pile is empty" : "Your hand is full"),
            button.getBoundingClientRect());
        return;
    }
    ready.then(() => connection.invoke("DrawSpeedCard", speed.sessionId, hand.seat))
        .catch((err) => quickNote(errorText(err), button.getBoundingClientRect()));
}

// The user's draw pile, face down with its count, to tap for a card.
function drawPile(game, hand) {
    const count = playerOf(game, hand.seat).draw;
    const title = drawPileText(count);
    const face = count > 0 ? cardElement() : el("span", "card speed-no-card");
    if (game.phase !== "Playing") face.classList.add("unplayable");
    const button = el("button", "speed-pile speed-draw", face, el("span", "speed-pile-label", String(count)));
    button.type = "button";
    button.title = title;
    button.setAttribute("aria-label", title);
    button.addEventListener("click", () => drawCard(game, hand, button));
    return button;
}

// One of the user's hands: its cards, as buttons to tap or drag while the cards can be played, otherwise with the shared
// look of cards that cannot be played yet. When players draw by hand, their draw pile is beside the cards.
function handPanel(game, hand) {
    const playing = game.phase === "Playing";
    const slots = hand.cards.map((card) => {
        const source = { seat: hand.seat, card };
        if (isSame(lifted, source)) {
            const gap = el("span", "card spit-gap");
            gap.dataset.lifted = "1";
            gap.dataset.card = `${hand.seat}:${card}`;
            return el("span", "rp-slot", gap);
        }
        const face = cardElement(card);
        if (!playing) {
            face.classList.add("unplayable");
            return el("span", "rp-slot", face);
        }
        face.classList.toggle("chosen", isSame(selected, source));
        const button = el("button", "rp-card", face);
        button.type = "button";
        button.dataset.card = `${hand.seat}:${card}`;
        button.addEventListener("click", () => tapCard(hand.seat, card));
        draggable(button, hand.seat, card);
        return el("span", "rp-slot", button);
    });
    const panel = el("div", "my-hand rp-hand speed-hand", ...(game.drawByHand ? [drawPile(game, hand)] : []),
        el("div", "card-row rp-cards", ...slots));
    panel.dataset.hand = String(hand.seat);
    return panel;
}

// The piles on top, for everyone: each centre pile with its side pile beside it (face down, with its count). While a
// card is chosen, the centre piles can be tapped (nothing shows which one it fits). On a TV, the two players are side
// by side under them, as blocks of two lines (see tvPlayerPill in common.js).
function renderPiles(game, state, view) {
    const pile = (face, label, title) => {
        const box = el("button", "speed-pile", face, el("span", "speed-pile-label", label));
        box.type = "button";
        box.title = title;
        box.setAttribute("aria-label", title);
        return box;
    };
    const side = (i) => {
        const count = game.sidePiles[i];
        const box = pile(count > 0 ? cardElement() : el("span", "card speed-no-card"), String(count), `${t("Side pile")}: ${count}`);
        box.disabled = true;
        return box;
    };
    const centres = game.piles.map((p, i) => {
        const box = pile(p.top ? cardElement(p.top) : el("span", "card speed-no-card"), cardCountText(p.count), cardCountText(p.count));
        box.dataset.drop = `pile:${i}`;
        box.disabled = !(selected && game.phase === "Playing");
        box.classList.add("centre");
        box.addEventListener("click", () => tapPile(game, i));
        return box;
    });
    const cards = el("div", "speed-pile-cards", side(0), ...centres, side(1));
    if (!tvDisplay) {
        $("speed-piles").replaceChildren(cards);
        return;
    }
    const players = el("ol", "speed-tv-players", ...game.players.map((p) => tvPlayerPill(state, view, p.seat, {
        tags: [...calledTag(game, p), ...winsTag(game, p)],
        cards: t("Hand: {n}", { n: p.hand }),
        points: drawPileText(p.draw),
        turn: game.phase === "Over" && game.winner === p.seat,
    })));
    $("speed-piles").replaceChildren(cards, players);
}

// Flip! by a player who has called it and waits for the other.
const calledTag = (game, player) => (player.called && (game.phase === "Ready" || game.phase === "Playing")
    ? [el("span", "rp-tag finished", t("Flip!"))] : []);

// A player's wins, or points, in a match (not in a single game).
const winsTag = (game, player) => (game.target === 1 ? []
    : [el("span", "rp-tag", t(game.byPoints ? "Points: {n}" : "Wins: {n}", { n: game.wins[game.players.indexOf(player)] }))]);

// A player in the table: their name, Flip! once called, their wins in a match, and the cards in their hand and in their
// draw pile.
function playerItem(game, state, view, player) {
    const start = el("span", "rp-start", seatLabel(state, player.seat, view), ...calledTag(game, player), ...winsTag(game, player));
    const end = el("span", "rp-end", el("span", "rp-count", t("Hand: {n}", { n: player.hand })),
        el("span", "rp-count", drawPileText(player.draw)));
    const item = el("li", null, start, end);
    item.dataset.seat = String(player.seat);
    item.classList.toggle("turn", game.phase === "Over" && game.winner === player.seat);
    return item;
}

// The status line: 👉 when the viewer must act (the status bar then turns gold), ⏳ while they wait and 🏆 for the winner.
function statusText(game, state, view) {
    const waiting = game.players.filter((p) => !p.called).map((p) => p.seat);
    const waitingText = () => `⏳ ${t("Waiting for {name}", { name: waiting.map((seat) => playerName(state, seat)).join(", ") })}`;
    const toCall = waiting.some((seat) => view.isMe(seat));
    if (game.phase === "Over") {
        return `🏆 ${game.byPoints ? about(state, view, game.winner, ...scoreTexts(game.gained), { n: game.gained })
            : about(state, view, game.winner, "You win!", "{name} wins!")}`;
    }
    if (game.phase === "Countdown") return `⏳ ${t("Get ready…")}`;
    if (game.phase === "Ready") return toCall ? `👉 ${t("Tap Flip! when you are ready")}` : waitingText();
    if (game.stuck) {
        if (toCall) return `👉 ${t("Nobody can play. Tap Flip!")}`;
        return view.isPlayer ? waitingText() : t("Nobody can play");
    }
    const mine = (view.private?.hands ?? []).filter((h) => view.isMe(h.seat));
    if (view.isPlayer && mine.length > 0 && mine.every((h) => !h.canPlay && h.canDraw)) return `👉 ${t("Tap your draw pile to draw a card")}`;
    return view.isPlayer ? `👉 ${t("Play a card one rank above or below a centre card, as fast as you can")}` : `⚡ ${t("Both players play at once")}`;
}

// The texts of the winner of a game that scores points, for the points scored.
function scoreTexts(points) {
    return points === 1 ? ["You win and score 1 point", "{name} wins and scores 1 point"]
        : ["You win and score {n} points", "{name} wins and scores {n} points"];
}

// What changed for everyone, once (not when the page opens): a card played makes the card's sound and lands on its pile
// from where it was before this update: the user's card in their hand, or else the player's line in the table (on a TV,
// under the piles).
function noticePlays(game, state, view) {
    if (view.changed("actions", [state.gameNumber, game.actions]) && game.actions > 0) {
        playGameSound("card");
    }
    const play = game.lastPlay;
    if (view.changed("play", [state.gameNumber, play]) && play && game.piles[play.pile].top === play.card) {
        const from = document.querySelector(`[data-card="${play.seat}:${play.card}"]`)?.getBoundingClientRect()
            ?? seatSpot(view, play.seat, "speed-hands", PLAYERS_LIST);
        played = from?.width ? { from, at: performance.now() } : { from: null, at: -Infinity };
    }
}

// The user's seats in the game that have not called yet: to start, or once neither player can play.
const canCall = (game) => game.phase === "Ready" || (game.phase === "Playing" && game.stuck);
const toCall = (game, view) => (canCall(game) ? game.players.filter((p) => !p.called && view.isMe(p.seat)) : []);

const speed = startSessionPage("Speed", (game, state, view) => {
    currentGame = game;
    view.turnSound = false;
    const hands = (view.private?.hands ?? []).filter((h) => playerOf(game, h.seat));
    if (selected && !hands.some((h) => h.seat === selected.seat && h.cards.includes(selected.card))) selected = null;
    if (game.phase !== "Playing") selected = null;

    noticeShuffles(view, state, game.shuffles);
    noticePlays(game, state, view);
    noticeCountdown(game, state, t("Flip!"));

    $("status").textContent = statusText(game, state, view);
    renderPiles(game, state, view);
    $("speed-hands").replaceChildren(...hands.map((hand) => handPanel(game, hand)));
    const shown = !view.isPlayer || tableShown();
    $("speed-toggle-table").hidden = !view.isPlayer;
    $("speed-toggle-table").textContent = t(shown ? "Hide table" : "Show table");
    $("speed-table-body").hidden = !shown;
    $("speed-players").replaceChildren(...game.players.map((p) => playerItem(game, state, view, p)));
    $("speed-round").textContent = game.target === 1 ? t("Players") : matchFacts(game).filter(Boolean).join(" · ");
    $("next-round").hidden = !(view.isPlayer && game.phase === "Over" && state.phase !== "Over");
    const age = animationAge(played.at, 450);
    const landed = game.lastPlay && document.querySelector(`[data-drop="pile:${game.lastPlay.pile}"] .card`);
    if (age !== null && landed && played.from) flyFrom(landed, played.from, age);

    const calling = toCall(game, view);
    const button = $("speed-call");
    button.hidden = !view.isPlayer || !(game.phase === "Ready" || game.phase === "Playing");
    button.disabled = calling.length === 0;
    button.classList.toggle("urgent", calling.length > 0);
});

$("next-round").addEventListener("click", () => {
    if (currentGame) call("NextRound", speed.sessionId, currentGame.round).catch(() => {});
});

$("speed-call").addEventListener("click", () => {
    if (!currentGame) return;
    toCall(currentGame, speed).forEach((p) => call("CallSpeed", speed.sessionId, p.seat).catch(() => {}));
});
$("speed-toggle-table").addEventListener("click", () => {
    localStorage.setItem(TABLE_SHOWN_KEY, tableShown() ? "0" : "1");
    speed.refresh();
});
narrowScreen.addEventListener("change", () => speed.refresh());
