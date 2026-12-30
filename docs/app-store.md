# App Store submission

Everything App Store Connect asks for when submitting the GamesLane iPhone and iPad app (`GamesLane.Mobile/ios`) and the Apple TV app (`GamesLane.tvOS`), ready to copy. The Android app's submission is in [play-store.md](play-store.md). Keep it in step with the apps: the privacy answers must match the apps' privacy manifests (`GamesLane.Mobile/ios/App/App/PrivacyInfo.xcprivacy`, and the Apple TV app's, see [Apple TV](#apple-tv)) and the [privacy policy](../GamesLane.Server/wwwroot/privacy.html).

Both apps have the bundle ID `com.gameslane.app`, so they are **one app** in App Store Connect with two platforms, iOS and tvOS (universal purchase): one name, privacy answers, age rating and price; each platform has its own version page (description, keywords, screenshots, build, review notes) and is reviewed and released on its own.

- [Before submitting](#before-submitting)
- [App information](#app-information)
- [Version page: the listing](#version-page-the-listing)
- [Apple TV](#apple-tv)
- [Screenshots](#screenshots)
- [App Privacy](#app-privacy)
- [Age rating](#age-rating)
- [Pricing and availability](#pricing-and-availability)
- [App Review information](#app-review-information)
- [Review notes](#review-notes)

## Before submitting

Decided:

- **Chat (guideline 1.2, user-generated content):** public games, which seat people who do not know each other, have no chat. Only private games, played with people one invited, have it. That alone is not enough for Apple, since names and pictures show in public games and anyone with a code can join: everyone agrees to the [terms of use](https://gameslane.onrender.com/terms.html) before using the app, offensive words are refused, players and messages can be reported and blocked, and admins act on reports within 24 hours on the admin page (they get a notification, and can remove content and ban users).
- **Game names (guideline 5.2, intellectual property):** every game has its own name in GamesLane. Poker Heist's challenge and specialist cards follow a published game's cards; make sure their texts and pictures may be used.

Checklist:

- [ ] Checked on an iPhone and an iPad, in the app: sign-in with Apple, Google, Microsoft and Discord; a join link opened from another app opens the game in the app; turn notifications (allowed when first seated; shown with the phone locked, with another app in front and with the app closed; none while the game is on screen; a tap opens the game, also when the app was closed); the screen staying on during a game. The Apple key on Render has APNs enabled.
- [ ] A TestFlight build from Xcode Cloud, tested: it uses Apple's production push service, like the App Store version.
- [ ] The version is right (`MARKETING_VERSION`, 1.0 for the first release; see the developer guide's [iPhone app](developer-guide.md#iphone-app)).
- [ ] A screen recording from a physical iPhone, attached under App Review Information: opening the app for the first time and agreeing to the terms, reporting a chat message, and blocking a player.
- [ ] Screenshots for iPhone and iPad.
- [ ] Everything below filled in, then **Add for Review**.

Apple TV (see [Apple TV](#apple-tv)):

- [ ] Checked with the website and on an Apple TV: pairing from a phone's browser (QR code and typed code), Watch on TV across several games, a second user seeing the TV as in use, the link ending 60 seconds after the TV or the user's pages close, the layout and the sounds' volume.
- [x] The Apple TV app's privacy manifest declares its TV ID and name, with no tracking.
- [ ] The tvOS platform added to the app, and a TestFlight build from the Apple TV's Xcode Cloud workflow (already created) tested on an Apple TV.
- [ ] The App Privacy answers updated with the TV's data, before the first tvOS review (they apply to both platforms).
- [ ] A review account created and filled in under App Review Information (pairing a TV needs an account).
- [ ] Apple TV screenshots, then the tvOS version page filled in, then **Add for Review**.

## App information

| Field | Value |
| --- | --- |
| Name (30 characters) | `GamesLane` — if the name is taken: `GamesLane: Board & Card Games` |
| Subtitle (30) | `Board & card games with family` |
| Bundle ID | `com.gameslane.app` |
| SKU | `gameslane-ios` (any text; never shown) |
| Primary language | English (U.S.) |
| Category | Games; subcategories **Board** and **Card** |
| Secondary category | Entertainment (optional) |
| Content rights | Does not contain, show or access third-party content (the sounds are Kenney's Casino Audio, CC0) |
| Privacy policy URL | https://gameslane.onrender.com/privacy.html |
| Copyright | `2026 Isaac Nativ` |

**Languages:** the app declares the site's seven languages (`CFBundleLocalizations` in `Info.plist`: `en`, `he`, `es`, `fr`, `pt-BR`, `zh-Hans`, `zh-Hant`; the Apple TV app's `GamesLane.tvOS/Info.plist` lists the same), so the App Store can list them. After uploading a build, check that the version page shows them. The listing itself can also be translated in App Store Connect (each language's name, subtitle, description and keywords).

## Version page: the listing

**Promotional text** (170 characters; can be changed at any time without a new review):

> Classic board and card games to play together, in the same room or far apart. Free, no ads, and no account needed.

**Description** (4000 characters):

> GamesLane brings classic board and card games to the family table, and to friends and family wherever they are.
>
> Create a private game, send the invite link or the game code, and play together in real time. A favourite setup: an iPad or TV shows the table while each player plays on their own phone. No one nearby? Join a public game and play with others on GamesLane, or take several seats and play on one device.
>
> GAMES INCLUDE
> • Backgammon: matches with the doubling cube
> • Hearts: passing cards, to 100 points
> • Spades: two teams, bidding with Nil and Blind Nil
> • Dominoes: Block, Draw and All Fives
> • Yaniv: call Yaniv with the lowest hand, but beware of Assaf
> • Final Card: the fast shedding game, in US or Israeli style
> • Rich Man, Poor Man: the shedding game for 4 to 12 players
> • Poker Heist: a cooperative poker game
> • 5 Dice: the classic five-dice game, alone or with up to 8 players
> • Tic-tac-toe
> • Tile Rummy and Classic Rummy, with an optional turn timer
> • Speed: the fast two-player card game, played without turns
>
> MADE FOR PLAYING TOGETHER
> • Real-time play on phones, tablets and computers
> • A notification when it is your turn, so you can put the phone down
> • The screen stays on while a game is played
> • Leave and come back: your seat waits for you
> • Game chat, and options for each game's house rules
> • Help on every screen, with the full rules of every game
> • English, Hebrew, Spanish, French, Portuguese and Chinese
>
> SIMPLE AND PRIVATE
> • Play straight away as a guest, or sign in with Apple to keep your profile on all your devices
> • Free, with no ads, no in-app purchases and no tracking

**Keywords** (100 characters, commas without spaces; the name and category need not be repeated):

```
board games,card games,backgammon,hearts,spades,dominoes,yaniv,family,multiplayer,friends
```

| Field | Value |
| --- | --- |
| Support URL | https://github.com/inativ01/GamesLane/issues |
| Marketing URL (optional) | https://gameslane.onrender.com |
| Version | 1.0 |
| What's New | Not shown for the first version |
| Build | The TestFlight build to release, chosen from the list |
| Release | Manually release this version (to choose the day), or automatically after approval |

## Apple TV

The Apple TV app shows the games its paired user opens, as someone watching (the table, never anyone's hidden cards); it is played from phones and computers, not on the TV. See the developer guide's [Apple TV app](developer-guide.md#apple-tv-app).

**Adding the platform:** App Store Connect → the GamesLane app → the **+** next to the platforms in the sidebar → **tvOS**, which creates the tvOS version page (1.0). Builds come from `GamesLane.tvOS/GamesLane.xcodeproj` (`MARKETING_VERSION` 1.0, its own version, raised for each Apple TV release), through the Xcode Cloud workflow for that project, which exists (archive for tvOS, TestFlight internal testing), built for production (`GAMESLANE_SERVER` not set). The app's `Info.plist` already declares no non-exempt encryption.

**In the build already:** the layered app icon (400 × 240 and the App Store's 1280 × 768) and the top shelf images (1920 × 720 and wide 2320 × 720), in `GamesLane/Assets.xcassets/App Icon & Top Shelf Image.brandassets`. App Store Connect takes the App Store icon from the build.

**Privacy manifest:** `GamesLane/PrivacyInfo.xcprivacy` in the tvOS target declares no tracking or required-reason APIs (the app uses the Keychain, which needs none; if `UserDefaults` is added, declare `NSPrivacyAccessedAPICategoryUserDefaults` with reason `CA92.1`). It declares **Device ID** (the TV's ID) and **Other Data Types** (the TV's name), linked to the user, for App Functionality.

**Version page (tvOS)**, its own texts:

**Promotional text** (170):

> Show your GamesLane games on the big screen: the whole table for everyone in the room, while each player plays on their phone.

**Description** (4000):

> GamesLane on Apple TV shows your games on the big screen, for everyone in the room to follow, while each player plays on their own phone, tablet or computer.
>
> Pair the TV with your GamesLane account in a few seconds: scan the QR code on the TV with your phone, or type the code shown in your profile at gameslane.onrender.com. Turn on Watch on TV, and every game you open appears on the TV.
>
> WHAT THE TV SHOWS
> • The lobby: the game and the players seated
> • Poker Heist: the shared cards, the chips, the chip table, the hands as they are revealed, and the heist's cards with what each one does
> • The game sounds, and confetti when the crew opens a vault
> • Never anyone's hidden cards: the TV sees what someone watching sees
>
> Every game is available on Apple TV.
>
> Free, with no ads, no in-app purchases and no tracking. In English, Hebrew, Spanish, French, Portuguese and Chinese.

**Keywords** (100):

```
board games,card games,poker heist,family,party,multiplayer,big screen,watch,friends,tv
```

The other fields (support URL, marketing URL, release) are as on the iOS version page. **Requires:** a GamesLane account (free) and a phone, tablet or computer to play on; say so in the description, as above, so the listing does not suggest the games are played with the remote.

## Screenshots

Up to 10 per device size; the first three show in search results. Take them in the Simulator (**File → Save Screen**, or ⌘S) on the largest iPhone, the 13-inch iPad Pro and Apple TV 4K, with the app built for the production site.

| Device | Size |
| --- | --- |
| iPhone 6.9" | 1320 × 2868 (or 1290 × 2796), portrait |
| iPad 13" | 2064 × 2752 (or 2048 × 2732), portrait |
| Apple TV | 3840 × 2160 or 1920 × 1080, landscape only (required for the tvOS version; no alpha channel) |

Apple TV screens (pair the Simulator's TV with an account and open the games in a browser): the pairing screen with the QR code; a lobby with players seated; Poker Heist with the shared cards and the chip table; hands being revealed; a vault opened (confetti); the waiting screen in Hebrew or Chinese.

Suggested screens, each in a game in progress with a few players seated (several seats on one device work):

1. The main screen with the list of games.
2. Backgammon.
3. A card game with the hand showing (Hearts, Yaniv or Final Card).
4. Dominoes.
5. The lobby with the players seated, or the invite dialog (tap the game code) with its QR code.
6. A turn notification on the lock screen.
7. The same game in Hebrew or Chinese, to show the languages.

An optional app preview video (15–30 seconds) can be recorded in the Simulator (**File → Record Screen**).

## App Privacy

**Data used to track you:** none. **Tracking:** No (no advertising, no third-party analytics, no data brokers).

App Store Connect answers cover both Apple platforms. Use the data types below for the questionnaire, and keep each platform's privacy manifest aligned separately: [iOS manifest](../GamesLane.Mobile/ios/App/App/PrivacyInfo.xcprivacy) and [Apple TV manifest](../GamesLane.tvOS/GamesLane/PrivacyInfo.xcprivacy).

| Apple's data type | What it is in GamesLane | Linked to the user | Purpose |
| --- | --- | --- | --- |
| Contact Info → Name | The display name; with Apple, Google, Microsoft or Discord, the name given by the service as the first display name | Yes | App Functionality |
| Identifiers → User ID | The GamesLane account ID or username, and the account ID at Apple, Google, Microsoft or Discord | Yes | App Functionality |
| Identifiers → Device ID | The device token for turn notifications, if allowed; on Apple TV, the TV's ID, saved with the accounts paired with it | Yes | App Functionality |
| User Content → Photos or Videos | An uploaded profile picture (optional) | Yes | App Functionality |
| User Content → Gameplay Content | The games created or joined and the moves made | Yes | App Functionality |
| User Content → Other User Content | Chat messages in a game; reports of players, with the messages they are about, and the players a user blocked | Yes | App Functionality |
| User Content → Customer Support | Feedback sent through the form, posted as a public GitHub issue; the display name is optional | Yes, when the name is included | App Functionality |
| Usage Data → Product Interaction | Account-linked game counts and last-played times used to order the game list; anonymous daily counts of visits and game activity | Yes | Product Personalization; Analytics |
| Other Data Types | Apple TV's name (e.g. "Living Room"), salted password hashes for username/password accounts, and Apple's encrypted account-revocation token | Yes | App Functionality |

Not collected: email address, phone number, location, contacts, payment information, browsing history, diagnostics. Passwords are never stored in readable form; username/password accounts store only a salted hash.

## Age rating

Answer the questionnaire as follows; App Store Connect then computes the rating.

| Question | Answer |
| --- | --- |
| Violence, sexual content, profanity, horror, drugs, alcohol, tobacco | None |
| Simulated gambling | None (card and dice games played for points; no betting and no money) |
| Contests | None |
| Unrestricted web access | No (other sites open in Safari) |
| User-generated content | Yes: display names and profile pictures, seen by the other players, and chat in private games |
| Messaging and chat | Yes: chat between the players of a private game, who invited each other by link or code. Public games have no chat. Offensive words are filtered, and players can be reported and blocked |
| Advertising | No |
| Parental controls, age assurance | No |
| Medical or wellness topics | No |

The questionnaire decides the rating; with chat limited to invited players, expect a low one (likely 9+). The rating is the app's, for both platforms; the Apple TV app adds nothing to it (it shows no chat and opens no web pages).

## Pricing and availability

- Price: **Free**. No in-app purchases, no subscriptions.
- Availability: all countries and regions (or a chosen list).
- iPhone, iPad and Apple TV (tvOS 18 or later); one free download covers all of them (universal purchase). Not offered on Mac with Apple silicon or on Apple Vision Pro, unless tested there.

## App Review information

| Field | Value |
| --- | --- |
| Sign-in required | iOS: No. Everyone plays as a guest; no account is needed. tvOS: **Yes**, pairing a TV needs a GamesLane account |
| Demo account | iOS: none needed. tvOS: a username and password account made for the review (e.g. `applereview`, created on the website with **Create account**; its password only in App Store Connect, never in the repository). Keep it used, or it is deleted after 30 days unused |
| Contact | Isaac Nativ, gameslane@yahoo.com, and a phone number (App Store Connect requires all four fields: first name, last name, phone and email; Apple uses them only during the review) |
| Notes | iOS: the text under [Review notes](#review-notes); tvOS: the text under [Review notes for Apple TV](#review-notes-for-apple-tv) |
| Attachment | iOS: the screen recording of agreeing to the terms, reporting and blocking (required by Apple's review). tvOS: a recording of pairing a TV from a phone and a game showing on it helps, since the reviewer needs a second device |

## Review notes

Paste into **Notes** (4000 characters):

```
GamesLane is a free app for playing classic board and card games (such as Backgammon, Hearts, Spades and Rummy) with family and friends in real time. No account is needed: the app starts as a guest. No ads, no purchases, no tracking.

TRYING A GAME ON ONE DEVICE
A game can be played on one device by taking several seats:
1. On the main screen, under Private games, tap Create a game and choose a game (for example Backgammon or Hearts). You are seated at once.
2. In the lobby, tap Sit here on the other seats until enough players are seated.
3. Tap Start. You now play for every seat you hold.
5 Dice can also be played by a single player.

PLAYING WITH A SECOND DEVICE
Create a private game on the iPhone, then on a second device open the invite link, or https://gameslane.onrender.com and enter the game code shown in the lobby (the key icon). Both devices join the same game.

FEATURES OF THE APP (beyond the website)
- Turn notifications: the first time you sit in a game, the app asks to send notifications. When it becomes your turn while the game is not on the screen (phone locked, another app open, or the app closed), a notification says "Your turn" with the game's name; tapping it opens the game. To try it: create a Tic-tac-toe game on the iPhone, join it from a second device or a computer's browser (so each holds one seat), start, make the iPhone's move, lock the iPhone, then make the move on the other device. The iPhone shows the notification. (A player holding every seat on one device is never notified, since every turn is theirs.)
- Sign in with Apple, in Apple's own sign-in sheet (profile, then Log in or create account). Google, Microsoft and Discord sign-in open in Apple's secure sign-in window.
- Invite links (https://gameslane.onrender.com/join/...) open the game in the app.
- The phone vibrates when your turn comes, and the screen stays on while a game is played.

ACCOUNT DELETION
Profile (your name at the top right) > Delete account deletes the account and its data at once; for Sign in with Apple, the app also revokes its Apple token.

USER-GENERATED CONTENT (guideline 1.2)
Players choose a display name and picture. Chat is available only in private games, played with people one invites by link or code; public games have no chat.
- Terms: on first opening, everyone must agree to the terms of use, with no tolerance for objectionable content or abusive users, before playing, logging in or creating an account (https://gameslane.onrender.com/terms.html).
- Filter: messages, names and usernames with offensive words are refused.
- Report: tap ... beside a chat message, or the game's menu > Report or block a player. The message disappears for the reporter at once.
- Block: in the same dialog. The player's messages, name and picture disappear at once, and we are notified. Unblock in the profile > Blocked players.
- We act on every report within 24 hours, removing the content and banning the user.
The attached recording shows these steps on an iPhone.

The server is always on; games are played live over the internet.

CONTACT
gameslane@yahoo.com
```

## Review notes for Apple TV

Paste into the tvOS version page's **Notes** (4000 characters), with the review account under **Sign-in information**:

```
GamesLane on Apple TV shows a player's GamesLane games on the TV, as someone watching them sees them, for a family or group playing together in one room. The games are played on phones, tablets or computers (the GamesLane app for iPhone and iPad, or the website); the TV only shows them, so it needs nothing but the Siri Remote to open it. No ads, no purchases, no tracking.

TRYING IT (needs a second device: an iPhone, iPad or computer)
1. Open GamesLane on the Apple TV. It shows a QR code and a pairing code.
2. On the second device, open https://gameslane.onrender.com (or the GamesLane iPhone app), tap the name at the top right, and log in with the review account above.
3. In the profile, under TVs, enter the code shown on the TV and tap Pair TV (or scan the TV's QR code with the iPhone's camera). The TV now says it is waiting for the account's player.
4. In the profile, turn on Watch on TV for this TV.
5. Back on the main screen, under Private games, tap Create a game and choose Poker Heist. The TV shows the lobby with the seated player.
6. In the lobby, tap Sit here on two more seats (Poker Heist needs 3 players), then Start. The TV shows the game: the shared cards, the chips and the chip table, then the hands as they are revealed, with the game's sounds.
Every other game shows on the TV in the same way, as someone watching it sees it: for example Tic-tac-toe (2 players) or Backgammon (2 players) with the board, Hearts (4 players) with the cards played around the table, or 5 Dice (1 player is enough) with the dice and the scorecard.

PRIVACY
The TV never shows anyone's hidden cards or the chat. The TV's name and its pairings are kept with the paired accounts; unpairing in the profile, or deleting the account, removes them.

The server is always on; games are played live over the internet.

CONTACT
gameslane@yahoo.com
```
