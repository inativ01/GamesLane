"use strict";

// The matching behind the search of the list of games (see home.js). A game is found when every word typed begins one
// of its words, whatever the case, accents, hyphens and apostrophes. A Chinese word is found anywhere in a word, since
// Chinese is written without spaces, and a Hebrew one also after the "and" and "the" joined to a word.

const HEBREW_FINALS = { ך: "כ", ם: "מ", ן: "נ", ף: "פ", ץ: "צ" };
const HAN = /\p{Script=Han}/u;
const NUMBER = /^\p{N}+$/u;

const normalizeSearch = (text) => text.normalize("NFD").replace(/\p{M}/gu, "").toLowerCase()
    .replace(/['’׳`"״]/g, "").replace(/[ךםןףץ]/g, (letter) => HEBREW_FINALS[letter]);

// The words of a text, without the Chinese for "game", and with a number apart from the Chinese after it.
const searchWords = (text) => normalizeSearch(text).replace(/游戏|遊戲/g, " ").replace(/(\p{N})(?=\p{Script=Han})/gu, "$1 ")
    .split(/[^\p{L}\p{N}]+/u).filter(Boolean);

// Words that say nothing about which game is meant, as in "card games" or "juegos de cartas".
const FILLER_WORDS = searchWords("game games for juego juegos de para jeu jeux pour jogo jogos משחק משחקי משחקים");

// An English text with its translation in each language the page has.
const inEveryLanguage = (text) => [text, ...Object.values(TRANSLATIONS).map((table) => table[text]).filter(Boolean)];

// The words that make the number before them a number of players, in every language. Chinese has other usual ways to
// say it than the translations', e.g. "2人" and "2个玩家".
const PLAYERS_WORDS = [...inEveryLanguage("2 players"), "人", "个人", "個人", "个玩家", "個玩家"].flatMap(searchWords)
    .filter((word) => !NUMBER.test(word));

function matchesWord(word, typed) {
    if (NUMBER.test(typed)) return word === typed;
    if (HAN.test(typed)) return word.includes(typed);
    return [word, word.replace(/^ו/, ""), word.replace(/^ו?ה/, "")].some((form) => form.startsWith(typed));
}

// The numbers of players in a game's English text, e.g. "2–5 players" or "2 or 4 players".
function playerCounts(text) {
    const numbers = (text.match(/\d+/g) ?? []).map(Number);
    if (numbers.length !== 2 || / or /.test(text)) return new Set(numbers);
    return new Set(Array.from({ length: numbers[1] - numbers[0] + 1 }, (_, i) => numbers[0] + i));
}

// What a game is found by: the words of its names and keywords, each name and keyword also as one word ("tictactoe"),
// and its numbers of players.
function searchEntry(gameType, names, keywords, players) {
    const words = [...names, ...keywords].map(searchWords);
    return { gameType, words: [...new Set([...words.flat(), ...words.map((parts) => parts.join(""))])], players: playerCounts(players) };
}

// The types of the games that match every word of the text. A number followed by "players" (one of PLAYERS_WORDS, or its
// beginning) is a number of players, and so is a number alone that is not in any game's words. The beginning of a filler
// word ("card gam") counts only when it finds a game with the other words.
function findGames(entries, text) {
    const typed = searchWords(text).filter((word) => !FILLER_WORDS.includes(word));
    const hasWord = (word) => (entry) => entry.words.some((own) => matchesWord(own, word));
    const conditions = [];
    const unfinished = [];
    for (let i = 0; i < typed.length; i++) {
        const word = typed[i];
        const beforePlayers = NUMBER.test(word) && i + 1 < typed.length && PLAYERS_WORDS.some((own) => matchesWord(own, typed[i + 1]));
        if (beforePlayers || (NUMBER.test(word) && !entries.some(hasWord(word)))) {
            conditions.push((entry) => entry.players.has(Number(word)));
            if (beforePlayers) i++;
        } else {
            (FILLER_WORDS.some((filler) => filler.startsWith(word)) ? unfinished : conditions).push(hasWord(word));
        }
    }
    const matching = (all) => entries.filter((entry) => all.every((matches) => matches(entry)));
    const found = matching([...conditions, ...unfinished]);
    return (found.length > 0 ? found : matching(conditions)).map((entry) => entry.gameType);
}

const splitText = (text) => text.split(/\s+/).filter(Boolean);

// Where a phrase (a suggested keyword) starts among the words of the text, or -1.
function phraseIndex(text, phrase) {
    const words = splitText(text).map(normalizeSearch);
    const parts = splitText(phrase).map(normalizeSearch);
    return words.findIndex((_, i) => parts.every((part, j) => words[i + j] === part));
}

const hasPhrase = (text, phrase) => phraseIndex(text, phrase) >= 0;

// The text without the phrase if it has it, otherwise with it at the end, in place of an unfinished word that begins it.
function togglePhrase(text, phrase) {
    const words = splitText(text);
    const index = phraseIndex(text, phrase);
    if (index >= 0) {
        words.splice(index, splitText(phrase).length);
    } else {
        if (words.length > 0 && !/\s$/.test(text) && normalizeSearch(phrase).startsWith(normalizeSearch(words.at(-1)))) words.pop();
        words.push(phrase);
    }
    return words.length > 0 ? `${words.join(" ")} ` : "";
}
