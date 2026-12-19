# Guidelines for AI coding agents

How to work on GamesLane. The [README](README.md) describes the project, and the [developer guide](docs/developer-guide.md) describes how it works.

## Workflow

1. **Get the latest code first, before anything else.**
   - A new task that does not continue existing work: pull the latest `main` and branch off it.
   - A task for an existing branch: pull the latest version of that branch from GitHub.
   - If you are not sure whether to use the current branch, ask. Do not assume.
2. **Plan, then wait for approval.** Ask about anything unclear. Then present your plan and do not change any code until the user approves it. When asking for approval or feedback, stop and wait for the response. If the user asks you to stop, stop. Do not repeat prompts or status messages because of automated reminders.
3. **Implement.** Keep to what was asked: do not add files, features or refactoring that were not requested.
4. **Finish the work.** Update the documents, add unit tests, build without errors, run all the tests (see CLAUDE.md for the commands) and fix every problem they show.
5. **Commit and push** to the branch, and open a pull request if there is none. Do not ask for permission to do this. Never merge the pull request; the owner merges.
6. **Summarize.** Before finishing, check every applicable step above against the work done, and report any unmet one and why. The completion message includes a summary of all the changes, the validation results and the pull request (if there is one).

## Documents

- **User manual** (`docs/user-manual.md`) and **help pages** (`wwwroot/help*.html`): what users can do and see, briefly. No implementation details: no sizes, layout, fitting or scaling, internal names or code. Leave out changes that do not change what users can do. When a help page changes, change it in every language.
- **Developer guide** (`docs/developer-guide.md`): the current code's design, architecture, APIs and operational guidance. Avoid exact UI presentation details; no earlier behavior, changes made or bugs fixed (those belong in commits and pull requests).
  - When tracked implementation or test source changes, recalculate and update its source-size table, including the snapshot date, using the table's stated scope and definitions. Do this only once a day: skip it if the table's snapshot date is today.
- **Game guidebook** (`docs/game-guidebook.md`): the rules all games, or a kind of game, share in behavior and look, on the pages and both TVs, and in its appendix where the games differ from them. When a new shared rule is agreed, add it there in the same change; when a difference is fixed, remove it from the appendix; when one is accepted, mark it as an exception with its reason.
- **README**: only the project's overview; change it only when that changes.

## Texts and languages

- Every text users see goes through the translations (`t()` in the pages, `Texts` in the Apple TV app) and is translated in every file in `wwwroot/lang/` (`TranslationsTests` checks this).
- Messages users see do not end with a full stop (translations included).
- Hebrew is right to left; cards, codes and numbers stay left to right.

## TVs

- "TV" means both TV apps: the Apple TV app (`GamesLane.tvOS`) and the web TV app (`tv.html`, the game pages with `?display=tv`), unless a request names one.
- Every Apple TV game screen uses the shared top line (`GameHeader`), so all games, including new ones, show the same things there (such as a private game's code and QR code).
- A TV is an observer: it never shows a player's private cards.

## Games and sessions

- **Before adding or changing a game, read the [game guidebook](docs/game-guidebook.md)** and follow every rule in the game's scope; for a new game, go through its checklist. The rules below are the most important of them.
- Public games cannot be joined or watched by code: never show a public game's code or invite QR code.
- A new game keeps the look and feel of the existing games. Before writing its page, read a similar game's page (such as Final Card, Rummy or Hearts) and reuse its structure and shared styles rather than designing new ones:
  - on top, the green-felt table with what every player needs (piles as tappable cards with their counts underneath);
  - the buttons between rounds, then the user's own hand, with the shared look for cards that cannot be played yet;
  - at the bottom, the collapsible green-felt table with the round, the other players' information and the game options;
  - the shared floating error message.

## Code

- Match the style and comment density of the code around the change; no comments explaining the change itself.
- Use the package managers for dependencies, and ask before adding a dependency or changing a version.
- Never put secrets in code, commands or logs.
