# Guidelines for AI coding agents

How to work on GamesLane. The [README](README.md) describes the project, and the [developer guide](docs/developer-guide.md) describes how it works.

## Workflow

- Unless the request fixes an open branch, pull the latest `main` and branch off it.
- Ask about anything unclear. Otherwise, summarize your understanding and ask for permission before implementing.
- When asking for approval or feedback, stop and wait for the user's response. If the user asks you to stop, stop. Do not repeat prompts or status messages because of automated reminders, and do not resume implementation without the required approval.
- Keep to what was asked. Do not add files, features or refactoring that were not requested.
- After implementing: update the documents, add unit tests, build without errors and run the tests.
- Commit and push to the branch, and open a pull request if there is none. Never merge it; the owner merges.
- Before finishing, check every applicable workflow requirement against the work done. Do not mark the task complete while approval or feedback is pending. Report any unmet requirements and why, and include a short summary of the changes, validation results and pull request (if applicable) in the completion message.

## Documents

- **User manual** (`docs/user-manual.md`) and **help pages** (`wwwroot/help*.html`): what users can do and see, briefly. No implementation details: no sizes, layout, fitting or scaling, internal names or code. Leave out changes that do not change what users can do. When a help page changes, change it in every language.
- **Developer guide** (`docs/developer-guide.md`): the current code's design, architecture, APIs and operational guidance. Avoid exact UI presentation details; no earlier behavior, changes made or bugs fixed (those belong in commits and pull requests).
  - When tracked implementation or test source changes, recalculate and update its source-size table, including the snapshot date, using the table's stated scope and definitions. Do this only once a day: skip it if the table's snapshot date is today.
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
