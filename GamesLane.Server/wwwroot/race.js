"use strict";

// What Spit and Speed share: two players play at once, without turns, a card one rank above or below the top card of
// either centre pile (the ace on the king or the two). When neither can play, both tap the call button (Spit! or Flip!),
// and after a big countdown of 3 seconds, cards turn up on the centre piles. Loaded after common.js.

const RANKS = { A: 14, J: 11, Q: 12, K: 13 };
const rankOf = (card) => RANKS[card.slice(0, -1)] ?? Number(card.slice(0, -1));
// Whether `card` can go on `top` (short texts such as "10♥").
const fits = (card, top) => Boolean(top) && [1, 12].includes(Math.abs(rankOf(card) - rankOf(top)));

// A short note over a place for a moment (it does not block anything).
function quickNote(text, rect) {
    const note = el("div", "spit-too-slow", text);
    note.setAttribute("role", "status");
    note.style.left = `${rect.left + rect.width / 2}px`;
    note.style.top = `${rect.top + rect.height / 2}px`;
    document.body.append(note);
    setTimeout(() => note.remove(), 1200);
}

// "Too slow!" over a centre pile for a moment: the other player's card got there first.
const tooSlow = (rect) => quickNote(t("Too slow!"), rect);

// The countdown, once both players have called: a big 3, 2, 1 in the middle of the screen, a rising beep each
// second, then the call (Spit! or Flip!) with a burst as the cards turn up. It ends early if the cards turn up first.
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

// Starts, ends or stops the countdown for the game's state; `word` is the call shown as the cards turn up.
function noticeCountdown(game, state, word) {
    const key = `${state.gameNumber}:${game.countdowns}`;
    if (game.phase === "Countdown") {
        startCountdown(key, word);
    } else if (countdown?.key === key) {
        finishCountdown();
    } else if (countdown && !countdown.done) {
        stopCountdown();
    }
}
