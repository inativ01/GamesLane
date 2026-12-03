# Guidelines for AI coding agents

How to work on GamesLane. The [README](README.md) describes the project, and the [developer guide](docs/developer-guide.md) describes how it works.

## Workflow

- Unless the request fixes an open branch, pull the latest `main` and branch off it.
- Ask about anything unclear. Otherwise, summarize your understanding and ask for permission before implementing.
- **Mandatory pre-implementation gate:** After reviewing the relevant files, summarize the proposed scope and files to change, then use `ask_user` to request explicit approval. Do not edit, create or delete files, run file-changing formatters, stage, commit, push or delegate implementation before the user answers yes. Treat requests such as “fix,” “implement” or “address” as the task scope, not as approval to skip this checkpoint. If the user declines or cancels, stop.
- Keep to what was asked. Do not add files, features or refactoring that were not requested.
- After implementing: update the documents, add unit tests, build without errors and run the tests.
- Commit and push to the branch, and open a pull request if there is none. Never merge it; the owner merges.
- Finish with a short summary of the work.

## Documents

- **User manual** (`docs/user-manual.md`) and **help pages** (`wwwroot/help*.html`): what users can do and see, briefly. No implementation details: no sizes, layout, fitting or scaling, internal names or code. Leave out changes that do not change what users can do. When a help page changes, change it in every language.
- **Developer guide** (`docs/developer-guide.md`): the implementation details, as the code is now. No earlier behavior, changes made or bugs fixed (those belong in commits and pull requests).
  - Whenever tracked implementation or test source changes, recalculate and update its source-size table, including the snapshot date, using the table's stated scope and definitions.
- **README**: only the project's overview; change it only when that changes.

## Texts and languages

- Every text users see goes through the translations (`t()` in the pages, `Texts` in the Apple TV app) and is translated in every file in `wwwroot/lang/` (`TranslationsTests` checks this).
- Hebrew is right to left; cards, codes and numbers stay left to right.

## TVs

- "TV" means both TV apps: the Apple TV app (`GamesLane.tvOS`) and the web TV app (`tv.html`, the game pages with `?display=tv`), unless a request names one.
- Every Apple TV game screen uses the shared top line (`GameHeader`), so all games, including new ones, show the same things there (such as a private game's code and QR code).
- A TV is an observer: it never shows a player's private cards.

## Games and sessions

- Public games cannot be joined or watched by code: never show a public game's code or invite QR code.

## Code

- Match the style and comment density of the code around the change; no comments explaining the change itself.
- Use the package managers for dependencies, and ask before adding a dependency or changing a version.
- Never put secrets in code, commands or logs.
