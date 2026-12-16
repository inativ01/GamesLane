import Foundation

/// A banner across the screen for a moment (`showBanner` in common.js): gold, Assaf's red, Final Card's green
/// protection and orange alarm, or a small one near the top.
struct Banner: Equatable {
    enum Kind {
        case gold, assaf, protect, caught, small
    }

    let title: String
    var text = ""
    let kind: Kind

    var duration: Double { kind == .small ? 2.2 : 2.8 }
}

/// What the TV plays and shows for a change in a game.
enum GameEffect: Equatable {
    case sound(GameSounds.Sound, after: Double = 0)
    /// The cards shuffled, with their sound.
    case shuffle
    /// Confetti with the fanfare.
    case celebrate
    case banner(Banner, sound: GameSounds.Sound?, after: Double = 0)
    /// Spit's or Speed's countdown starts (with `word` at its end), ends with the cards turned up, or stops.
    case countdown(word: String)
    case countdownEnd
    case countdownStop
}

/// The sounds, confetti and banners for what changed in a game since the last update, as each game's page plays them
/// for everyone, observers too (see "Game sounds and animations" in the developer guide). Successes the page celebrates
/// for its user's seat (a round or the game won) get confetti on the TV for any player, once each.
struct GameNotices {
    private var tracker = ChangeTracker()
    private var celebrated = Set<String>()
    private var before: TvGame?
    private var chipsKey = ""
    private var countdownKey: String?
    private var countdownDone = false

    /// The session is in its lobby: the next game's first update counts as changed.
    mutating func lobby() {
        tracker.lobby()
        before = nil
    }

    /// Another session: as if the TV had just opened it.
    mutating func reset() {
        tracker.reset()
        before = nil
    }

    mutating func notice(_ game: TvGame, _ state: SessionState, _ texts: Texts) -> [GameEffect] {
        var effects: [GameEffect] = []
        let previous = before
        before = game
        defer { tracker.rendered() }
        func shuffles(_ count: Int) {
            if tracker.changed("shuffles", "\(state.gameNumber):\(count)") {
                effects.append(.shuffle)
            }
        }
        func success(_ key: String?) {
            if tracker.changed("success", key ?? ""), let key, celebrated.insert("\(state.sessionId):\(state.gameNumber):\(key)").inserted {
                effects.append(.celebrate)
            }
        }
        func changed(_ name: String, _ value: String) -> Bool {
            tracker.changed(name, value)
        }
        // Spit's and Speed's countdown, once both players have called.
        func countdown(_ phase: String, _ countdowns: Int, word: String) {
            let key = "\(state.gameNumber):\(countdowns)"
            if phase == "Countdown" {
                if countdownKey != key {
                    countdownKey = key
                    countdownDone = false
                    effects.append(.countdown(word: word))
                }
            } else if countdownKey != nil && !countdownDone {
                effects.append(countdownKey == key ? .countdownEnd : .countdownStop)
                countdownDone = true
            }
        }
        switch game {
        case .wolfAndSheep(let game):
            success(game.winner == nil ? nil : "win")
        case .mancala(let game):
            success(game.winner == nil ? nil : "win")
        case .nineMensMorris(let game):
            success(game.winner == nil ? nil : "win")
        case .ticTacToe(let game):
            if changed("board", "\(game.round):\(game.board)"), case .ticTacToe(let old) = previous, old.round == game.round,
               zip(old.board, game.board).contains(where: { $0 == "None" && $1 != "None" }) {
                effects.append(.sound(.checker))
            }
            success(game.isRoundOver && !game.isDraw ? "round-\(game.round)" : nil)
        case .pokerHeist(let game):
            shuffles(game.shuffles)
            let key = "\(game.heist):\(game.stage)"
            let chips = game.stage < game.chips.count ? game.chips[game.stage] : []
            if changed("chips", "\(key):\(chips)") && chipsKey == key {
                effects.append(.sound(.chip))
            }
            chipsKey = key
            if changed("community", "\(game.heist):\(game.communityCards.count)") && !game.communityCards.isEmpty {
                effects.append(.sound(.card))
            }
            if changed("revealed", "\(game.heist):\(game.revealed.count)") && !game.revealed.isEmpty {
                effects.append(.sound(.card))
            }
            // Each time the crew opens a vault, for everyone, as on the page.
            if game.phase == "HeistOver" && game.succeeded == true
                && celebrated.insert("\(state.sessionId):\(state.gameNumber):heist-\(game.heist)").inserted {
                effects.append(.celebrate)
            }
        case .backgammon(let game):
            if changed("rolls", "\(game.gameNumber):\(game.rolls)") {
                effects.append(.sound(.dice))
            }
            let arrival = BackgammonBoard.arrivalKey(game)
            if changed("arrival", arrival) && !arrival.isEmpty {
                effects.append(.sound(.checker))
            }
            success(game.isOver && game.result != nil ? "game-\(game.gameNumber)" : nil)
        case .richManPoorMan(let game):
            shuffles(game.shuffles)
            if changed("throws", "\(game.gameNumber):\(game.throws)") && (game.currentThrow ?? game.lastThrow) != nil && game.phase == "Playing" {
                effects.append(.sound(.card))
            }
            if changed("finished", "\(game.gameNumber):\(game.emptied)"), case .richManPoorMan(let old) = previous, old.gameNumber == game.gameNumber {
                let rich = RichManPoorManTexts(game: game, state: state, texts: texts)
                for seat in game.emptied where !old.emptied.contains(seat) {
                    effects.append(.banner(Banner(title: rich.finishedBanner(seat), kind: .small), sound: .finished))
                }
            }
            success(game.players.first { $0.finished == 1 && $0.cardCount == 0 }.map { "\(game.gameNumber)-\($0.seat)" })
        case .fiveDice(let game):
            if changed("rolls", "\(game.rolls)"), case .fiveDice(let old) = previous, game.rolls > old.rolls {
                effects.append(.sound(.dice))
            }
            if changed("score", "\(game.round):\(String(describing: game.lastTurn?.seat)):\(game.lastTurn?.category ?? "")") && game.lastTurn != nil {
                effects.append(.sound(.chip))
            }
            success(game.isOver ? "over" : nil)
        case .finalCard(let game):
            shuffles(game.shuffles)
            if changed("actions", "\(state.gameNumber):\(game.actions)") {
                if game.events.contains(where: { $0.kind == "Played" || ($0.kind == "Drew" && $0.count > 0) }) {
                    effects.append(.sound(.card))
                }
                let finalCard = FinalCardTexts(game: game, state: state, texts: texts)
                let called = game.events.first { $0.kind == "CalledFinalCard" }
                if let called {
                    effects.append(.banner(Banner(title: "🛡 " + texts.t("Final Card!"), text: texts.t("{name} is protected", ["name": finalCard.name(called.seat)]),
                                                  kind: .protect), sound: .protect))
                }
                let caught = game.events.filter { $0.kind == "Caught" }
                if !caught.isEmpty {
                    let text = FinalCardTexts.parts(caught.map(finalCard.eventText).sentences).map(\.text).joined()
                    effects.append(.banner(Banner(title: "🚨 " + texts.t("Caught!"), text: text, kind: .caught), sound: .caught, after: called == nil ? 0 : 1.8))
                }
            }
            success(game.phase == "GameOver" ? game.winner.map { _ in "GameOver-\(game.handNumber)" }
                : game.phase == "HandOver" && game.lastResult != nil ? "HandOver-\(game.handNumber)" : nil)
        case .yaniv(let game):
            shuffles(game.shuffles)
            let yaniv = YanivTexts(game: game, state: state, texts: texts)
            if changed("turn", "\(state.gameNumber):\(game.roundNumber):\(String(describing: game.lastTurn))"), let turn = game.lastTurn,
               !turn.skipped && !turn.passed {
                effects.append(.sound(.card))
            }
            if changed("caller", "\(state.gameNumber):\(game.roundNumber):\(String(describing: game.caller))") && game.caller != nil {
                effects.append(.banner(Banner(title: texts.t("Yaniv!"), text: yaniv.callText, kind: .gold), sound: .yaniv))
            }
            let assaf = game.phase != "Playing" && game.lastResult?.assaf == true
            if changed("assaf", "\(state.gameNumber):\(game.roundNumber):\(assaf)") && assaf {
                effects.append(.banner(Banner(title: texts.t("Assaf!"), text: yaniv.assafText, kind: .assaf), sound: .assaf, after: 1.2))
            }
            success(game.phase == "GameOver" ? game.winner.map { _ in "GameOver-\(game.roundNumber)" }
                : game.phase == "RoundOver" && game.lastResult != nil ? "RoundOver-\(game.roundNumber)" : nil)
        case .hearts(let game):
            shuffles(game.shuffles)
            if changed("trick", "\(game.handNumber):\(game.shownTrick.cards)") && !game.shownTrick.cards.isEmpty {
                effects.append(.sound(.card))
            }
            let hand = "\(state.gameNumber):\(game.handNumber)"
            let broke = changed("broken", "\(hand):\(game.heartsBroken)") && game.heartsBroken
            if broke {
                effects.append(.sound(.glass))
            }
            if changed("queen", "\(hand):\(game.queenPlayed)") && game.queenPlayed {
                effects.append(.sound(.doom, after: broke ? 0.7 : 0))
            }
            success(game.phase == "GameOver" && !game.winners.isEmpty ? "won"
                : game.phase == "HandOver" ? game.lastResult?.moonSeat.map { _ in "moon-\(game.handNumber)" } : nil)
        case .spades(let game):
            shuffles(game.shuffles)
            if changed("trick", "\(game.handNumber):\(game.shownTrick.cards)") && !game.shownTrick.cards.isEmpty {
                effects.append(.sound(.card))
            }
            if changed("broken", "\(state.gameNumber):\(game.handNumber):\(game.spadesBroken)") && game.spadesBroken {
                effects.append(.sound(.glass))
            }
            success(game.phase == "GameOver" && game.winner != nil ? "won" : nil)
        case .dominoes(let game):
            if changed("action", "\(state.gameNumber):\(game.roundNumber):\(game.actions)"), let action = game.lastAction,
               action.kind == "Played" || action.kind == "Drew" {
                effects.append(.sound(.checker))
            }
            success(game.phase == "GameOver" && !game.winners.isEmpty ? "won"
                : game.phase == "RoundOver" ? game.lastResult?.dominoSeat.map { _ in "round-\(game.roundNumber)" } : nil)
        case .rummy(let game):
            if changed("action", "\(state.gameNumber):\(game.roundNumber):\(game.actions)") && game.phase == "Playing" {
                effects.append(.sound(.card))
            }
            let roundWon = game.phase == "RoundOver" && game.lastResult?.winnerSeat != nil
            success(game.phase == "GameOver" ? "won" : roundWon ? "round-\(game.roundNumber)" : nil)
        case .spit(let game):
            shuffles(game.shuffles)
            if changed("actions", "\(state.gameNumber):\(game.actions)") && game.actions > 0 {
                effects.append(.sound(.card))
            }
            countdown(game.phase, game.countdowns, word: SpitTexts(game: game, state: state, texts: texts).callWord)
            success(game.phase == "Over" && game.winner != nil ? "win" : nil)
        case .speed(let game):
            shuffles(game.shuffles)
            if changed("actions", "\(state.gameNumber):\(game.actions)") && game.actions > 0 {
                effects.append(.sound(.card))
            }
            countdown(game.phase, game.countdowns, word: SpeedTexts(game: game, state: state, texts: texts).callWord)
            success(game.phase == "Over" && game.winner != nil ? "win" : nil)
        case .canasta(let game):
            if changed("action", "\(state.gameNumber):\(game.roundNumber):\(game.actions)") && game.actions > 0 {
                effects.append(.sound(.card))
            }
            success(game.phase == "GameOver" && !game.winners.isEmpty ? "won" : nil)
        }
        return effects
    }
}
