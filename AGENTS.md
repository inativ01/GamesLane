# Guidelines for AI coding agents

How to work on GamesLane. The [README](README.md) describes the project, and the [developer guide](docs/developer-guide.md) describes how it works.

## Workflow

1. **Get the latest code first, before anything else.**
   - A new task that does not continue existing work: pull the latest `main` and branch off it.
   - A task for an existing branch: pull the latest version of that branch from GitHub.
   - If you are not sure whether to use the current branch, ask. Do not assume.
2. **Plan, then wait for approval.** Ask about anything unclear. Then present your plan and do not change any code until the user approves it. A plan that adds or changes a game names the [game guidebook](docs/game-guidebook.md) rules it relies on, any exception it needs, and any new shared rule it would add. When asking for approval or feedback, stop and wait for the response. If the user asks you to stop, stop. Do not repeat prompts or status messages because of automated reminders.
3. **Implement.** Keep to what was asked: do not add files, features or refactoring that were not requested.
4. **Finish the work.** Update the documents, add unit tests, build without errors, run all the tests (see CLAUDE.md for the commands) and fix every problem they show.
5. **Commit and push** to the branch, and open a pull request if there is none. Do not ask for permission to do this. Never merge the pull request; the owner merges.
6. **Summarize.** Before finishing, check every applicable step above against the work done, and report any unmet one and why. The completion message includes a summary of all the changes, the validation results and the pull request (if there is one); for a game change, also the guidebook rules checked and the rules added to it or the differences changed in its appendix.

## Documents

- **User manual** (`docs/user-manual.md`) and **help pages** (`wwwroot/help*.html`): what users can do and see, briefly. No implementation details: no sizes, layout, fitting or scaling, internal names or code. Leave out changes that do not change what users can do. When a help page changes, change it in every language.
- **Developer guide** (`docs/developer-guide.md`): the current code's design, architecture, APIs and operational guidance. Avoid exact UI presentation details; no earlier behavior, changes made or bugs fixed (those belong in commits and pull requests).
  - When tracked implementation or test source changes, recalculate and update its source-size table, including the snapshot date, using the table's stated scope and definitions. Do this only once a day: skip it if the table's snapshot date is today.
- **Game guidebook** (`docs/game-guidebook.md`): the rules all games, or a kind of game, share in behavior and look, on the pages and both TVs, and in its appendix where the games differ from them. Keep it current without being asked. When a new shared rule is agreed, add it there in the same change: a request or decision about one game's behavior or look that would hold for other games too (such as "all card games should…", or a change the user asks to repeat in another game) is a new rule. When a change makes a game differ from a rule, add the difference to the appendix; when a difference is fixed, remove it from the appendix; when one is accepted, mark it as an exception with its reason.
- **README**: only the project's overview; change it only when that changes.

## Texts and languages

- Every text users see goes through the translations (`t()` in the pages, `Texts` in the Apple TV app) and is translated in every file in `wwwroot/lang/` (`TranslationsTests` checks this).
- Messages users see do not end with a full stop (translations included).
- Hebrew is right to left; cards, codes and numbers stay left to right.

## TVs

"TV" means both TV apps: the Apple TV app (`GamesLane.tvOS`) and the web TV app (`tv.html`, the game pages with `?display=tv`), unless a request names one.

## Games

Before adding or changing a game, read the [game guidebook](docs/game-guidebook.md) closely and follow every rule in the game's scope, on the pages and both TVs; for a new game, go through its checklist.

## Code

- Match the style and comment density of the code around the change; no comments explaining the change itself.
- Use the package managers for dependencies, and ask before adding a dependency or changing a version.
- Never put secrets in code, commands or logs.
