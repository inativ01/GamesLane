"use strict";

// Final Card: players take turns playing a card that matches the pile's color, number or symbol, or a card without a
// color; a player who cannot (or does not want to) play draws. Israeli Style adds Plus, Star, Transparent Star, Crown, +3 and
// +3 Breaker. Each player's own cards come in view.private. The table (the piles, what just happened and the
// players) is on top, and the user's own hands below it.

const COLORS = ["Red", "Yellow", "Green", "Blue"];
const COLOR_LETTERS = { R: "Red", Y: "Yellow", G: "Green", B: "Blue" };
const VALUE_NAMES = { S: "Stop", R: "Change Direction", "+": "Plus", "*": "Star" };
// The cards without a color, by their value after the "W": names and GamesLane card faces.
const COLORLESS_NAMES = { W: "Change Color", "+4": "Change Color +4", "*": "Transparent Star", C: "Crown", "+3": "+3", "+3X": "+3 Breaker" };
const COLORLESS_FACES = { W: "COLOR", "+4": "+4", "*": "STAR", C: "CROWN", "+3": "+3", "+3X": "+3X" };

// Each color is drawn as the suit of that color on the GamesLane cards.
const COLOR_SUITS = { R: "♥", Y: "♦", G: "♣", B: "♠" };

const TABLE_SHOWN_KEY = "finalCard.tableShown";
const narrowScreen = matchMedia("(max-width: 600px)");

// The players' table: until a player shows or hides it (remembered on this device), hidden on phones and shown on
// computers. Observers always see it.
const tableShown = () => {
    const saved = localStorage.getItem(TABLE_SHOWN_KEY);
    return saved === null ? !narrowScreen.matches : saved === "1";
};

// A card's color ("Wild" for the cards without a color) and value ("0" to "9", "S", "R", "+2", "+" or "*"; without a
// color "W", "+4", "*", "C", "+3" or "+3X") from its short text.
function parseCard(text) {
    if (text[0] === "W") {
        return { color: "Wild", value: text === "W" ? "W" : text.slice(1) };
    }
    return { color: COLOR_LETTERS[text[0]], value: text.slice(1) };
}

// A color's name with its suit, e.g. "Red ♥" (the suit as text, not as an emoji).
const colorText = (color) => `${t(color)} ${COLOR_SUITS[color[0]]}\uFE0E`;

// A card's name, e.g. "Red ♥ 7" or "Change Color".
function cardName(text) {
    const { color, value } = parseCard(text);
    if (color === "Wild") {
        return t(COLORLESS_NAMES[value]);
    }
    return t("{color} {value}", { color: colorText(color), value: VALUE_NAMES[value] ? t(VALUE_NAMES[value]) : value });
}

// A text marked to be shown in a color (see showRichText): a color with its suit, or a card's name in its color.
const marked = (color, text) => `\u0001${color}\u0002${text}\u0003`;
const markedColor = (color) => marked(color, colorText(color));
const markedCardName = (text) => (text[0] === "W" ? cardName(text) : marked(parseCard(text).color, cardName(text)));

// Shows a text in an element, each marked part as a label in its color, with the suit drawn as on the cards.
function showRichText(element, text) {
    const parts = text.split(/\u0001(\w+)\u0002([^\u0003]*)\u0003/);
    element.replaceChildren(...parts.flatMap((part, i) => {
        if (i % 3 === 1) return [];
        if (i % 3 === 0) return part ? [part] : [];
        const color = parts[i - 1];
        const suit = COLOR_SUITS[color[0]];
        const [before, after] = part.split(`${suit}\uFE0E`);
        return [el("span", `final-card-named ${color.toLowerCase()}`, before, suitShape(suit, "final-card-suit"), after)];
    }));
}

// A color's name with its suit drawn as on the cards, for the color to play and the color choices.
const colorLabel = (color) => [t(color), " ", suitShape(COLOR_SUITS[color[0]], "final-card-suit")];

// Whether playing a card needs a color chosen: a Change Color, a Change Color +4, or a Transparent Star after a Crown.
function choosesColor(game, text) {
    const { color, value } = parseCard(text);
    return color === "Wild" && (value === "W" || value === "+4" || (value === "*" && game.anyCard && !game.starColor));
}

// A card, always a GamesLane card (the classic cards have no Stop, Change Direction or cards without a color): "R7" is
// drawn as 7♥, "R*" as a red star, "W" as COLOR, "W*" as a transparent star, "WC" as CROWN and "W+4" as +4. A card without a color on the
// pile (but a Crown) has a ring of the color to play.
function finalCard(text, chosenColor = null) {
    const { color, value } = parseCard(text);
    const card = cardElement(color === "Wild" ? COLORLESS_FACES[value] : (value === "*" ? "STAR" : value) + COLOR_SUITS[text[0]], "New", "Four");
    if (chosenColor && color === "Wild" && value !== "C") {
        card.classList.add(`chose-${chosenColor.toLowerCase()}`);
    }
    card.title = cardName(text);
    card.setAttribute("aria-label", card.title);
    return card;
}

const playerName = (state, seat) => state.seats[seat]?.name ?? t("Seat {n}", { n: seat + 1 });
const playerOf = (game, seat) => game.players.find((p) => p.seat === seat);

// A text about a seat: its "you" form for the viewer (unless they hold several seats), otherwise with its name.
function about(state, view, seat, you, other, values = {}) {
    return view.isMe(seat) && view.mySeats.length === 1 ? t(you, values) : t(other, { name: playerName(state, seat), ...values });
}

const drawText = (n) => (n > 1 ? t("Draw {n} cards", { n }) : t("Draw a card"));

// The status line: 👉 when the viewer must act (the status bar then turns gold), ⏳ while they wait, 🏁 after a hand and
// 🏆 for the winner. Penalty cards to draw come first.
function statusText(game, state, view) {
    if (game.phase === "GameOver") {
        return game.end === "Score"
            ? `🏆 ${about(state, view, game.winner, "You win with {n} points!", "{name} wins with {n} points!", { n: playerOf(game, game.winner).score })}`
            : `🏆 ${about(state, view, game.winner, "You win!", "{name} wins!")}`;
    }
    if (game.phase === "HandOver") {
        const result = game.lastResult;
        return `🏁 ${about(state, view, result.seat, "You win hand {n} and score {points} points", "{name} wins hand {n} and scores {points} points",
            { n: game.handNumber, points: result.points })}`;
    }
    const owing = game.players.filter((p) => p.penaltyCards > 0);
    const mine = owing.find((p) => view.isMe(p.seat));
    if (mine) {
        return `👉 ${view.mySeats.length > 1 ? `${playerName(state, mine.seat)}: ` : ""}${drawText(mine.penaltyCards)}`;
    }
    if (game.waitingForPenalty) {
        return `⏳ ${t("Waiting for {name} to draw cards", { name: owing.map((p) => playerName(state, p.seat)).join(", ") })}`;
    }
    if (!view.isMe(game.turn)) {
        return `⏳ ${t("Waiting for {name}", { name: playerName(state, game.turn) })}`;
    }
    const action = game.canChallenge ? t("Challenge the Change Color +4, or draw {n} cards", { n: game.pendingDraw })
        : game.threeBy !== null ? t("Answer the +3 with a +3 Breaker or a Crown, or draw 3 cards")
        : game.starColor ? t("Play more {color} cards, or close the Star", { color: markedColor(game.starColor) })
        : game.pendingDraw > 0 && game.style === "Israeli" ? t("Stack a +2 or play a Crown, or draw {n} cards", { n: game.pendingDraw })
        : game.pendingDraw > 0 ? t("Stack a draw card, or draw {n} cards", { n: game.pendingDraw })
        : game.hasDrawn ? t("Play the card you drew, or keep it")
        : game.anyCard ? t("Play any card, or draw")
            : t("Play a card, or draw");
    return `👉 ${view.mySeats.length > 1 ? `${playerName(state, game.turn)}: ` : ""}${action}`;
}

// What happened in the last action, in sentences.
function eventText(game, state, view, e) {
    const say = (you, other, values = {}) => about(state, view, e.seat, you, other, values);
    switch (e.kind) {
        case "TurnedUp":
            return t("{card} is turned up", { card: markedCardName(e.card) });
        case "Played":
            return e.color
                ? say("You played {card} and chose {color}", "{name} played {card} and chose {color}", { card: markedCardName(e.card), color: markedColor(e.color) })
                : say("You played {card}", "{name} played {card}", { card: markedCardName(e.card) });
        case "Drew":
            return e.count === 0 ? t("There are no cards left to draw")
                : e.count === 1 ? say("You drew a card", "{name} drew a card")
                    : say("You drew {n} cards", "{name} drew {n} cards", { n: e.count });
        case "Penalty":
            return e.count === 1 ? say("You must draw 1 card", "{name} must draw 1 card")
                : say("You must draw {n} cards", "{name} must draw {n} cards", { n: e.count });
        case "Skipped":
            return say("You miss your turn", "{name} misses a turn");
        case "Passed":
            return say("You kept the card", "{name} kept the card");
        case "CalledFinalCard":
            return say("You called Final Card!", "{name} called Final Card!");
        case "ClosedStar":
            return say("You closed the Star", "{name} closed the Star");
        case "Caught": {
            const values = { by: playerName(state, e.bySeat), name: playerName(state, e.seat), n: e.count };
            const one = e.count === 1;
            return view.isMe(e.seat) && view.mySeats.length === 1 ? t(one ? "{by} caught you without Final Card: you must draw 1 card" : "{by} caught you without Final Card: you must draw {n} cards", values)
                : view.isMe(e.bySeat) && view.mySeats.length === 1 ? t(one ? "You caught {name} without Final Card: {name} must draw 1 card" : "You caught {name} without Final Card: {name} must draw {n} cards", values)
                    : t(one ? "{by} caught {name} without Final Card: {name} must draw 1 card" : "{by} caught {name} without Final Card: {name} must draw {n} cards", values);
        }
        case "ChallengeWon":
            return e.count === 1 ? say("You challenged the Change Color +4 and were right: {by} draws 1 card",
                "{name} challenged the Change Color +4 and was right: {by} draws 1 card", { by: playerName(state, e.bySeat) })
                : say("You challenged the Change Color +4 and were right: {by} draws {n} cards",
                    "{name} challenged the Change Color +4 and was right: {by} draws {n} cards", { by: playerName(state, e.bySeat), n: e.count });
        case "ChallengeLost":
            return e.count === 1 ? say("You challenged the Change Color +4 and were wrong: you draw 1 card",
                "{name} challenged the Change Color +4 and was wrong: {name} draws 1 card")
                : say("You challenged the Change Color +4 and were wrong: you draw {n} cards",
                    "{name} challenged the Change Color +4 and was wrong: {name} draws {n} cards", { n: e.count });
        case "NewCards":
            return say("You played all your cards and got {n} new ones", "{name} played all their cards and got {n} new ones", { n: e.count });
        case "Finished":
            return game.end === "Pyramid" ? say("You finished in place {n}!", "{name} finished in place {n}!", { n: e.count }) : "";
        default:
            return "";
    }
}

const send = (method, ...args) => call(method, page.sessionId, ...args).catch(() => {});

// Whether a seat can draw now: its penalty cards at any time during a hand, otherwise on its turn before it has drawn
// (and not during a Star).
function canDraw(game, seat) {
    const player = playerOf(game, seat);
    return game.phase === "Playing" && (player.penaltyCards > 0
        || (game.turn === seat && !game.hasDrawn && !game.waitingForPenalty && !game.starColor));
}

// Beside the piles, the other players (not the user's own seats): each one's icon and name, 🛡 while protected and the
// cards they hold (their place once finished in a pyramid), the player to play outlined. Up to 5 go on the right; with
// more, they are split evenly between the right and the left.
const SIDE_PLAYERS = 5;
// Where a card flies to or from: the players' table, or on a TV, which has none, the players beside the piles.
const PLAYERS_LIST = tvDisplay ? "tv-players" : "final-card-players";
if (tvDisplay) setUpTvPillPanel($("tv-corner"), document.querySelector("#game-screen > .rp-top"));

function pileSides(game, state, view) {
    const items = game.players.filter((p) => !view.isMe(p.seat)).map((p) => {
        const item = el("li", null, seatLabel(state, p.seat, view));
        item.dir = "auto";
        item.classList.toggle("turn", game.phase === "Playing" && game.turn === p.seat);
        if (p.protected) item.append(el("span", null, "🛡"));
        item.append(el("strong", null, el("span", "final-card-side-mark", p.finished !== null ? "🏁 " : "🂠 "),
            String(p.finished ?? p.cardCount)));
        return item;
    });
    const right = items.length > SIDE_PLAYERS ? Math.ceil(items.length / 2) : items.length;
    const side = (className, list) => el("div", `final-card-side ${className}`, el("ol", null, ...list));
    return [side("left", items.slice(right)), side("right", items.slice(0, right))];
}

// The lists beside the piles take no room of their own, so the table keeps its size: when a name does not fit, every
// line shows only the icon; when the lines still do not fit, they are smaller; and on the narrowest screens, without the
// 🂠 before the number.
function fitPileSides() {
    const piles = $("final-card-piles");
    piles.classList.remove("icons-only", "compact", "tight");
    const lists = [...piles.querySelectorAll(".final-card-side ol")];
    const cut = (selector) => lists.some((list) => [...list.querySelectorAll(selector)]
        .some((element) => element.scrollWidth > element.clientWidth + 1));
    if (cut("li, .seat-label-name")) {
        piles.classList.add("icons-only");
    }
    if (cut("li") || lists.some((list) => list.scrollHeight > list.clientHeight + 1)) {
        piles.classList.add("compact");
    }
    if (cut("li")) {
        piles.classList.add("tight");
    }
}

new ResizeObserver(fitPileSides).observe($("final-card-piles"));

// The top of the table, for everyone, centered: the closed pile (face down, with its count; tap it to draw) and the open
// pile, with the other players beside them (see pileSides).
function renderPiles(game, state, view) {
    const pile = (face, label, title) => {
        const button = el("button", "final-card-pile", face, el("span", "final-card-pile-label", label));
        button.type = "button";
        button.title = title;
        button.setAttribute("aria-label", title);
        return button;
    };
    const drawer = view.mySeats.find((seat) => playerOf(game, seat) && canDraw(game, seat));
    const closed = pile(cardElement(), String(game.drawPile), t(game.drawPile === 1 ? "Draw pile: 1 card" : "Draw pile: {n} cards", { n: game.drawPile }));
    closed.disabled = drawer === undefined;
    closed.addEventListener("click", () => send("DrawCard", drawer));
    const top = finalCard(game.topCard, game.color);
    const open = pile(top, t("Open pile"), cardName(game.topCard));
    open.disabled = true;
    const from = played.at > -Infinity ? seatSpot(view, played.seat, "final-card-hands", PLAYERS_LIST) : null;
    const cards = el("div", "final-card-pile-cards", closed, open);
    if (tvDisplay) {
        $("tv-players").replaceChildren(...game.players.map((p) => tvPlayerPill(state, view, p.seat, {
            tags: p.protected ? [el("span", null, "🛡")] : [],
            cards: p.finished !== null ? `🏁 ${p.finished}` : cardCountText(p.cardCount),
            points: game.end === "Score" ? t("{n} points", { n: p.score }) : null,
            turn: game.phase === "Playing" && game.turn === p.seat,
        })));
        $("final-card-piles").replaceChildren(cards);
    } else {
        const [left, right] = pileSides(game, state, view);
        $("final-card-piles").replaceChildren(left, cards, right);
        fitPileSides();
    }
    const age = animationAge(played.at, 450);
    if (age !== null) flyFrom(top, from, age);
}

// What the last action did, for everyone, once (not when the page opens): a card played flies from its player to the
// open pile and a card drawn from the draw pile to its player, with the card's sound; a player calling Final Card on
// their last card gets the green banner of protection, and players caught without it the orange alarm one. A call that
// does neither is refused by the server, so it shows nothing.
let played = { seat: null, at: -Infinity };
let drawnBy = null;

function noticeEvents(game, state, view) {
    if (!view.changed("actions", [state.gameNumber, game.actions])) return;
    const play = game.events.find((e) => e.kind === "Played");
    const draw = game.events.find((e) => e.kind === "Drew" && e.count > 0);
    if (play) played = { seat: play.seat, at: performance.now() };
    drawnBy = draw ? draw.seat : null;
    if (play || draw) playGameSound("card");
    const called = game.events.find((e) => e.kind === "CalledFinalCard");
    const caught = game.events.filter((e) => e.kind === "Caught");
    if (called) {
        showBanner(`🛡 ${t("Final Card!")}`, about(state, view, called.seat, "You are protected", "{name} is protected"), "protect", "protect");
    }
    if (caught.length) {
        setTimeout(() => showBanner(`🚨 ${t("Caught!")}`, sentences(caught.map((e) => eventText(game, state, view, e))), "caught", "caught"),
            called ? 1800 : 0);
    }
}

// After the page is drawn: the card drawn flies from the draw pile to its player.
function showDraw(view) {
    if (drawnBy === null) return;
    flyCard(document.querySelector("#final-card-piles .final-card-pile"), seatSpot(view, drawnBy, "final-card-hands", PLAYERS_LIST));
    drawnBy = null;
}

// In the status bar, on the right: the color to play with its suit (any card after a Crown) and the direction of play.
function renderPlay(game) {
    const color = el("span", `final-card-color ${game.anyCard ? "any" : game.color.toLowerCase()}`, ...(game.anyCard ? [t("Any card")] : colorLabel(game.color)));
    color.title = t("Color to play");
    const direction = el("span", "final-card-direction", game.direction === 1 ? "↻" : "↺");
    direction.title = t(game.direction === 1 ? "Play goes in seat order" : "Play goes in reverse seat order");
    $("final-card-play").replaceChildren(color, direction);
}

// A player in the table: name, 🛡 while protected (called Final Card on their final card), their place in a pyramid (or
// the cards they were last dealt), the cards they hold, and their points in a game to a score target.
function playerItem(game, state, view, player) {
    const start = el("span", "rp-start", seatLabel(state, player.seat, view));
    const end = el("span", "rp-end");
    const item = el("li", null, start, end);
    item.dataset.seat = String(player.seat);
    item.classList.toggle("turn", game.phase === "Playing" && game.turn === player.seat);
    item.classList.toggle("left", player.finished !== null);
    if (player.protected) {
        const shield = el("span", "rp-tag protected", "🛡");
        shield.title = t("Protected: called Final Card");
        start.append(shield);
    }
    if (player.finished !== null) {
        start.append(el("span", "rp-tag finished", `🏁 ${player.finished}`));
    } else if (game.end === "Pyramid") {
        const level = el("span", "rp-tag", `▲ ${player.handSize}`);
        level.title = t("Cards last dealt: {n}", { n: player.handSize });
        start.append(level);
    }
    end.append(el("span", "rp-count", `🂠 ${player.cardCount}`));
    if (game.end === "Score") {
        end.append(el("strong", "final-card-score", t("{n} points", { n: player.score })));
    }
    return item;
}

// The card waiting for its color to be chosen: the seat and the card.
let picking = null;
let currentGame = null;

// One of the user's hands, in a box that glows on its turn, with penalty cards to draw, or with a +3 Breaker to answer a
// +3 out of turn: its cards (those that can be played are buttons), the colors to choose for a Change Color, and under
// them Draw (always shown, enabled when it can draw, with the number of cards to draw), Keep the card and Close Star on
// the left, and Final Card! on the right (always shown during a hand).
function handPanel(game, state, view, hand) {
    const me = playerOf(game, hand.seat);
    const myTurn = game.phase === "Playing" && game.turn === hand.seat && !game.waitingForPenalty;
    const breaking = !myTurn && hand.playable.length > 0;
    const glows = myTurn || breaking || (game.phase === "Playing" && me.penaltyCards > 0);
    const choosing = picking?.seat === hand.seat && hand.playable.includes(picking.card) ? picking.card : null;
    const drawn = myTurn && game.hasDrawn ? hand.playable[0] : null;

    const isDrawn = drawnMarker(hand.drawn);
    const slots = hand.cards.map((card) => {
        const face = finalCard(card);
        face.classList.toggle("just-drawn", isDrawn(card));
        if (!myTurn && !breaking) {
            return el("span", "rp-slot", face);
        }
        if (!hand.playable.includes(card)) {
            face.classList.add("unplayable");
            return el("span", "rp-slot", face);
        }
        face.classList.toggle("drawn", card === drawn);
        face.classList.toggle("chosen", card === choosing);
        const button = el("button", "rp-card", face);
        button.type = "button";
        button.setAttribute("aria-label", t("Play {card}", { card: cardName(card) }));
        button.addEventListener("click", () => {
            if (choosesColor(game, card)) {
                picking = { seat: hand.seat, card };
                page.refresh();
                return;
            }
            picking = null;
            send("PlayCard", hand.seat, card, null);
        });
        return el("span", "rp-slot", button);
    });

    const panel = el("div", `my-hand rp-hand final-card-hand${glows ? " my-turn" : ""}`, el("div", "card-row rp-cards", ...slots));
    const buttons = el("div", "actions final-card-actions");
    const button = (text, onClick, className = "") => {
        const b = el("button", className, text);
        b.type = "button";
        b.addEventListener("click", onClick);
        buttons.append(b);
        return b;
    };

    if (choosing) {
        panel.append(el("p", "hint", t("Choose the color to play:")));
        const colors = el("div", "actions final-card-colors", ...COLORS.map((color) => {
            const b = el("button", `final-card-color-choice ${color.toLowerCase()}`, ...colorLabel(color));
            b.type = "button";
            b.addEventListener("click", () => {
                picking = null;
                send("PlayCard", hand.seat, choosing, color);
            });
            return b;
        }));
        const cancel = el("button", "secondary", t("Cancel"));
        cancel.type = "button";
        cancel.addEventListener("click", () => {
            picking = null;
            page.refresh();
        });
        colors.append(cancel);
        panel.append(colors);
    }

    if (drawn) {
        const hint = el("p", "hint");
        showRichText(hint, t("You drew {card}. Play it, or keep it", { card: markedCardName(drawn) }));
        panel.append(hint);
    }
    if (breaking) {
        panel.append(el("p", "hint", t("You can answer the +3 with your +3 Breaker")));
    }
    if (me.finished !== null) {
        panel.append(el("p", "hint", t("You finished in place {n}!", { n: me.finished })));
    }
    const toDraw = me.penaltyCards > 0 ? me.penaltyCards : !myTurn ? 1 : game.threeBy !== null ? 3 : game.pendingDraw;
    const drawable = canDraw(game, hand.seat);
    const draw = button(drawText(toDraw), () => send("DrawCard", hand.seat), drawable ? "" : "secondary");
    draw.disabled = !drawable;
    if (drawn) {
        button(t("Keep the card"), () => send("PassAfterDraw", hand.seat), "secondary");
    }
    if (myTurn && game.starColor) {
        button(t("Close Star"), () => send("CloseStar", hand.seat), "final-card-close-star");
    }
    if (myTurn && game.canChallenge) {
        const challenge = button(t("Challenge!"), () => send("Challenge", hand.seat), "final-card-challenge");
        challenge.title = t("Did they have a card of the color? If so, they draw the cards; if not, you draw 2 more");
    }
    const call = button(t("Final Card!"), () => send("CallFinalCard", hand.seat), "final-card-call");
    call.disabled = game.phase !== "Playing";
    panel.append(buttons);
    return panel;
}

// Confetti for the user's success: winning a hand or the game, or emptying their hand in a pyramid.
function noticeSuccess(game, state, view) {
    const winner = game.phase === "GameOver" ? game.winner : game.phase === "HandOver" ? game.lastResult?.seat : null;
    if (winner != null && view.isMe(winner)) {
        celebrate(state, `${game.phase}-${game.handNumber}`);
    }
    game.players.filter((p) => p.finished !== null && view.isMe(p.seat))
        .forEach((p) => celebrate(state, `finished-${game.handNumber}-${p.seat}`));
}

const page = startSessionPage("FinalCard", (game, state, view) => {
    currentGame = game;
    if (game.phase !== "Playing") {
        picking = null;
    }
    showRichText($("status"), statusText(game, state, view));
    renderPlay(game);
    noticeSuccess(game, state, view);
    noticeShuffles(view, state, game.shuffles);
    noticeEvents(game, state, view);
    const message = sentences(game.events.map((e) => eventText(game, state, view, e)));
    showRichText($("final-card-message"), message);
    $("final-card-message").hidden = !message;
    renderPiles(game, state, view);
    $("final-card-hands").replaceChildren(...(view.private?.hands ?? []).filter((h) => playerOf(game, h.seat))
        .map((hand) => handPanel(game, state, view, hand)));
    const shown = !view.isPlayer || tableShown();
    $("final-card-hand-number").textContent = t("Hand {n}", { n: game.handNumber });
    $("tv-corner").textContent = t("Hand {n}", { n: game.handNumber });
    $("final-card-toggle-table").hidden = !view.isPlayer;
    $("final-card-toggle-table").textContent = t(shown ? "Hide table" : "Show table");
    $("final-card-table-body").hidden = !shown;
    $("final-card-players").replaceChildren(...game.players.map((p) => playerItem(game, state, view, p)));
    $("next-round").hidden = !(view.isPlayer && game.phase === "HandOver");
    showDraw(view);
});

$("next-round").addEventListener("click", () => send("NextRound", currentGame?.handNumber ?? 0));
$("final-card-toggle-table").addEventListener("click", () => {
    localStorage.setItem(TABLE_SHOWN_KEY, tableShown() ? "0" : "1");
    page.refresh();
});
narrowScreen.addEventListener("change", () => page.refresh());
