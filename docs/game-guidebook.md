# GamesLane game guidebook

The rules every GamesLane game follows: how it behaves and how it looks, on the website, in the apps and on TVs. Read it in full before adding a game, and check a change to a game against it. For how the code works, see the [developer guide](developer-guide.md) (its [Adding a game](developer-guide.md#adding-a-game) lists the files to add); for what users see, see the [user manual](user-manual.md).

- [Using this guide](#using-this-guide)
- [Kinds of games](#kinds-of-games)
- [The list of games](#the-list-of-games)
- [Creating, joining and the lobby](#creating-joining-and-the-lobby)
- [Game options](#game-options)
- [The game page](#the-game-page)
- [Cards, tiles and fitting](#cards-tiles-and-fitting)
- [Texts and languages](#texts-and-languages)
- [Turns, waiting and absent players](#turns-waiting-and-absent-players)
- [Animations and sounds](#animations-and-sounds)
- [Rounds, matches and results](#rounds-matches-and-results)
- [TVs](#tvs)
- [Help and documents](#help-and-documents)
- [Checklist for a new game](#checklist-for-a-new-game)
- [Appendix: where the games differ](#appendix-where-the-games-differ)

## Using this guide

- **Each rule** has an ID (such as `PAGE-3`), a scope in brackets (which [kinds of games](#kinds-of-games) it applies to), the rule, and what builds it (the shared function, style or class to use). A rule with known exceptions links to them in the [appendix](#appendix-where-the-games-differ).
- **A new game** follows every rule in its scope, using the shared parts named, not copies of them. Where a rule cannot fit the game, agree an exception with the owner first and add it to the appendix.
- **Keeping it current:** when a new shared behavior is agreed, add its rule here in the same change. When a difference in the appendix is fixed, remove it; when one is accepted, mark it as an exception and keep the reason. Give new rules the next free number in their chapter and never reuse a number.
- [AGENTS.md](../AGENTS.md) points here and holds only the rules for the whole project, such as its texts and languages and what "TV" means; this guide builds on them without repeating them.

## Kinds of games

| Kind | Games |
| --- | --- |
| **Card games** (playing cards) | Poker Heist, Rich Man, Poor Man, Final Card, Yaniv, Hearts, Spades, Tile Rummy, Classic Rummy, Canasta, Spit, Speed |
| **Tile games** | Dominoes |
| **Turn-based card and tile games** | every card or tile game but Spit and Speed |
| **Trick-taking games** | Hearts, Spades (`TrickTakingGame`, `TrickTakingSession`, `tricks.js`) |
| **Real-time games** (no turns) | Spit, Speed (`race.js`) |
| **Board games** | Tic-tac-toe, Wolf and Sheep, Mancala, Nine Men's Morris, Backgammon |
| **Dice games** | Backgammon, 5 Dice |
| **Two-player games** | Tic-tac-toe, Wolf and Sheep, Mancala, Nine Men's Morris, Backgammon, Spit, Speed (and Canasta with 2 players) |
| **Team games** | Spades, Canasta with 4 players, Dominoes with teams; Poker Heist is cooperative (the crew wins or loses together) |
| **Round-based games** (several hands or rounds to a game) | Rich Man, Poor Man, Final Card, Yaniv, Hearts, Spades, Dominoes, Tile Rummy, Classic Rummy, Canasta, Spit, 5 Dice, Poker Heist |
| **Match games** (game after game, `Match`) | Tic-tac-toe, Wolf and Sheep, Nine Men's Morris, Speed; Backgammon has its own match to points |

## The list of games

- **LIST-1** [All] Every game has a tile on the main screen (`index.html`, `data-create="<GameType>"`): its picture (`images/games/<page>.svg`), its name, a one-line description without a full stop, and its number of players (`2 players`, `2–5 players`, with an en dash). The tile's player count matches the session's `MinSeats` and `MaxSeats`.
- **LIST-2** [All] The game's name is the same everywhere: the tile, `GAME_TITLES` (`common.js`), `NotificationTexts.GameNames`, the Apple TV app's game names (`Models.swift`), the help section's title and the user manual. It is translated in every file in `wwwroot/lang/`.
- **LIST-3** [All] The list's order is the user's: liked games first, then by how often and how recently they played them, then by `SortPriority` (see the developer guide's architecture). A new game gets a `Games` row and a place in `GamePlayStats.UsualOrder` matching its tile's place. See [D-17](#d-17).
- **LIST-4** [All] A game can be made premium in the database (`Games.IsPremium`) without code changes; nothing in the game assumes it is or is not premium.
- **LIST-5** [All] The game page's session bar shows the same picture and name as the tile (`session-art`, `session-name`).
- **LIST-6** [All] Every game is found by the search of the list of games. Its name and number of players are found without further work; its migration adds its other keywords to `GameKeywords`: each of its kinds (`cards`, `tiles`, `boards`, `dice`; a card game that can be shown with tiles has both `cards` and `tiles`), and other names it is known by, but no trademarks.

## Creating, joining and the lobby

All of this is in the shared framework (`GameSession`, `startSessionPage` in `common.js`); a game page does not build any of it.

- **LOBBY-1** [All] Every game can be created as private or public from the main screen's two tabs, and private games can be joined by code or invite link.
- **LOBBY-2** [All] Public games never show their code or invite QR code (the session bar's code, the lobby's invitation and the TV's invite are hidden), cannot be saved, have no chat, and cannot be watched except by a TV linked to one of their players.
- **LOBBY-3** [All] The lobby is the shared one (`#session-lobby`): the invitation of a private game first (QR code, code, and **Share…** or **Copy link**), or beside the players on a wide screen; then the count of seats taken, the lobby status, the seats as small tiles, two across, **Start** (**New game** after a game), and the **Game options:** button on one line. Everything should show without scrolling, and Start always does. **Share…** is the primary button until the game can start, then **Start** is; once all the seats are taken, the invitation is one line without the QR code. A public game shows no empty seats and starts by itself once its last seat is taken.
- **LOBBY-4** [All] A user may take several seats, to play for several players on one device. Every status text and hand panel must then say which seat it is about (see [TEXT-5](#texts-and-languages)).
- **LOBBY-5** [Games whose seats have roles] Seats with a role have names (`SeatNamesFor`): X and O, White and Black, Wolf and Sheep, South and North, and the compass points for four players in partnerships (North and South against East and West). With named seats, users choose their seat in the lobby and can move to another. See [D-19](#d-19).
- **LOBBY-6** [All] A game whose number of players depends on its options overrides `SeatLimitFor` (and `MinSeatsFor` if needed), so the lobby, public games and the options dialog all respect it.
- **LOBBY-7** [All] Private game information (hands) is never sent in the lobby.
- **LOBBY-8** [All] Users who blocked one another are not seated together in public games.

## Game options

- **OPT-1** [All games with options] Options are declared once, in the game's rules (`GameOption` in `Games/GameOptions.cs` and the game's `…Options`), and listed in `GameOptions.For`. Pages never hard-code a game's options: the options dialog, the lobby button and the in-game list are built from `state.optionList`.
- **OPT-2** [All] An option is a question (its label, such as "Game end") with choices; each choice has a label and, wherever it helps, a short hint shown under the chosen answer. A choice of cards may show the card's picture. See [D-18](#d-18).
- **OPT-3** [All] The default is the most common way to play (for card games, the most widely played rules), and each choice's label says what it does, not a variant's name alone.
- **OPT-4** [All] An option that only matters for some answers of an earlier option says so (`ShownWhen`), and is then hidden in the dialog and in the lists. An option's default can depend on an earlier option (`DefaultBy`, e.g. Dominoes' spinner, by style). Variants different enough to need their own defaults and options are separate games sharing their code, as Tile Rummy and Classic Rummy.
- **OPT-5** [All] A **set** option (several choices on at once, such as Poker Heist's cards) stores the choices turned off, so choices added later are on by default.
- **OPT-6** [All] During a game, the chosen options are listed as "Game options:" with one line per option (`optionsList`, filled into `#game-options` by `startSessionPage`). The element is at the bottom of the players' table players can hide (`…-table-body`), or, in a game without that table, at the bottom of `#game-screen`.
- **OPT-7** [Match games] The end of a two-player game played game after game is the shared `gameEnd` option (`MatchOptions.All`: one game, the first to 3, 5 or 10 wins, and where it fits, points or Endless), counted by `Match`. See [D-11](#d-11).
- **OPT-8** [Round-based games] When a game can end after one round or at a score, the options are "Game end" (One round, Score target) and "Score target" (shown only for a score target), as in Final Card and Yaniv. A game with a fixed target uses "Score target" alone. See [D-20](#d-20).
- **OPT-9** [All] The options a saved user changes in a game they created are saved when applied, and games they create start with them; options applied in someone else's game, or without a change, are saved only if the user agrees. This comes with the dialog: nothing to add.

## The game page

The page's structure, from the top. Rummy (`rummy.html`) is the reference for a card or tile game; Tic-tac-toe or Wolf and Sheep for a board game. Copy its structure and class names rather than designing new ones.

- **PAGE-1** [All] The top is shared: the top bar ([PAGE-13](#the-game-page)), the session bar (picture, name, Watching for a user without a seat, the code, 💬 and ☰; in the lobby, the GamesLane name takes the code's place, centered between the game's name and 💬, when there is room, as the code is in the invitation) and the status bar (`#status`). On a phone held sideways, the bars hide behind the ▾ tab.
- **PAGE-2** [Card and tile games] **On top, the felt** (`section.rp-top`, the green felt `radial-gradient(circle at 50% 30%, #2f6b45, #173f27)`): everything every player needs, such as the piles, the trick, the sets or melds on the table, the last move's message (`.trick-message`) and, between rounds, the round's result (`.trick-result`). See [D-1](#d-1) and [D-2](#d-2).
- **PAGE-3** [Card and tile games] **Piles** are buttons showing a card (face down for a closed pile), with their count under them, and a `title` and `aria-label` that say what tapping them does. An empty pile shows an empty card place. See [D-7](#d-7).
- **PAGE-4** [All] **Under the felt, the buttons between rounds** in `.game-actions`: `#next-round` and the game's own turn buttons. Play again and Back to the lobby are never on the game screen: they are only in the results screen and the results bar ([END-2](#rounds-matches-and-results)). A primary button shown in `.game-actions` turns the status bar gold ([TURN-1](#turns-waiting-and-absent-players)), so buttons that are only offers are `secondary`.
- **PAGE-5** [Card and tile games] **Then the user's own hand**, one panel per seat they hold (`.my-hand.rp-hand`, built with `trickHand` in `tricks.js`): the cards in a row, overlapping, low to high from left to right in every language; the turn's buttons under them (`.trick-hand-foot`, built with `trickButton`). On the user's turn the panel's background turns light gold and its border glows and pulses (`.my-turn`). See [D-6](#d-6).
- **PAGE-6** [Card and tile games] **At the bottom, the players' table** on the same felt (`section.rp-table`): a head (`.rp-table-head`) with the round or hand and the **Hide table** / **Show table** button, then the body (`#<game>-table-body`) with one line per player (`ol.rp-players`, `.rp-start` and `.rp-end`, the player to play outlined with `li.turn`, a player out faded with `li.left`, tags as `.rp-tag`) and the game options. Built with `renderTrickTable` and `wireTrickTable`. See [D-4](#d-4) and [D-5](#d-5).
- **PAGE-7** [Card and tile games] The players' table is hidden on phones (up to 600 pixels wide) and shown on larger screens until the player hides or shows it; the choice is remembered on the device, per game. Observers always see it, with no button.
- **PAGE-8** [Board games] Instead of a players' table, the players are score chips (`showScores`, `#scores`): in the status bar, or on a landscape screen beside the board (`placeScores`). The match facts (`matchFacts`, e.g. "Game 3 · First to 5 wins") go in `#score-facts` at the bottom of the game screen, above the game options.
- **PAGE-9** [All] Errors show in the shared floating message (`<p id="error" class="error" role="alert">` as the last child of `main`, set by `showError` and by `call`): red, at the bottom of the screen, wherever the page is scrolled. Game pages do not add their own error elements. The chat shows its own errors above its message box, which the floating message would cover.
- **PAGE-10** [All] Buttons use the shared kinds: primary (the default), `secondary`, `danger`, `small` and `big`. One primary action at a time where possible.
- **PAGE-11** [All] Dark mode follows the device. Game pieces, boards, scorecards and the white player lines on the felt keep their light colors: their classes are listed with `:root` in the palette rule of `styles.css` (`TranslationsTests` checks they exist).
- **PAGE-12** [All] Watchers see the same page without the controls: no hand, no buttons, the players' table always shown.
- **PAGE-13** [All] On a game page, the top bar starts with 🏠 **Main Lobby** (`a.home-link` with `data-leave`), which leaves the game for the main screen (players see it called the main lobby). The GamesLane name is not in the top bar there, but in the lobby's session bar, as a picture only. When space is short, the link shows only the house (`fitHomeLink`). TVs have neither.
- **PAGE-14** [All] Wherever the players are listed, the user's own name is in bold and the others' are not, instead of a "(you)" after it, which only screen readers get (`seatLabel` does both). In the lobby, where every name is bold, the user's seat has its own background and outline instead. The TVs, which have no user of their own, mark nobody.
- **PAGE-15** [All] A personal way of playing, such as Backgammon's **Fast play**, is each user's own setting, never a game option: it is off by default, changes nothing for the other players, and is a switch in the ☰ menu during the game, for players only (`saveSettings`). [CARD-8](#cards-tiles-and-fitting) is the same rule for cards.
- **PAGE-16** [All] In every game, a user can report or block another player, from ⋯ on a chat message and from the ☰ menu. A blocked player shows as "Blocked player" with 🚫 for that user only, wherever the state lists players (`seats` and `joinRequests`). It is all in the shared framework, so a game page takes names and icons only from there. The TVs do not hide blocked players ([TV-1](#tvs)).

## Cards, tiles and fitting

- **CARD-1** [Card games] Cards are drawn by `cardElement`, in the user's cards (GamesLane, Classic or tiles) and card colors (four colors or black and red, on tiles too), and redrawn when they change them (`SETTINGS_EVENT`). Exceptions by design: Final Card always uses the four-color GamesLane cards (its colors are part of the game), and Canasta uses the user's style in black and red.
- **CARD-8** [Card games] Which cards each user sees is their own choice, never a game option: the cards they chose in that game (**Your cards**, at the bottom of the options dialog in the lobby, apart from the game's options, and in the ☰ menu during the game, with "Use my profile preference" first), otherwise their profile's **Preferred cards**, otherwise the game's default. The lobby's options list them last, with "(profile preference)" or "(game default)" when they were not chosen in that game. A new game gets a row in `GAME_CARDS` (`common.js`) and `CardPreferences` (server) with its styles and default; with more than one style, the choice comes with the shared page. The choice in the game and the one in the profile look like a game option (OPT-2): a list showing only the chosen answer, with a few cards in that style under it. A game leaves tiles out when its layout needs overlapping: Poker Heist (the cards that replace a joker on the table), Canasta (large hands and melds) and Spit (stock piles).
- **CARD-2** [Card games] Every size is in `em`, so a card scales with its font size (2.6 × 3.9 em). A page sizes cards by setting a font size, never a width and height.
- **CARD-3** [Card and tile games] A card in the hand that cannot be played now looks greyed and darker but stays solid (`.card.unplayable`), and is not a button. A chosen card is raised with a gold outline (`.card.chosen`). A card just drawn, taken or given is starred (`.just-drawn`, from the hand's `drawn` with `drawnMarker`). See [D-10](#d-10).
- **CARD-4** [Card and tile games] The hand's cards overlap, each showing its top-left corner, and the slots narrow further when the hand is wider than its panel; the last card keeps its full width (`.rp-cards`, `.rp-slot`). Tiles never overlap, in a hand or on the table: they lie side by side, in as many lines as they need. A card is never cut off or hidden.
- **CARD-5** [All] Everything fits the screen without sideways scrolling. A page registers what it sizes with `addFitter`; fitters run after every update and on resize, then `fitHandPanel`. On a short landscape screen (a phone held sideways), the cards on the table and in the hand shrink together (`--card-fit`, down to half) until the first hand panel fits, buttons included. Any card size in `styles.css` is multiplied by `var(--card-fit, 1)`.
- **CARD-6** [All] When text does not fit, the less important part goes first, never the whole line: the session bar drops the user's role, then the code's key (`fitSessionInfo`); score chips drop the names and keep icons and scores (`fitScores`); the trick table drops the names and keeps the icons (`fitTrickTable`). Names are cut short with an ellipsis only as a last step.
- **CARD-7** [Tile games] Dominoes are laid out by the shared `dominoes-layout.js`, which the Apple TV app runs too, so both draw the same board.

## Texts and languages

- **TEXT-1** [All] The project's [texts and languages](../AGENTS.md#texts-and-languages) rules apply to every game: translations, no full stops, Hebrew right to left. A game's server messages are English keys translated with `translateServerText`, on the pages and the Apple TV alike.
- **TEXT-2** [All] Several messages in a row are joined with `sentences()`.
- **TEXT-3** [Card and tile games] In Hebrew, the hand, the calls and the scores stay left to right (`direction: ltr` on `.rp-cards`, `.rp-tag.call` and similar).
- **TEXT-4** [All] A text about a player says "You" to the user holding that seat alone, and the player's name otherwise (`aboutSeat` in `tricks.js`, a moment's `youText`).
- **TEXT-5** [All] When the user holds several seats, a status or hand that is about one of them starts with that seat's name ("Ada: Play a card").
- **TEXT-6** [All] A count is written with its noun and the right form for one ("1 card", "{n} cards"; `cardCountText`).
- **TEXT-7** [All] Hebrew speaks to the user in the plural, which is gender-neutral: instructions (בחרו, הקישו), what they did (שלפתם, ניצחתם) and what is theirs (שלכם, לכם, אצלכם). Never the singular (בחר, שלפת, שלך), in the texts, the help and the apps alike.

## Turns, waiting and absent players

- **TURN-1** [All] The status says what is happening, marked 👉 when the user must act and ⏳ while waiting for others (the marks are removed before showing and only choose the bar's color). The bar turns gold for 👉 or a primary button in `.game-actions`, with the turn chime and a vibration where the device can. The game-over status starts with 🏆 (a winner), 🤝 (a draw) or 🏁 (a round's end).
- **TURN-2** [All] The waiting status names who the game waits for ("Waiting for {name}").
- **TURN-3** [All] The session says whose action it needs now (`AwaitedSeats`). That drives the turn notifications in the apps and the "Waiting for …" pop-up once all of them are disconnected, with **Skip player** where the game can skip them (`CanSkipAwaited`, `TrySkipAwaited`), otherwise **End game**. See [D-12](#d-12).
- **TURN-4** [All] The game is never paused for a disconnected player, except Rummy's turn timer.
- **TURN-5** [All] In a private game, a watcher is offered the seats of disconnected players (`SeatingDuringGameError` refuses seats a newcomer cannot take, e.g. in Rich Man, Poor Man).
- **TURN-6** [All] A public game ends into the lobby when a player gives up their seat, unless the game goes on without them (`ContinuesWithAbsentPlayers`: Rich Man, Poor Man and Yaniv).
- **TURN-7** [All] Sessions are saved after every change and come back after a restart; a game's fields are saved automatically (see the developer guide's "Saved sessions"). Changing them ends the saved games of that type.
- **TURN-8** [All] A button that gives up the chance to play (drawing instead, passing, ending the turn without a play) never stands out while the user can still play, or when the game cannot tell: it is `secondary`, and stands out only when nothing else can be done. When it always ends the turn, its name says so ("End turn & draw"). See [D-21](#d-21).

## Animations and sounds

- **FX-1** [All] Sounds are the shared ones (`GAME_SOUNDS`, `SOUND_FILES`, played with `playGameSound`, `TranslationsTests` checks the names), follow the profile's Sound switch, and never stop other audio. A game's own sound, such as Hearts' breaking glass, is built with `tone()` and `noise()` and played with `playSound`.
- **FX-2** [All] Every button taps softly (`click`); a card in the hand has its own `select`. A board's squares and points are silent (`data-no-tap`): the move's own sound is heard instead.
- **FX-3** [All] The turn chime is the standard one; the board games whose every move has a sound use the soft one (`view.turnSound = "soft"`), and games that play their own turn sound turn it off (`false`: Rich Man, Poor Man, Spit, Speed). See [D-15](#d-15).
- **FX-4** [Card games] Each deal, and each new pile made of the discards, shows the shuffle (`showShuffle`, through `noticeShuffles` with the game's `shuffles` count). See [D-9](#d-9).
- **FX-5** [All] Each card played or drawn, piece moved or die rolled has its sound: `card`, `checker` (also tiles), `seed`, `dice` or `die`, `chip`. Cards move with `flyFrom`, `flyCard` and `animateSince`, so an animation survives the page's redraw.
- **FX-6** [All] Sounds and animations play only for real changes: use `view.changed(name, value)`, which never fires when a page opens on a game under way.
- **FX-7** [All] Big moments for everyone at the table use `showBanner` (e.g. "Yaniv!", Final Card's protection). Round moments come from the server ([END-1](#rounds-matches-and-results)); a page does not make its own round banners.
- **FX-8** [All] Animations and confetti respect the reduced-motion setting (the shared helpers already do; a game's own CSS animations stop under `prefers-reduced-motion`).

## Rounds, matches and results

- **END-1** [All] Every round won or highlight is a moment from the server (`GetMoments`, with the helpers `Won`, `WonBy`, `Cheer`, `Setback`, `Quiet` and `Shared` in `Celebrations.cs`), shown by every page and both TVs as a small banner, with the fanfare for the cheered players and the oh-oh for the disappointed ones. The round that ends the game gives no moment.
- **END-2** [All] Every game ends with the shared results screen (`GetResult`, built with `Ranked`, `WinnerFirst`, `Decided` or `InOrder`; Poker Heist's `crewWon`): places with medals and scores, then **Play again** and **Back to the lobby** (players only) and **See the board**, which collapses it into the results bar along the bottom of the screen: the result, the same buttons, and **Results** to open it again. The buttons are on the screen once, in whichever is shown. A TV shows the results screen alone, without buttons. It celebrates once: confetti and the victory tune for the winner, a medal and the fanfare for second and third with three sides or more, the defeat tune for the loser of two sides.
- **END-3** [Round-based games] Between rounds, the felt shows the round's result, a line per player or team (`trickResult` in `.trick-result`), and players see **Next round**. See [D-8](#d-8).
- **END-4** [Match games] A match counts wins with `Match`, starts the next game with **Next round** (`IRoundBasedSession`), and shows the score in the chips and the match facts.
- **END-5** [All] The shared results screen of a game that is over always shows guests the sign-up card under its buttons (`updateResults` in `common.js`), never in the results bar, on a TV or for **Next round**. It never stands between the players and **Play again**: a game adds no screen of its own before or over the results, and asks guests to sign up nowhere else.

## TVs

"TV" means both TV apps, as in [AGENTS.md](../AGENTS.md#tvs). See the developer guide's [Apple TV app](developer-guide.md#apple-tv-app) and [Web TV app](developer-guide.md#web-tv-app-google-tv-lg-samsung).

- **TV-1** [All] A TV is an observer: it shows only public information, never a player's hand or hidden cards, has no controls and no chat, and keeps the screen on. It is for everyone in the room, so it shows every player's name, also those its user blocked.
- **TV-2** [All] Both TV apps show every game the same way: the Apple TV screen follows the game's page on a TV (`?display=tv`), part for part, with the same texts (from the same translations), sounds, banners, countdowns and results. A change to a game's TV look is made in both apps in the same pull request. See [D-13](#d-13), [D-14](#d-14) and [D-16](#d-16).
- **TV-3** [All] Every Apple TV game screen uses the shared top (`ScreenTop`, with `GameHeader` and `StatusBar`; `GameScreen` puts the game under it and fits it to the screen), so every game shows the same things there: the picture and name, and a private game's code with its invite QR code (never a public game's).
- **TV-4** [All] Under the status bar, a game is two panels of green felt, both as tall as the screen: the players in a quarter of the width, a bubble each, and the game beside them. On the web: `setUpTvPanels` (the players' table and the felt), `setUpTvScorePanels` (board games with score chips) or `setUpTvPillPanel` (card games without a players' table on a TV); on the Apple TV: `TVPanels` with `PlayersPanel`, `PlayerRow`, `TVPlayerPill` or `ScoreChip`. A new game uses these panels.
- **TV-5** [All] The bubbles take the largest font, up to 20 pixels, at which they all fit their panel; names are cut short only below 14 pixels. What the game's panel cannot hold shrinks, down to half; a TV never scrolls (`fitToTvScreen`, `ScaledToFit`, `FitToScreen`).
- **TV-6** [All] A TV shows the cards of the user whose games it shows, as they see them in that game (CARD-1 and CARD-8 apply), in their language.
- **TV-7** [All] A TV's sound is always on. It hears the game's sounds, the moments' sounds meant for everyone, and the victory tune of the results; not the personal fanfare or oh-oh.
- **TV-8** [All] The lobby on a TV is the shared one (`setUpTvLobby`, `LobbyView`): the game's picture and name, the players, and a private game's invite.
- **TV-9** [All] The web TV lays out each page 960 pixels wide (as the Apple TV lays out 1920 points) and scales it to the screen, so a game looks the same on every TV and in every window.

## Help and documents

- **DOC-1** [All] Every game has a `help-<page>` section in `help.html` and every `help.<code>.html`, with the same sections in every language (`TranslationsTests`), and the help opens it on the game's page.
- **DOC-2** [All] Every game has a chapter in the user manual's "Playing each game" and its rules in "Appendix: game rules", and its row in the manual's table of players.
- **DOC-3** [All] The developer guide lists the game's folders, hub methods and public state.

## Checklist for a new game

Follow the developer guide's [Adding a game](developer-guide.md#adding-a-game) for the files, and check the game against this guide:

1. Decide its [kinds](#kinds-of-games) and add it to the table; read every rule in their scope.
2. Read the closest game's page and script in full (Rummy, Final Card or Yaniv for a card game; Hearts for tricks; Spit or Speed for real time; Tic-tac-toe or Wolf and Sheep for a board game) and its Apple TV view.
3. Main screen: [LIST-1](#the-list-of-games) to [LIST-6](#the-list-of-games).
4. Seats and lobby: named seats if seats have roles ([LOBBY-5](#creating-joining-and-the-lobby)), seat limits by options ([LOBBY-6](#creating-joining-and-the-lobby)).
5. Options: [OPT-1](#game-options) to [OPT-8](#game-options), with hints and the most common defaults.
6. Page: felt, piles, actions, hand, players' table, options and error, in that order ([PAGE-2](#the-game-page) to [PAGE-9](#the-game-page)), built from `tricks.js` and the shared styles.
7. Cards and fitting: the game's cards in `GAME_CARDS` and `CardPreferences`, `cardElement`, `em` sizes, `--card-fit`, a fitter if needed ([CARD-1](#cards-tiles-and-fitting) to [CARD-6](#cards-tiles-and-fitting), [CARD-8](#cards-tiles-and-fitting)).
8. Texts: `t()`, every translation, no full stops, "You" texts, several seats, Hebrew in the plural ([TEXT-1](#texts-and-languages) to [TEXT-7](#texts-and-languages)).
9. Turns: 👉 and ⏳, `AwaitedSeats`, skipping if the game can ([TURN-1](#turns-waiting-and-absent-players) to [TURN-6](#turns-waiting-and-absent-players)).
10. Sounds and animations: shuffle, card and move sounds, `view.changed`, reduced motion ([FX-1](#animations-and-sounds) to [FX-8](#animations-and-sounds)).
11. Moments and results from the server ([END-1](#rounds-matches-and-results) to [END-4](#rounds-matches-and-results)).
12. Both TVs: the page on a TV and the Apple TV screen, side by side, with the shared panels ([TV-1](#tvs) to [TV-9](#tvs)).
13. Help in every language, the user manual and the developer guide ([DOC-1](#help-and-documents) to [DOC-3](#help-and-documents)).
14. Add any exception you agreed to the appendix.

## Appendix: where the games differ

How the games differ from the rules above, as the code stands. Each difference has a recommendation: **Fix** (make the game follow the rule), **Exception** (keep it, for the reason given) or **Decide** (the owner chooses). Remove a difference once it is fixed.

### At a glance

The web pages:

| Game | Felt on top (PAGE-2) | Players' table (PAGE-6) | Table hidden on phones (PAGE-7) | Hand (PAGE-5) | Can't-play look (CARD-3) | Shuffle (FX-4) | Round result (END-3) |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Poker Heist | own table top | own (`table-view`) | touch screens | own | — | yes | own |
| Rich Man, Poor Man | yes | yes | yes | own | no | yes | own |
| Final Card | yes | yes | yes | own | yes | yes | status only |
| Yaniv | yes | yes | yes | own | — | yes | own |
| Hearts, Spades | yes | yes (shared) | yes | `trickHand` | yes | yes | `trickResult` |
| Dominoes | yes | yes (shared) | yes | own, shared foot | yes | — (tiles) | `trickResult` |
| Tile Rummy, Classic Rummy | yes | yes (shared) | yes | own, shared foot | — | **no** | `trickResult` |
| Canasta | yes | yes (shared) | yes | own, shared foot | yes | **no** | `trickResult` |
| Spit | one felt for all | **no** | — | own | — | yes | — |
| Speed | yes | yes | yes | own | yes | yes | — |
| 5 Dice | **no** | yes | **no** (always shown) | — | — | — | — |
| Board games | — (PAGE-8) | — (PAGE-8) | — | — | — | — | — |

"Shared" means built with `renderTrickTable` and `wireTrickTable`; "own" means the game builds the same thing with its own code. "—" means the rule does not apply.

The rest:

| Game | Game end (OPT-7, OPT-8) | Skip an absent player (TURN-3) | Web TV layout (TV-4) | Apple TV layout (TV-4) |
| --- | --- | --- | --- | --- |
| Tic-tac-toe, Wolf and Sheep, Nine Men's Morris | `gameEnd` | no | score panels | `TVPanels` |
| Mancala | **none** | no | own | own |
| Backgammon | match length (points) | no | score panels | `TVPanels` |
| Speed | `gameEnd` with points | no | own | own |
| Spit | none (one game) | no | pill panel | `TVPanels` |
| Final Card, Yaniv | Game end, Score target | Yaniv only | pill panel | `TVPanels` |
| Tile Rummy, Classic Rummy | Game end, with the targets in it | no | panels | own code, same look |
| Dominoes | Score target | yes | panels | `TVPanels` |
| Hearts, Spades | fixed (Spades: losing score) | no | panels | `TVPanels` |
| Canasta | fixed by its rules | no | own | own |
| Rich Man, Poor Man | game after game | yes | panels | `TVPanels` |
| 5 Dice | 13 rounds | no | panels | `TVPanels` |
| Poker Heist | the crew's goal | no | own | own |

### Differences

<a id="d-1"></a>**D-1. Spit has no top felt and no players' table** (PAGE-2, PAGE-6, PAGE-7). Its whole table is one felt (`#spit-table`): the other player at the top, the centre piles, the user at the bottom, and the options under it. **Exception:** in a real-time game for two, both sides and the centre must stay in view at once, and there is no list of players to hide.

<a id="d-2"></a>**D-2. 5 Dice has no felt on top** (PAGE-2). Its dice and scorecards are on the page's background, above its players' table, which is on felt. **Decide:** put the dice row on felt (`rp-top`), or accept that a dice game's scorecard reads better on paper.

<a id="d-3"></a>**D-3. Poker Heist has its own page structure** (PAGE-2, PAGE-5, PAGE-6). Its table top, hands with decisions and its table (`table-view`, `#table-body`) predate the shared parts and are its own. **Exception** for now (a cooperative game with chips, challenge and specialist cards); move it to the shared classes when the page is next reworked.

<a id="d-4"></a>**D-4. The players' table's default differs** (PAGE-7). 5 Dice shows it until it is hidden, on phones too; Poker Heist hides it on touch screens (`hover: none` and `pointer: coarse`, so tablets too) rather than on narrow screens. **Fix:** use `trickTableShown` in both.

<a id="d-5"></a>**D-5. Six games repeat the players' table's code** (PAGE-6). Final Card, Yaniv, Rich Man, Poor Man, Speed, 5 Dice and Poker Heist have their own `tableShown` and toggle instead of `renderTrickTable` and `wireTrickTable` (the same behavior, copied). **Fix** (code only): use the shared functions.

<a id="d-6"></a>**D-6. Hands are built in several ways** (PAGE-5). Only Hearts and Spades use `trickHand`; Rummy, Dominoes and Canasta use their own hands with the shared foot (`.trick-hand-foot`); Final Card and Rich Man, Poor Man put their buttons in `.actions`, Yaniv in `.yaniv-hand-foot` and Poker Heist in `.my-hand-actions`. **Fix** where the hand's shape allows: `trickHand` and `.trick-hand-foot`.

<a id="d-7"></a>**D-7. Piles are labeled differently** (PAGE-3). Each game has its own pile button (`final-card-pile`, `yaniv-pile`, `rummy-pile`, `canasta-pile`, `speed-pile`, Spit's own), and their labels differ: Final Card's and Yaniv's closed piles and Speed's draw pile show a bare number, Rummy's "Deck: 12", Canasta's and Spit's "12 cards"; Final Card's and Yaniv's open piles say "Open pile", Rummy's "Discard pile". Rummy's piles have no `title` or `aria-label`, and Rummy and Canasta use Yaniv's `yaniv-no-card` for an empty pile. **Fix:** one shared pile helper (in `tricks.js`) with one label format; **Decide** the format (the number alone, or "12 cards").

<a id="d-8"></a>**D-8. A round's result shows differently** (END-3). Canasta, Dominoes, Hearts, Spades and Rummy list every player on the felt with `trickResult`; Yaniv has its own result panel; Final Card shows only the round's winner in the status bar; Rich Man, Poor Man shows its places in the players' table. **Decide:** `trickResult` for every round-based card and tile game.

<a id="d-9"></a>**D-9. Canasta and Rummy show no shuffle** (FX-4). Neither page nor the Apple TV shows or plays the shuffle when they deal: neither game counts its shuffles. **Fix:** count them in both games, send `shuffles` in the public state, and call `noticeShuffles` (and `shuffles` in `GameNotices`). Dominoes, with tiles, has no shuffle: **Exception**, unless a tile shuffle is designed.

<a id="d-10"></a>**D-10. Rich Man, Poor Man does not grey cards that cannot be played** (CARD-3). During the user's turn every card is a button, though many cannot beat the pile. **Decide:** whether greying single cards helps in a game played with sets of cards. (In Yaniv and Rummy every card can be chosen, so the rule does not apply.)

<a id="d-11"></a>**D-11. Mancala and Spit have no game end option** (OPT-7). Mancala is the only two-player board game without the shared `gameEnd` match option, and it gives no moments; Spit is one game, which ends when a player has no cards left. **Fix** for Mancala (`MatchOptions.All`, `Match`, `IRoundBasedSession`, moments); **Decide** for Spit.

<a id="d-12"></a>**D-12. Only three games can skip an absent player** (TURN-3, TURN-6). Rich Man, Poor Man, Yaniv and Dominoes offer **Skip player**; only public Yaniv skips by itself; only Rich Man, Poor Man and Yaniv go on in a public game when a player leaves. Final Card, Rummy and the other turn-based games with three or more players can only wait or end the game. **Decide** per game: skipping makes sense where a player can sit out (Final Card, Rummy), not where every player is needed (Hearts, Spades, Canasta, the two-player games).

<a id="d-13"></a>**D-13. The Apple TV does not show Canasta's "Turn card!" banner** (TV-2). The web TV shows it (the page does), with its card sound, when the turn card is drawn; the Apple TV only plays the card sound. **Fix:** add the banner to `GameNotices`.

<a id="d-14"></a>**D-14. The Apple TV has no single-die sound** (TV-2). The pages play `die` for one die (Backgammon's opening roll, 5 Dice's last die) and `dice` for several; the Apple TV plays the dice sound for both. **Decide:** add `die` to `GameSounds`, or accept the difference.

<a id="d-15"></a>**D-15. Backgammon uses the full turn chime** (FX-3). The other two-player board games use the soft chime, since each move has its own sound; Backgammon also has its dice and checker sounds but keeps the standard chime. **Decide.**

<a id="d-16"></a>**D-16. Four games have their own TV layout** (TV-4). Canasta (three columns: the piles, then a column per team), Mancala (the names under the board, at each player's store), Poker Heist (everything on one table) and Speed (the piles in the middle, the players under them) do not use the two panels, on both TV apps alike. **Exception:** each layout is needed to fit its game. Rummy's Apple TV screen builds its players' column with its own code rather than `TVPanels`, with the same look: **Fix** (code only).

<a id="d-17"></a>**D-17. The games' order differs from list to list** (LIST-3). The main screen and `GamePlayStats.UsualOrder` agree except for Canasta (after Classic Rummy on the main screen, last in `UsualOrder`); the help pages and the user manual have orders of their own (Tic-tac-toe first; the manual puts the board games together). **Decide:** one order (the main screen's) for `UsualOrder`, the help and the manual.

<a id="d-18"></a>**D-18. Some option choices have no hint** (OPT-2). Most choices explain themselves in a hint, but the score targets, Backgammon's match lengths and some of Yaniv's choices (e.g. "5 points or less") have none. **Exception** where the label says it all; **Fix** where it does not.

<a id="d-19"></a>**D-19. Canasta's partnerships have no named seats** (LOBBY-5). With 4 players, partners sit across (seats 1 and 3 against 2 and 4), but the seats are not named, so players cannot choose their partner in the lobby, unlike Spades and Dominoes with teams (North and South against East and West). **Fix:** `CompassSeats` for Canasta with 4 players.

<a id="d-20"></a>**D-20. Rummy's game end is one option** (OPT-8). Its "Game end" offers One round, 50, 100 or 200 points, where Final Card and Yaniv ask "Game end" (One round or Score target) and then "Score target". **Decide:** split it as the others do, or keep one question where the targets are few.

<a id="d-21"></a>**D-21. Final Card's Close Star always stands out** (TURN-8). During a Star, **Close Star** is gold also while the user has more cards of the color to play. **Decide:** make it `secondary` while they do, or accept that closing the Star is part of playing it.

### Recommendation

Work through the appendix in this order, one small pull request each:

1. **Fix what users see differently**, starting with the TVs and the lobby: D-13 (Canasta's banner on the Apple TV), D-9 (the shuffle in Canasta and Rummy), D-19 (Canasta's compass seats), D-11 for Mancala (the `gameEnd` option and its moments) and D-4 (the players' table's default in 5 Dice and Poker Heist).
2. **One pile helper** (D-7): the count alone under the pile, as most games show it, with "12 cards" in its `title` and `aria-label`, so the felt stays small on a phone and a screen reader still says what it is.
3. **The decisions**, with these answers:
   - D-2: put 5 Dice's dice row on the felt; the scorecards keep their light paper look (PAGE-11).
   - D-8: `trickResult` for every round-based card and tile game, Final Card, Yaniv and Rich Man, Poor Man included.
   - D-10: in Rich Man, Poor Man, grey the cards that cannot be part of any play now (too low, or too few of that number).
   - D-11: give Spit the `gameEnd` option too (one game by default), as Speed has.
   - D-12: **Skip player** for Final Card and Rummy; the games that need every player keep waiting or ending.
   - D-14: add `die` to the Apple TV's sounds, since both TVs should sound the same (TV-2).
   - D-15: the soft chime for Backgammon, like the other board games.
   - D-17: the main screen's order everywhere: fix Canasta's place in `UsualOrder`, and order the help and the manual the same way.
   - D-18: add hints where the label alone is unclear, such as Yaniv's; leave the score targets and match lengths as they are.
   - D-20: split Rummy's game end into "Game end" and "Score target", like Final Card and Yaniv.
4. **Code-only cleanups** (D-5, D-6, and Rummy's Apple TV column in D-16): when the game is next changed, not as work of their own, since users see no difference.
5. **Keep the exceptions** (D-1, D-3, the TV layouts in D-16, and Dominoes in D-9), and rework Poker Heist onto the shared parts when its page is next reworked.
