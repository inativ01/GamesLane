# CLAUDE.md

@AGENTS.md

Read the [developer guide](docs/developer-guide.md) for the design and the APIs. This file gives the commands, a map of the code and the places to start.

## Commands

| Task | Command |
| --- | --- |
| Run the server | `dotnet run --project GamesLane.Server --launch-profile http` (http://localhost:5171; the connection string is set with `dotnet user-secrets set 'ConnectionStrings:GamesLane' '<connection string>'` in `GamesLane.Server/`) |
| .NET unit tests (xUnit) | `dotnet test` |
| Page tests (Node) | `node --test GamesLane.Server.Tests/*.test.js` |
| Syntax check of a page script | `node --check GamesLane.Server/wwwroot/<file>.js` |
| Apple TV app tests (XCTest) | `cd GamesLane.tvOS && xcodebuild -scheme GamesLane -destination 'platform=tvOS Simulator,name=Apple TV 4K (4th generation)' test` |
| iPhone and Android apps | `cd GamesLane.Mobile && npm install`, then `npm run ios` or `npm run android` (see the [developer guide](docs/developer-guide.md#iphone-app)) |

The pages have no build step. The `.js` page tests are not run by `dotnet test`, so run both.

## Code map

- `GamesLane.Server/Games/<Game>/`: pure game rules, with no seats, users or connections. Unit tests live in `GamesLane.Server.Tests/`.
- `GamesLane.Server/Sessions/`: one session per game (`GameSession` is the base class), the session store, and saving. Session state is saved as JSON; see the developer guide's "Saved sessions".
- `GamesLane.Server/Hubs/GameHub.cs`: the only entry point for game actions. Game actions each call one `Try…` method on the session.
- `GamesLane.Server/Auth/`, `Users/`, `Stats/`, `Tv/`, `Notifications/`, `Feedback/`: sign-in and tokens, user levels and game settings, usage counts, the TV apps, turn notifications, and the feedback form.
- `GamesLane.Server/wwwroot/`: the pages. `common.js` is the shared framework (sessions, chat, connection, help). Each game has `<game>.html` and `<game>.js`. `lang/` holds the translations, and `i18n.js` defines `t()`.
- `GamesLane.Server/Data/`: the EF Core database context and migrations.
- `GamesLane.Mobile/`: Capacitor shells for the iPhone and Android apps, which show the live site.
- `GamesLane.tvOS/`: the Apple TV app in SwiftUI. It draws each game from the session's public state.
- `docs/`: the user manual, the developer guide, and the App Store and Google Play submission notes.

## Where to start

- **A new game:** read the [game guidebook](docs/game-guidebook.md) in full and go through its checklist, then follow the steps in the developer guide's [Adding a game](docs/developer-guide.md#adding-a-game). The Apple TV app needs a screen for it, and the web TV app needs its page in `TV_GAME_PAGES` (see [TVs](AGENTS.md#tvs)).
- **Changing an English message on the server:** change its key in every file in `GamesLane.Server/wwwroot/lang/`. `TranslationsTests` checks that every translation exists.
- **Changing a saved session's fields:** saves made by the old code stop loading (`SessionSnapshot.Version`). See the developer guide's [Sessions and seats](docs/developer-guide.md#sessions-and-seats).
- **Help pages:** change `help.html` and every `help.<code>.html` together, with the same sections.
- **Source-size table:** the developer guide's table has its own rules (see [Documents](AGENTS.md#documents) in AGENTS.md).

## Gotchas

- Keep the keep-alive timing matched in four places: `KeepAliveInterval` and `ClientTimeoutInterval` in `Program.cs`, `withKeepAliveInterval` and `withServerTimeout` in `common.js` and `tv.js`, and `keepAliveInterval` and `serverTimeout` in the Apple TV app's `HubConnection.swift`. The timeout must stay at least twice the interval.
- Secrets live only in Render's environment and secret files, or in `dotnet user-secrets` locally. Never put them in the repo.
- The Apple TV app and the Android app read the server from `GAMESLANE_SERVER` when built. Restore the production value of the Debug setting in `GamesLane.tvOS/GamesLane.xcodeproj` before committing; it is easy to commit a local address by mistake.
- Every push to `main` deploys to Render, and a change under `GamesLane.Mobile/` also builds and uploads the Android app.
